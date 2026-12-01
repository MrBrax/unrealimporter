using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Editor.UnrealImporter;
using Sandbox;

namespace UnrealImporter.Panels;

/// <summary>What an entry turns into once imported.</summary>
internal enum AssetKind
{
	/// <summary>StaticMesh -> fbx + vmdl (+ the vmats of its slots).</summary>
	Mesh,

	/// <summary>Material / Material Instance -> a standalone vmat, tmat or decal.</summary>
	Material,

	/// <summary>A level -> every mesh it places, plus a prefab or scene of the layout. Imported on its own.</summary>
	Map,
}

internal sealed class CatalogEntry
{
	public AssetKind Kind;
	public string GamePath;     // /Game/.../SM_X
	public string AbsPath;      // ...\Content\...\SM_X.uasset
	public string Display;      // GamePath without the /Game/ prefix
	public string Name;
	public CatalogFolder Folder;
	public long SizeBytes;      // .uasset on disk (uncooked, so this is the whole asset)
	public long Triangles = -1; // meshes only: from the uasset's asset-registry tags; -1 until read. Nanite: the fallback
	public long NaniteTriangles = -1; // Nanite meshes only: the full-detail source
	public bool Selected;

	public bool IsSelectable => Kind != AssetKind.Map;
	public bool IsNanite => NaniteTriangles >= 0;

	public void ApplyStats( MeshStats stats )
	{
		Triangles = stats.Triangles;
		NaniteTriangles = stats.NaniteTriangles;
	}
}

internal sealed class CatalogFolder
{
	public string Path;         // relative to /Game, "" for the root
	public string Name;
	public CatalogFolder Parent;
	public int Depth;
	public readonly List<CatalogFolder> Subfolders = new();
	public readonly List<CatalogEntry> Entries = new();

	public int Meshes, Materials, Maps;
	public int Selected;

	public int Selectable => Meshes + Materials;
	public bool HasSubfolders => Subfolders.Count > 0;

	public IEnumerable<CatalogEntry> Subtree()
	{
		foreach ( var entry in Entries )
			yield return entry;

		foreach ( var sub in Subfolders )
		foreach ( var entry in sub.Subtree() )
			yield return entry;
	}
}

/// <summary>
/// Every importable asset in an Unreal project's Content folder, grouped into the /Game folder tree, and which of them
/// are ticked for import. Folder counts are kept up to date as ticks change so the tree never has to walk its subtree.
/// </summary>
internal sealed class ImporterCatalog
{
	public string UprojectPath { get; private set; }
	public string UprojectFolder { get; private set; }
	public CatalogFolder Root { get; private set; } = new() { Path = "", Name = "Content" };
	public List<CatalogEntry> Entries { get; } = new();
	public int SelectedCount { get; private set; }

	/// <summary>Goes up whenever ticks or triangle counts change, so views know to refresh their summaries.</summary>
	public int Version { get; private set; }

	public bool HasProject => !string.IsNullOrEmpty( UprojectPath );
	public string ProjectName => HasProject ? System.IO.Path.GetFileNameWithoutExtension( UprojectPath ) : null;

	readonly Dictionary<string, CatalogFolder> _folders = new( StringComparer.OrdinalIgnoreCase );

	public CatalogFolder FindFolder( string path ) => _folders.GetValueOrDefault( path ?? "" );

	public void Load( string uprojectPath )
	{
		UprojectPath = uprojectPath;
		UprojectFolder = System.IO.Path.GetDirectoryName( uprojectPath );
		Scan();
	}

	void Scan()
	{
		Entries.Clear();
		_folders.Clear();
		SelectedCount = 0;
		Root = new CatalogFolder { Path = "", Name = "Content" };
		_folders[""] = Root;

		var content = System.IO.Path.Combine( UprojectFolder, "Content" );
		if ( !Directory.Exists( content ) )
		{
			Version++;
			return;
		}

		var info = new DirectoryInfo( content );

		foreach ( var file in info.EnumerateFiles( "*.umap", SearchOption.AllDirectories ) )
			Add( file, AssetKind.Map );

		foreach ( var file in info.EnumerateFiles( "*.uasset", SearchOption.AllDirectories ) )
		{
			var kind = ClassifyUasset( file );
			if ( kind is not null )
				Add( file, kind.Value );
		}

		Entries.Sort( ( a, b ) => string.CompareOrdinal( a.GamePath, b.GamePath ) );
		SortFolder( Root );
		Version++;
	}

	void Add( FileInfo file, AssetKind kind )
	{
		var gamePath = HeadlessExporter.ToGamePath( UprojectFolder, file.FullName );
		if ( kind == AssetKind.Map && gamePath.EndsWith( ".umap", StringComparison.OrdinalIgnoreCase ) )
			gamePath = gamePath[..^".umap".Length];

		var display = gamePath.StartsWith( "/Game/" ) ? gamePath["/Game/".Length..] : gamePath;
		var slash = display.LastIndexOf( '/' );
		var folder = FolderFor( slash < 0 ? "" : display[..slash] );

		var entry = new CatalogEntry
		{
			Kind = kind,
			GamePath = gamePath,
			AbsPath = file.FullName,
			Display = display,
			Name = display[(slash + 1)..],
			Folder = folder,
			SizeBytes = file.Length,
		};

		if ( kind == AssetKind.Mesh && UassetMeshStats.TryGetCached( file.FullName, out var stats ) && stats is not null )
			entry.ApplyStats( stats );

		Entries.Add( entry );
		folder.Entries.Add( entry );

		for ( var f = folder; f is not null; f = f.Parent )
		{
			if ( kind == AssetKind.Mesh ) f.Meshes++;
			else if ( kind == AssetKind.Material ) f.Materials++;
			else f.Maps++;
		}
	}

	CatalogFolder FolderFor( string path )
	{
		if ( _folders.TryGetValue( path, out var folder ) )
			return folder;

		var slash = path.LastIndexOf( '/' );
		var parent = FolderFor( slash < 0 ? "" : path[..slash] );

		folder = new CatalogFolder { Path = path, Name = path[(slash + 1)..], Parent = parent, Depth = parent.Depth + 1 };
		parent.Subfolders.Add( folder );
		_folders[path] = folder;
		return folder;
	}

	static void SortFolder( CatalogFolder folder )
	{
		folder.Subfolders.Sort( ( a, b ) => string.Compare( a.Name, b.Name, StringComparison.OrdinalIgnoreCase ) );
		foreach ( var sub in folder.Subfolders )
			SortFolder( sub );
	}

	/// <summary>
	/// What a .uasset is, from its name and folder - null for anything we can't import.
	///
	/// Reading the real class out of the package would need version-dependent header parsing;
	/// Unreal/Fab naming is conventional enough that prefixes plus the type folder do the job.
	/// The exporter re-checks the actual type when it loads the asset, so a wrong guess here
	/// costs a warning, not a broken import.
	/// </summary>
	static AssetKind? ClassifyUasset( FileInfo file )
	{
		var dir = (file.DirectoryName ?? "").Replace( '\\', '/' );
		var name = System.IO.Path.GetFileNameWithoutExtension( file.Name );

		// Name prefixes are stronger evidence than the folder - a material parked in a
		// Meshes/ folder is still a material.
		if ( name.StartsWith( "SM_", StringComparison.OrdinalIgnoreCase ) )
			return AssetKind.Mesh;

		// MI_ = Material Instance, M_/MM_ = Material (master). Textures are T_/TX_, so the
		// single-letter M_ prefix doesn't collide with anything else we'd want to list.
		if ( name.StartsWith( "MI_", StringComparison.OrdinalIgnoreCase )
			|| name.StartsWith( "M_", StringComparison.OrdinalIgnoreCase )
			|| name.StartsWith( "MM_", StringComparison.OrdinalIgnoreCase ) )
			return AssetKind.Material;

		if ( dir.Contains( "/Meshes", StringComparison.OrdinalIgnoreCase ) )
			return AssetKind.Mesh;

		if ( dir.Contains( "/Materials", StringComparison.OrdinalIgnoreCase ) )
			return AssetKind.Material;

		return null;
	}

	//
	// Ticks
	//

	public void SetSelected( CatalogEntry entry, bool selected )
	{
		if ( !entry.IsSelectable || entry.Selected == selected )
			return;

		entry.Selected = selected;
		var delta = selected ? 1 : -1;
		SelectedCount += delta;

		for ( var f = entry.Folder; f is not null; f = f.Parent )
			f.Selected += delta;

		Version++;
	}

	public void SetSelected( IEnumerable<CatalogEntry> entries, bool selected )
	{
		foreach ( var entry in entries )
			SetSelected( entry, selected );
	}

	/// <summary>Ticks a whole folder, or unticks it when everything in it already is.</summary>
	public void ToggleFolder( CatalogFolder folder )
		=> SetSelected( folder.Subtree().ToList(), folder.Selected < folder.Selectable );

	public void ClearSelection() => SetSelected( Entries.Where( x => x.Selected ).ToList(), false );

	public List<CatalogEntry> SelectedEntries() => Entries.Where( x => x.Selected ).ToList();

	//
	// Triangle counts
	//

	/// <summary>
	/// Background pass reading tri counts for every mesh, so the selection total and the tiles fill in without each
	/// being scrolled into view. Throttled inside UassetMeshStats and cached on disk, so later opens are instant.
	/// </summary>
	public async Task WarmStats( Func<bool> keepGoing )
	{
		var scanned = UprojectPath;

		foreach ( var entry in Entries.Where( x => x.Kind == AssetKind.Mesh && x.Triangles < 0 ).ToList() )
		{
			if ( !keepGoing() || scanned != UprojectPath )
				return;

			var stats = await UassetMeshStats.LoadAsync( entry.AbsPath );
			if ( stats is null )
				continue;

			entry.ApplyStats( stats );
			Version++;
		}
	}
}
