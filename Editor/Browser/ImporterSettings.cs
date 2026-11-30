using System;
using System.IO;
using Editor.UnrealImporter;
using Sandbox;

namespace UnrealImporter.Panels;

internal enum BrowserView
{
	LargeIcons,
	Icons,
	Tiles,
	Details,
}

internal enum KindFilter
{
	All,
	Meshes,
	Materials,
	Maps,
}

internal enum SortKey
{
	Name,
	Kind,
	Triangles,
	Size,
}

/// <summary>
/// Everything the importer window remembers between sessions, read from editor cookies once and written back as it
/// changes. The cookie names are the ones the old Qt window used, so existing choices carry over.
/// </summary>
internal sealed class ImporterSettings
{
	public static readonly ImportLayout[] Layouts = [ImportLayout.Grouped, ImportLayout.Flat, ImportLayout.ClassicSource, ImportLayout.PerAsset];
	public static readonly MaterialOutput[] MaterialOutputs = [MaterialOutput.Material, MaterialOutput.Terrain, MaterialOutput.Decal];
	public static readonly MapOutput[] MapOutputs = [MapOutput.Prefab, MapOutput.Scene];

	/// <summary>0 = keep the source size.</summary>
	public static readonly int[] TextureSizes = [0, 4096, 2048, 1024, 512];

	public string ProjectPath { get => _projectPath; set => Store( "unreal_import_project_path", _projectPath = value ?? "" ); }
	public string OutputFolder { get => _outputFolder; set => Store( "unreal_import_output_folder", _outputFolder = value ?? "" ); }
	public int LayoutIndex { get => _layout; set => Store( "unreal_import_layout", _layout = Math.Clamp( value, 0, Layouts.Length - 1 ) ); }
	public string Subfolder { get => _subfolder; set => Store( "unreal_import_subfolder", _subfolder = value ?? "" ); }
	public int PerAssetDepth { get => _perAssetDepth; set => Store( "unreal_import_perasset_depth", _perAssetDepth = Math.Clamp( value, 0, 3 ) ); }
	public bool GenerateLods { get => _lods; set => Store( "unreal_import_lods", _lods = value ); }
	public float LightScale { get => _lightScale; set => Store( "unreal_import_light_scale", _lightScale = Math.Clamp( value, 0.01f, 20f ) ); }
	public int MaterialOutputIndex { get => _materialOutput; set => Store( "unreal_import_material_output", _materialOutput = Math.Clamp( value, 0, MaterialOutputs.Length - 1 ) ); }
	public int TextureSizeIndex { get => _textureSize; set => Store( "unreal_import_max_texture_size", _textureSize = Math.Clamp( value, 0, TextureSizes.Length - 1 ) ); }
	public bool FlipNormalY { get => _flipNormalY; set => Store( "unreal_import_flip_normal_y", _flipNormalY = value ); }
	public int MapOutputIndex { get => _mapOutput; set => Store( "unreal_import_map_output", _mapOutput = Math.Clamp( value, 0, MapOutputs.Length - 1 ) ); }
	public bool OverwriteModels { get => _overwriteModels; set => Store( "unreal_import_overwrite_models", _overwriteModels = value ); }
	public bool OverwriteMaterials { get => _overwriteMaterials; set => Store( "unreal_import_overwrite_materials", _overwriteMaterials = value ); }
	public bool OverwriteMap { get => _overwriteMap; set => Store( "unreal_import_overwrite_map", _overwriteMap = value ); }

	public BrowserView View { get => (BrowserView)_view; set => Store( "unreal_import_view", _view = (int)value ); }
	public KindFilter Kind { get => (KindFilter)_kind; set => Store( "unreal_import_kind_filter", _kind = (int)value ); }
	public bool IncludeSubfolders { get => _includeSubfolders; set => Store( "unreal_import_flat_view", _includeSubfolders = value ); }
	public SortKey Sort { get => (SortKey)_sort; set => Store( "unreal_import_sort", _sort = (int)value ); }
	public bool SortDescending { get => _sortDescending; set => Store( "unreal_import_sort_descending", _sortDescending = value ); }

	public ImportLayout Layout => Layouts[LayoutIndex];
	public MaterialOutput MaterialOutput => MaterialOutputs[MaterialOutputIndex];
	public MapOutput MapOutput => MapOutputs[MapOutputIndex];
	public int MaxTextureSize => TextureSizes[TextureSizeIndex];

	/// <summary>Classic Source writes off the Assets root, so it's the one layout that needs no output folder.</summary>
	public bool HasOutput => Layout == ImportLayout.ClassicSource || !string.IsNullOrEmpty( OutputFolder );

	string _projectPath, _outputFolder, _subfolder;
	int _layout, _perAssetDepth, _materialOutput, _textureSize, _mapOutput, _view, _kind, _sort;
	bool _lods, _flipNormalY, _overwriteModels, _overwriteMaterials, _overwriteMap, _includeSubfolders, _sortDescending;
	float _lightScale;

	public ImporterSettings()
	{
		var defaultOutput = Project.Current is not null ? Path.Combine( Project.Current.GetAssetsPath(), "unrealimport" ) : "";

		_projectPath = EditorCookie.Get( "unreal_import_project_path", "" );
		_outputFolder = EditorCookie.Get( "unreal_import_output_folder", defaultOutput );
		_layout = Math.Clamp( EditorCookie.Get( "unreal_import_layout", 0 ), 0, Layouts.Length - 1 );
		_subfolder = EditorCookie.Get( "unreal_import_subfolder", "unrealimport" );
		_perAssetDepth = Math.Clamp( EditorCookie.Get( "unreal_import_perasset_depth", 0 ), 0, 3 );
		_lods = EditorCookie.Get( "unreal_import_lods", true );
		_lightScale = Math.Clamp( EditorCookie.Get( "unreal_import_light_scale", 1f ), 0.01f, 20f );
		_materialOutput = Math.Clamp( EditorCookie.Get( "unreal_import_material_output", 0 ), 0, MaterialOutputs.Length - 1 );
		_textureSize = Math.Clamp( EditorCookie.Get( "unreal_import_max_texture_size", 0 ), 0, TextureSizes.Length - 1 );
		_flipNormalY = EditorCookie.Get( "unreal_import_flip_normal_y", true );
		_mapOutput = Math.Clamp( EditorCookie.Get( "unreal_import_map_output", 0 ), 0, MapOutputs.Length - 1 );
		_overwriteModels = EditorCookie.Get( "unreal_import_overwrite_models", true );
		_overwriteMaterials = EditorCookie.Get( "unreal_import_overwrite_materials", true );
		_overwriteMap = EditorCookie.Get( "unreal_import_overwrite_map", true );
		_view = Math.Clamp( EditorCookie.Get( "unreal_import_view", 0 ), 0, 3 );
		_kind = Math.Clamp( EditorCookie.Get( "unreal_import_kind_filter", 0 ), 0, 3 );
		_includeSubfolders = EditorCookie.Get( "unreal_import_flat_view", false );
		_sort = Math.Clamp( EditorCookie.Get( "unreal_import_sort", 0 ), 0, 3 );
		_sortDescending = EditorCookie.Get( "unreal_import_sort_descending", false );
	}

	static void Store<T>( string key, T value ) => EditorCookie.Set( key, value );

	/// <summary>Where the files go, as the user should read it. Classic Source ignores the picked folder entirely.</summary>
	public string OutputDisplay()
	{
		if ( Layout == ImportLayout.ClassicSource )
		{
			var assets = Project.Current?.GetAssetsPath();
			if ( string.IsNullOrEmpty( assets ) )
				return "Assets/models + Assets/materials";

			var paths = AssetImporter.ResolvePaths( OutputFolder, assets, ImportLayout.ClassicSource, Subfolder );
			return $"{Shorten( paths.ModelsDir )}  +  {Shorten( paths.MaterialsDir )}";
		}

		if ( string.IsNullOrEmpty( OutputFolder ) )
			return "No folder picked";

		return Layout == ImportLayout.PerAsset ? Path.Combine( Shorten( OutputFolder ), "<asset>" ) : Shorten( OutputFolder );
	}

	/// <summary>A path relative to the project, when it's inside it.</summary>
	public static string Shorten( string path )
	{
		var root = Project.Current?.GetRootPath();
		if ( string.IsNullOrEmpty( root ) || string.IsNullOrEmpty( path ) )
			return path;

		var relative = Path.GetRelativePath( root, path );
		return relative.StartsWith( ".." ) ? path : relative.Replace( '\\', '/' );
	}
}
