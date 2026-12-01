using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using Editor.UnrealImporter;
using Sandbox;
using Sandbox.UI;
using Kit = UnrealImporter.Panels.ImporterKit;

namespace UnrealImporter.Panels;

/// <summary>
/// The Unreal Importer window: the project's /Game folders on the left, the browsed folder's assets in the middle as
/// big thumbnails, tiles or a details list, and the import settings on the right. Ticked assets go over in one
/// headless Unreal pass; maps import on their own from their tile.
/// </summary>
internal sealed partial class ImporterShell : Panel
{
	readonly global::Editor.PanelWindow _window;
	readonly HashSet<string> _expanded = new( StringComparer.OrdinalIgnoreCase );
	readonly Panel _treeList, _breadcrumb, _contentHost, _detailsHeader, _notice, _importButton, _cancelButton, _progress, _progressFill;
	readonly Label _projectName, _contentNote, _status, _selectionSummary, _importText, _outputPath;
	readonly TextEntry _search;

	public ImporterCatalog Catalog { get; } = new();
	public ImporterSettings Settings { get; } = new();
	public CatalogFolder CurrentFolder { get; private set; }

	List<object> _items = new();
	BaseVirtualPanel _virtual;
	CatalogEntry _anchor;
	CancellationTokenSource _busy;
	int _shownVersion = -1;
	string _shownNanite;

	bool IsBusy => _busy is not null;
	string SearchTerm => _search.Text?.Trim() ?? "";

	public ImporterShell( global::Editor.PanelWindow window )
	{
		_window = window;
		AddClass( "uim" );

		var toolbar = Kit.Box( this, "toolbar" );
		var brand = Kit.Box( toolbar, "brand" );
		Kit.Icon( brand, "move_to_inbox", "logo" );
		Kit.Text( brand, "Unreal Importer", "title" );

		var project = Kit.Clickable( toolbar, "project-chip", PickProject );
		project.Tooltip = "The Unreal project the assets are read from. Click to pick another.";
		Kit.Icon( project, "folder_special" );
		_projectName = Kit.Text( project, "Pick an Unreal project...", "project-name" );
		Kit.Icon( project, "expand_more", "faint" );
		Kit.IconButton( toolbar, "refresh", "Scan the project again", Rescan );

		Kit.Box( toolbar, "grow" );

		var searchBox = Kit.Box( toolbar, "search" );
		Kit.Icon( searchBox, "search", "faint" );
		_search = Kit.Entry( searchBox, "search-entry", "", "Search this folder and everything in it" );
		_search.OnTextEdited = _ => RefreshItems();

		Kit.Segmented( toolbar, ["All", "Meshes", "Materials", "Maps"], () => (int)Settings.Kind, SetKind,
			icons: [null, "view_in_ar", "palette", "public"] );

		Kit.Segmented( toolbar, ["", "", "", ""], () => (int)Settings.View, x => SetView( (BrowserView)x ),
			icons: ["grid_view", "apps", "view_list", "table_rows"],
			tooltips: ["Large icons", "Icons", "Tiles", "Details"] ).AddClass( "view-switch" );

		_notice = Kit.Box( this, "notice hidden" );

		var body = Kit.Box( this, "body" );

		var sidebar = Kit.Box( body, "sidebar" );
		var sidebarHead = Kit.Box( sidebar, "column-head" );
		Kit.Text( sidebarHead, "Folders", "head-title grow" );
		Kit.IconButton( sidebarHead, "unfold_less", "Collapse every folder", CollapseAll );
		_treeList = Kit.Box( sidebar, "tree" );

		var main = Kit.Box( body, "main" );
		var contentHead = Kit.Box( main, "column-head content-head" );
		Kit.IconButton( contentHead, "arrow_upward", "Up a folder", () => OpenFolder( CurrentFolder?.Parent ?? CurrentFolder ) );
		_breadcrumb = Kit.Box( contentHead, "breadcrumb" );
		_contentNote = Kit.Text( contentHead, "", "head-note" );
		Kit.Box( contentHead, "grow" );
		Kit.Toggle( contentHead, "Subfolders too", null, () => Settings.IncludeSubfolders, SetIncludeSubfolders )
			.Tooltip = "Show every asset under this folder in one list, instead of its subfolders";
		Kit.Text( contentHead, "Sort", "field-label" );
		Kit.Segmented( contentHead, ["Name", "Type", "Tris", "Size"], () => (int)Settings.Sort, x => SetSort( (SortKey)x ) );
		Kit.IconButton( contentHead, "swap_vert", "Reverse the order", () => SetSort( Settings.Sort ) );
		Kit.IconButton( contentHead, "select_all", "Tick everything shown here", () => SetShownSelected( true ) );
		Kit.IconButton( contentHead, "deselect", "Untick everything shown here", () => SetShownSelected( false ) );

		_detailsHeader = Kit.Box( main, "details-header" );
		Kit.Box( _detailsHeader, "check-space" );
		HeaderColumn( _detailsHeader, "Name", "name", SortKey.Name );
		HeaderColumn( _detailsHeader, "Type", "column kind", SortKey.Kind );
		HeaderColumn( _detailsHeader, "Triangles", "column number", SortKey.Triangles );
		HeaderColumn( _detailsHeader, "Size", "column number", SortKey.Size );
		Kit.Text( _detailsHeader, "Folder", "column folder" );

		_contentHost = Kit.Box( main, "content" );

		var settings = Kit.Box( body, "settings" );
		Kit.Text( Kit.Box( settings, "column-head" ), "Import settings", "head-title" );
		var settingsList = Kit.Box( settings, "settings-list" );
		_outputPath = BuildSettings( settingsList );

		var footer = Kit.Box( this, "footer" );
		_status = Kit.Text( footer, "", "status grow" );
		_progress = Kit.Box( footer, "progress hidden" );
		_progressFill = Kit.Box( _progress, "fill" );
		_selectionSummary = Kit.Text( footer, "", "selection-summary" );
		Kit.Button( footer, "remove_done", "Clear", () => Catalog.ClearSelection() ).Tooltip = "Untick everything, in every folder";
		_cancelButton = Kit.Button( footer, "stop", "Cancel", () => _busy?.Cancel(), "button hidden" );
		_importButton = Kit.Clickable( footer, "button primary import", () => StartImport() );
		Kit.Icon( _importButton, "move_to_inbox" );
		_importText = Kit.Text( _importButton, "Import" );

		BuildContentPanel();

		if ( !string.IsNullOrEmpty( Settings.ProjectPath ) && File.Exists( Settings.ProjectPath ) )
			LoadProject( Settings.ProjectPath );
		else
			RefreshItems();
	}

	public override void Tick()
	{
		base.Tick();

		_cancelButton.SetClass( "hidden", !IsBusy );
		_progress.SetClass( "hidden", !IsBusy );

		var blocker = ImportBlocker();
		_importButton.SetClass( "disabled", blocker is not null );
		_importButton.Tooltip = blocker ?? "Export the ticked assets from Unreal and import them here";
		_outputPath.Text = Settings.OutputDisplay();

		if ( _shownVersion == Catalog.Version && _shownNanite == Settings.NaniteArgument )
			return;

		_shownVersion = Catalog.Version;
		_shownNanite = Settings.NaniteArgument;
		UpdateSelectionSummary();
	}

	public override void OnDeleted()
	{
		base.OnDeleted();
		_busy?.Cancel();
	}

	void SetStatus( string text ) => _status.Text = text;

	//
	// Project
	//

	async void PickProject()
	{
		var start = string.IsNullOrEmpty( Settings.ProjectPath ) ? null : Path.GetDirectoryName( Settings.ProjectPath );
		var folder = await _window.PickFolder( start );
		if ( string.IsNullOrEmpty( folder ) || !IsValid )
			return;

		var uproject = UnrealLocator.FindUprojectInFolder( folder );
		if ( uproject is null )
		{
			ShowNotice( "error", "error", $"There's no .uproject in {folder}. Pick the folder the Unreal project file is in." );
			return;
		}

		Settings.ProjectPath = uproject;
		LoadProject( uproject );
	}

	void Rescan()
	{
		if ( Catalog.HasProject )
			LoadProject( Catalog.UprojectPath );
	}

	void LoadProject( string uproject )
	{
		var previousFolder = CurrentFolder?.Path;
		var reloading = uproject == Catalog.UprojectPath;

		try
		{
			Catalog.Load( uproject );
		}
		catch ( Exception e )
		{
			ShowNotice( "error", "error", $"Couldn't read the project: {e.Message}" );
			return;
		}

		_projectName.Text = $"{Catalog.ProjectName}  ·  {Path.GetFileName( Catalog.UprojectFolder )}";
		_anchor = null;

		if ( !reloading )
		{
			_expanded.Clear();
			_expanded.Add( "" );
			if ( Catalog.Root.Subfolders.Count == 1 )
				_expanded.Add( Catalog.Root.Subfolders[0].Path );
		}

		OpenFolder( (reloading ? Catalog.FindFolder( previousFolder ) : null) ?? Catalog.Root );

		var meshes = Catalog.Root.Meshes;
		var materials = Catalog.Root.Materials;
		var maps = Catalog.Root.Maps;
		SetStatus( meshes + materials + maps == 0
			? $"No static meshes, materials or maps found in {Catalog.UprojectFolder}\\Content."
			: $"Found {Kit.Plural( meshes, "static mesh", "static meshes" )}, {Kit.Plural( materials, "material", "materials" )} and {Kit.Plural( maps, "map", "maps" )}." );

		_ = Catalog.WarmStats( () => IsValid );
	}

	//
	// Folders
	//

	public void OpenFolder( CatalogFolder folder )
	{
		if ( folder is null )
			return;

		CurrentFolder = folder;
		_anchor = null;

		for ( var f = folder.Parent; f is not null; f = f.Parent )
			_expanded.Add( f.Path );

		RebuildTree();
		RebuildBreadcrumb();
		RefreshItems();

		if ( _virtual is not null )
			_virtual.ScrollOffset = Vector2.Zero;
	}

	public void ToggleExpanded( CatalogFolder folder )
	{
		if ( !_expanded.Remove( folder.Path ) )
			_expanded.Add( folder.Path );

		RebuildTree();
	}

	void CollapseAll()
	{
		_expanded.Clear();
		_expanded.Add( "" );
		RebuildTree();
	}

	public void ToggleFolder( CatalogFolder folder ) => Catalog.ToggleFolder( folder );

	void RebuildTree()
	{
		_treeList.DeleteChildren( true );
		if ( !Catalog.HasProject )
			return;

		AddTreeRows( Catalog.Root );
	}

	void AddTreeRows( CatalogFolder folder )
	{
		var expanded = _expanded.Contains( folder.Path );
		_treeList.AddChild( new FolderTreeRow( this, folder, expanded ) );

		if ( !expanded )
			return;

		foreach ( var sub in folder.Subfolders )
			AddTreeRows( sub );
	}

	void RebuildBreadcrumb()
	{
		_breadcrumb.DeleteChildren( true );
		if ( CurrentFolder is null || !Catalog.HasProject )
			return;

		var chain = new List<CatalogFolder>();
		for ( var f = CurrentFolder; f is not null; f = f.Parent )
			chain.Insert( 0, f );

		for ( var i = 0; i < chain.Count; i++ )
		{
			var folder = chain[i];
			if ( i > 0 ) Kit.Icon( _breadcrumb, "chevron_right", "crumb-separator" );
			Kit.Clickable( _breadcrumb, i == chain.Count - 1 ? "crumb current" : "crumb", () => OpenFolder( folder ) )
				.AddChild( new Label( folder.Name ) );
		}
	}

	//
	// Browsing
	//

	void SetKind( int kind )
	{
		Settings.Kind = (KindFilter)kind;
		RefreshItems();
	}

	void SetIncludeSubfolders( bool on )
	{
		Settings.IncludeSubfolders = on;
		RefreshItems();
	}

	void SetSort( SortKey key )
	{
		if ( Settings.Sort == key )
			Settings.SortDescending = !Settings.SortDescending;
		else
		{
			Settings.Sort = key;
			Settings.SortDescending = key is SortKey.Triangles or SortKey.Size;
		}

		RefreshItems();
	}

	void SetView( BrowserView view )
	{
		if ( Settings.View == view )
			return;

		Settings.View = view;
		BuildContentPanel();
		RefreshItems();
	}

	void HeaderColumn( Panel parent, string title, string classes, SortKey key )
	{
		var column = Kit.Clickable( parent, classes, () => SetSort( key ) );
		column.AddChild( new Label( title ) );
		column.AddChild( new SortArrow( this, key ) );
	}

	/// <summary>The little arrow on the sorted column of the details header.</summary>
	sealed class SortArrow : Label
	{
		readonly ImporterShell _shell;
		readonly SortKey _key;

		public SortArrow( ImporterShell shell, SortKey key )
		{
			_shell = shell;
			_key = key;
			AddClass( "icon sort-arrow" );
		}

		public override void Tick()
		{
			base.Tick();
			Text = _shell.Settings.Sort != _key ? "" : _shell.Settings.SortDescending ? "arrow_downward" : "arrow_upward";
		}
	}

	/// <summary>
	/// The virtualized grid or list the assets are shown in. Only the cells in view exist, so packs with thousands of
	/// assets scroll as smoothly as small ones.
	/// </summary>
	void BuildContentPanel()
	{
		_contentHost.DeleteChildren( true );

		var view = Settings.View;
		_detailsHeader.SetClass( "hidden", view != BrowserView.Details );

		_virtual = view switch
		{
			BrowserView.Details => new VirtualList { ItemHeight = 30 },
			BrowserView.Tiles => new VirtualGrid { ItemSize = new Vector2( 320, 84 ) },
			BrowserView.Icons => new VirtualGrid { ItemSize = new Vector2( 136, 176 ) },
			_ => new VirtualGrid { ItemSize = new Vector2( 208, 256 ) },
		};

		_virtual.AddClass( "cells" );
		_virtual.AddClass( AssetCell.ViewClass( view ) );
		_virtual.OnCreateCell = ( cell, data ) => cell.AddChild<Panel>( data is CatalogFolder folder
			? new FolderCell( this, folder, view )
			: new AssetCell( this, (CatalogEntry)data, view ) );

		_contentHost.AddChild( _virtual );
		_items = new List<object>();
	}

	void RefreshItems()
	{
		_contentHost.SetClass( "is-empty", false );
		_contentHost.Children.Where( x => x.HasClass( "empty" ) ).ToList().ForEach( x => x.Delete( true ) );

		if ( !Catalog.HasProject || CurrentFolder is null )
		{
			_virtual.Items = Array.Empty<object>();
			_contentNote.Text = "";
			ShowEmpty( "move_to_inbox", "Pick an Unreal project", "Its static meshes, materials and maps show up here to tick and import.", "Pick project", PickProject );
			return;
		}

		var term = SearchTerm;
		var flat = term.Length > 0 || Settings.IncludeSubfolders;

		var entries = (flat ? CurrentFolder.Subtree() : CurrentFolder.Entries)
			.Where( MatchesKind )
			.Where( x => term.Length == 0 || x.Display.Contains( term, StringComparison.OrdinalIgnoreCase ) );

		var items = new List<object>();
		if ( !flat )
			items.AddRange( CurrentFolder.Subfolders.Where( FolderMatchesKind ) );

		var assets = Sorted( entries ).ToList();
		items.AddRange( assets );

		_items = items;
		_virtual.Items = items;

		_contentNote.Text = flat
			? $"{Kit.Plural( assets.Count, "asset", "assets" )}{(term.Length > 0 ? $" matching \"{term}\"" : " in all subfolders")}"
			: FolderCell.Summary( CurrentFolder );

		if ( items.Count == 0 )
		{
			if ( term.Length > 0 )
				ShowEmpty( "search_off", $"Nothing matches \"{term}\"", "Search looks at names and folders under the folder you're in.", null, null );
			else
				ShowEmpty( "folder_off", "Nothing to show here", Settings.Kind == KindFilter.All ? "This folder has no meshes, materials or maps." : "Nothing of this type in this folder.", null, null );
		}
	}

	void ShowEmpty( string icon, string title, string text, string button, Action onClick )
	{
		_contentHost.SetClass( "is-empty", true );
		var empty = Kit.Box( _contentHost, "empty" );
		Kit.Icon( empty, icon, "empty-icon" );
		Kit.Text( empty, title, "empty-title" );
		Kit.Text( empty, text, "empty-text" );
		if ( button is not null )
			Kit.Button( empty, "folder_open", button, onClick, "button primary" );
	}

	bool MatchesKind( CatalogEntry entry ) => Settings.Kind switch
	{
		KindFilter.Meshes => entry.Kind == AssetKind.Mesh,
		KindFilter.Materials => entry.Kind == AssetKind.Material,
		KindFilter.Maps => entry.Kind == AssetKind.Map,
		_ => true,
	};

	bool FolderMatchesKind( CatalogFolder folder ) => Settings.Kind switch
	{
		KindFilter.Meshes => folder.Meshes > 0,
		KindFilter.Materials => folder.Materials > 0,
		KindFilter.Maps => folder.Maps > 0,
		_ => true,
	};

	IEnumerable<CatalogEntry> Sorted( IEnumerable<CatalogEntry> entries )
	{
		var byName = StringComparer.OrdinalIgnoreCase;
		IOrderedEnumerable<CatalogEntry> sorted = Settings.Sort switch
		{
			SortKey.Kind => Settings.SortDescending ? entries.OrderByDescending( x => x.Kind ) : entries.OrderBy( x => x.Kind ),
			SortKey.Triangles => Settings.SortDescending ? entries.OrderByDescending( Settings.ExportTriangles ) : entries.OrderBy( Settings.ExportTriangles ),
			SortKey.Size => Settings.SortDescending ? entries.OrderByDescending( x => x.SizeBytes ) : entries.OrderBy( x => x.SizeBytes ),
			_ => Settings.SortDescending ? entries.OrderByDescending( x => x.Name, byName ) : entries.OrderBy( x => x.Name, byName ),
		};

		return sorted.ThenBy( x => x.Name, byName ).ThenBy( x => x.Display, byName );
	}

	//
	// Ticking
	//

	/// <summary>A click ticks or unticks an asset; shift-click sets everything from the last one clicked to the same.</summary>
	public void ClickEntry( CatalogEntry entry, MousePanelEvent e )
	{
		if ( entry.Kind == AssetKind.Map )
		{
			AskImportMap( entry );
			return;
		}

		var from = _anchor is null ? -1 : _items.IndexOf( _anchor );
		var to = _items.IndexOf( entry );

		if ( e?.HasShift == true && from >= 0 && to >= 0 )
		{
			var selected = _anchor.Selected;
			var range = _items.Skip( Math.Min( from, to ) ).Take( Math.Abs( to - from ) + 1 ).OfType<CatalogEntry>().ToList();
			Catalog.SetSelected( range, selected );
			return;
		}

		Catalog.SetSelected( entry, !entry.Selected );
		_anchor = entry;
	}

	void SetShownSelected( bool selected )
		=> Catalog.SetSelected( _items.OfType<CatalogEntry>().ToList(), selected );

	void UpdateSelectionSummary()
	{
		var selected = Catalog.SelectedEntries();
		_importText.Text = selected.Count == 0 ? "Import" : $"Import {Kit.Plural( selected.Count, "asset", "assets" )}";

		if ( selected.Count == 0 )
		{
			_selectionSummary.Text = Catalog.HasProject ? "Nothing ticked" : "";
			return;
		}

		var meshes = selected.Count( x => x.Kind == AssetKind.Mesh );
		var parts = new List<string>();
		if ( meshes > 0 ) parts.Add( Kit.Plural( meshes, "mesh", "meshes" ) );
		if ( selected.Count > meshes ) parts.Add( Kit.Plural( selected.Count - meshes, "material", "materials" ) );
		parts.Add( Kit.FormatSize( selected.Sum( x => x.SizeBytes ) ) );

		var triangles = selected.Sum( x => Math.Max( 0, Settings.ExportTriangles( x ) ) );
		var stillReading = selected.Any( x => x.Kind == AssetKind.Mesh && x.Triangles < 0 );
		if ( triangles > 0 )
			parts.Add( $"{Kit.FormatCount( triangles )}{(stillReading ? "+" : "")} tris" );

		_selectionSummary.Text = string.Join( " · ", parts );
	}

	//
	// Settings
	//

	/// <summary>Builds the settings column; returns the label showing where files go, which updates every tick.</summary>
	Label BuildSettings( Panel list )
	{
		var output = Section( list, "Output", "drive_file_move" );
		var pathRow = Kit.Box( output, "path-row" );
		var outputPath = Kit.Text( pathRow, "", "path grow" );
		Kit.Button( pathRow, "folder_open", "Browse", PickOutput ).Tooltip = "Pick the folder generated assets go in, inside Assets/";

		Kit.Text( output, "Layout", "field-label" );
		Kit.Choices( output,
		[
			("folder", "Grouped", "<output>/models, /materials and /textures"),
			("folder_open", "Flat", "Everything straight in the output folder"),
			("account_tree", "Classic Source", "Assets/models/<subfolder> and Assets/materials/<subfolder>; the output folder isn't used"),
			("inventory_2", "Per asset", "<output>/<asset>/ holds each asset's model, materials and textures together"),
		], () => Settings.LayoutIndex, x => Settings.LayoutIndex = x );

		var subfolder = output.AddChild( new ShownWhen( () => Settings.Layout == ImportLayout.ClassicSource ) );
		Kit.Text( subfolder, "Subfolder", "field-label" );
		var subfolderEntry = Kit.Entry( subfolder, "entry", Settings.Subfolder, "None: straight into models/ and materials/" );
		subfolderEntry.OnTextEdited = x => Settings.Subfolder = x;

		var perAsset = output.AddChild( new ShownWhen( () => Settings.Layout == ImportLayout.PerAsset ) );
		Kit.Text( perAsset, "Name each folder after", "field-label" );
		Kit.Segmented( perAsset, ["The asset", "1 up", "2 up", "3 up"], () => Settings.PerAssetDepth, x => Settings.PerAssetDepth = x,
			tooltips:
			[
				"The asset's own name, like mi_sjfnbeaa",
				"The folder the asset is in",
				"Two folders up: the readable pack name for Fab and Megascans",
				"Three folders up",
			] );
		Kit.Text( perAsset, "Fab and Megascans name assets like mi_sjfnbeaa; their readable pack name is usually two folders up.", "hint" );

		var textures = Section( list, "Textures", "image" );
		Kit.Text( textures, "Largest size", "field-label" );
		Kit.Segmented( textures, ["Original", "4K", "2K", "1K", "512"], () => Settings.TextureSizeIndex, x => Settings.TextureSizeIndex = x );
		Kit.Text( textures, "Bigger textures are scaled down on their longest edge, never up. Smaller imports faster.", "hint" );
		Kit.Toggle( textures, "Flip normal map Y",
			"Unreal's normal maps are DirectX (green points down); s&box reads OpenGL (green up). Turn off for packs already made for OpenGL.",
			() => Settings.FlipNormalY, x => Settings.FlipNormalY = x );

		var meshes = Section( list, "Meshes", "view_in_ar" );
		Kit.Text( meshes, "Nanite meshes import as", "field-label" );
		Kit.Choices( meshes,
		[
			("compress", "Unreal's fallback", "The reduced mesh the pack ships for non-Nanite rendering. Usually a few thousand triangles and close to the source in looks."),
			("tune", "Reduced from the source", "The fallback rebuilt at a percentage of the source's triangles. Takes a few seconds a mesh in Unreal."),
			("deblur", "Full source", "Every triangle Nanite has: often millions a mesh, and tens of megabytes."),
		], () => (int)Settings.Nanite, x => Settings.Nanite = (NaniteMode)x );
		var percent = meshes.AddChild( new ShownWhen( () => Settings.Nanite == NaniteMode.Percent ) );
		Kit.Segmented( percent, ["1%", "2%", "5%", "10%", "25%"], () => Settings.NanitePercentIndex, x => Settings.NanitePercentIndex = x );
		Kit.Text( meshes, "Triangle counts on the tiles follow this; Nanite meshes are marked.", "hint" );
		Kit.Toggle( meshes, "Generate LODs", "A five-level automatic chain. Off keeps full detail at every distance.",
			() => Settings.GenerateLods, x => Settings.GenerateLods = x );

		var materials = Section( list, "Materials on their own", "palette" );
		Kit.Segmented( materials, ["Material", "Terrain", "Decal"], () => Settings.MaterialOutputIndex, x => Settings.MaterialOutputIndex = x,
			icons: ["palette", "landscape", "approval"],
			tooltips:
			[
				"A complex.shader .vmat",
				"A .tmat terrain material: a tiling ground surface with height blending",
				"A .decal definition, masked by the colour's alpha",
			] );
		Kit.Text( materials, "Materials on a mesh are always .vmat: a model's slots can't hold a terrain material or a decal.", "hint" );

		var maps = Section( list, "Maps", "public" );
		Kit.Text( maps, "Import a map as", "field-label" );
		Kit.Segmented( maps, ["Prefab", "Scene"], () => Settings.MapOutputIndex, x => Settings.MapOutputIndex = x,
			icons: ["dataset", "public"],
			tooltips:
			[
				"The map's layout as a prefab, to drop into any scene",
				"A scene of its own. Importing again keeps the scene's own settings, like its navmesh",
			] );
		var lightRow = Kit.Box( maps, "inline-field" );
		Kit.Text( lightRow, "Light brightness", "field-label grow" );
		var light = Kit.Entry( lightRow, "entry number", Settings.LightScale.ToString( CultureInfo.InvariantCulture ), "1" );
		light.Tooltip = "Multiplies the converted lights. 1 is calibrated; Unreal leans on auto exposure s&box doesn't have, so dark interiors may want more.";
		light.OnTextEdited = x =>
		{
			if ( float.TryParse( x, NumberStyles.Float, CultureInfo.InvariantCulture, out var value ) && value > 0 )
				Settings.LightScale = value;
		};
		Kit.Text( maps, "Placed models are static and get colliders from their physics hulls.", "hint" );

		var overwrite = Section( list, "When a file already exists", "difference" );
		Kit.Toggle( overwrite, "Replace models", "Off keeps existing fbx and vmdl files; only new meshes are written.",
			() => Settings.OverwriteModels, x => Settings.OverwriteModels = x );
		Kit.Toggle( overwrite, "Replace materials", "Off keeps existing materials and their textures, so hand tuning survives.",
			() => Settings.OverwriteMaterials, x => Settings.OverwriteMaterials = x );
		Kit.Toggle( overwrite, "Replace map prefab or scene", "Off leaves an imported map's prefab or scene as it is.",
			() => Settings.OverwriteMap, x => Settings.OverwriteMap = x );

		return outputPath;
	}

	static Panel Section( Panel list, string title, string icon )
	{
		var section = Kit.Box( list, "section" );
		var head = Kit.Box( section, "section-head" );
		Kit.Icon( head, icon );
		Kit.Text( head, title );
		return section;
	}

	/// <summary>A group of settings that only shows while it means something.</summary>
	sealed class ShownWhen : Panel
	{
		readonly Func<bool> _shown;

		public ShownWhen( Func<bool> shown )
		{
			_shown = shown;
			AddClass( "shown-when" );
		}

		public override void Tick()
		{
			base.Tick();
			SetClass( "hidden", !_shown() );
		}
	}

	async void PickOutput()
	{
		var folder = await _window.PickFolder( string.IsNullOrEmpty( Settings.OutputFolder ) ? Project.Current?.GetAssetsPath() : Settings.OutputFolder );
		if ( string.IsNullOrEmpty( folder ) || !IsValid )
			return;

		Settings.OutputFolder = folder;
	}

	//
	// Notices
	//

	/// <summary>
	/// The bar under the toolbar for questions, results and errors - this window's stand-in for dialogs. With
	/// <paramref name="confirm"/> it asks, otherwise it tells and can list details like import warnings.
	/// </summary>
	void ShowNotice( string kind, string icon, string text, IReadOnlyList<string> details = null, string confirmText = null, Action confirm = null )
	{
		_notice.DeleteChildren( true );
		foreach ( var name in new[] { "confirm", "success", "error" } )
			_notice.SetClass( name, name == kind );
		_notice.RemoveClass( "hidden" );

		var row = Kit.Box( _notice, "notice-row" );
		Kit.Icon( row, icon, "notice-icon" );
		Kit.Text( row, text, "notice-text grow" );

		Panel detailList = null;
		if ( details is { Count: > 0 } )
		{
			detailList = Kit.Box( _notice, "notice-details hidden" );
			foreach ( var line in details )
				Kit.Text( detailList, line, "notice-detail" );

			Kit.Button( row, "list", Kit.Plural( details.Count, "warning", "warnings" ), () => detailList.SetClass( "hidden", !detailList.HasClass( "hidden" ) ) );
		}

		if ( confirm is not null )
		{
			Kit.Button( row, "check", confirmText, () =>
			{
				HideNotice();
				confirm();
			}, "button primary" );
			Kit.Button( row, "close", "Cancel", HideNotice );
			return;
		}

		Kit.IconButton( row, "close", "Dismiss", HideNotice );
	}

	void HideNotice()
	{
		_notice.AddClass( "hidden" );
		_notice.DeleteChildren( true );
	}
}
