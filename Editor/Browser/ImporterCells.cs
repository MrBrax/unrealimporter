using Editor.UnrealImporter;
using Sandbox.UI;
using Kit = UnrealImporter.Panels.ImporterKit;

namespace UnrealImporter.Panels;

/// <summary>
/// One asset in the browser, in whichever view is showing: a big thumbnail with its name under it, a tile with the
/// details beside it, or a row of columns. Clicking it ticks it for import; a map asks to import itself instead.
/// </summary>
internal sealed class AssetCell : Panel
{
	readonly CatalogEntry _entry;
	readonly Panel _thumb;
	readonly Label _check, _meta, _triangles;
	long _shownTriangles = -2;

	public AssetCell( ImporterShell shell, CatalogEntry entry, BrowserView view )
	{
		_entry = entry;
		AddClass( "asset" );
		AddClass( ViewClass( view ) );
		AddClass( entry.Kind.ToString().ToLowerInvariant() );
		Tooltip = entry.Display;
		AddEventListener( "onclick", e => shell.ClickEntry( entry, e as MousePanelEvent ) );

		if ( view == BrowserView.Details )
		{
			_check = Kit.Icon( this, CheckIcon( entry ), "check" );
			_thumb = Kit.Box( this, "thumb" );
			Kit.Icon( _thumb, KindIcon( entry.Kind ), "placeholder" );
			Kit.Text( this, entry.Name, "name" );
			Kit.Text( this, KindName( entry.Kind ), "column kind" );
			_triangles = Kit.Text( this, "", "column number" );
			Kit.Text( this, Kit.FormatSize( entry.SizeBytes ), "column number" );
			Kit.Text( this, entry.Folder.Path, "column folder" );
		}
		else
		{
			_thumb = Kit.Box( this, "thumb" );
			Kit.Icon( _thumb, KindIcon( entry.Kind ), "placeholder" );
			_check = Kit.Icon( _thumb, CheckIcon( entry ), "check" );
			Kit.Icon( _thumb, KindIcon( entry.Kind ), "badge" ).Tooltip = KindName( entry.Kind );

			var info = Kit.Box( this, "info" );
			Kit.Text( info, entry.Name, "name" );
			if ( view == BrowserView.Tiles ) Kit.Text( info, entry.Folder.Path, "folder-path" );
			_meta = Kit.Text( info, "", "meta" );
		}

		ShowThumbnail();
	}

	async void ShowThumbnail()
	{
		if ( !UassetThumbnail.TryGetCached( _entry.AbsPath, out var texture ) )
			texture = await UassetThumbnail.LoadAsync( _entry.AbsPath );

		if ( !IsValid || texture is null )
			return;

		_thumb.Style.BackgroundImage = texture;
		_thumb.AddClass( "has-image" );
	}

	public override void Tick()
	{
		base.Tick();

		SetClass( "selected", _entry.Selected );
		_check.Text = CheckIcon( _entry );

		if ( _shownTriangles == _entry.Triangles )
			return;

		_shownTriangles = _entry.Triangles;
		var triangles = _entry.Triangles >= 0 ? $"{Kit.FormatCount( _entry.Triangles )} tris" : "";

		if ( _triangles is not null )
			_triangles.Text = triangles;

		if ( _meta is not null )
			_meta.Text = _entry.Kind switch
			{
				AssetKind.Map => "Map · click to import",
				AssetKind.Material => $"Material · {Kit.FormatSize( _entry.SizeBytes )}",
				_ => string.IsNullOrEmpty( triangles ) ? Kit.FormatSize( _entry.SizeBytes ) : $"{triangles} · {Kit.FormatSize( _entry.SizeBytes )}",
			};
	}

	static string CheckIcon( CatalogEntry entry )
		=> entry.Kind == AssetKind.Map ? "" : entry.Selected ? "check_box" : "check_box_outline_blank";

	public static string ViewClass( BrowserView view ) => view switch
	{
		BrowserView.LargeIcons => "large",
		BrowserView.Icons => "medium",
		BrowserView.Tiles => "tiles",
		_ => "details",
	};

	public static string KindIcon( AssetKind kind ) => kind switch
	{
		AssetKind.Mesh => "view_in_ar",
		AssetKind.Material => "palette",
		_ => "public",
	};

	public static string KindName( AssetKind kind ) => kind switch
	{
		AssetKind.Mesh => "Static mesh",
		AssetKind.Material => "Material",
		_ => "Map",
	};
}

/// <summary>
/// A subfolder of the folder being browsed. Clicking opens it; its checkbox ticks or unticks everything inside.
/// </summary>
internal sealed class FolderCell : Panel
{
	readonly CatalogFolder _folder;
	readonly Label _check;

	public FolderCell( ImporterShell shell, CatalogFolder folder, BrowserView view )
	{
		_folder = folder;
		AddClass( "asset folder" );
		AddClass( AssetCell.ViewClass( view ) );
		Tooltip = folder.Path;
		AddEventListener( "onclick", () => shell.OpenFolder( folder ) );

		if ( view == BrowserView.Details )
		{
			_check = Kit.Icon( this, "", "check" );
			Kit.Icon( Kit.Box( this, "thumb" ), "folder", "placeholder" );
			Kit.Text( this, folder.Name, "name" );
			Kit.Text( this, "Folder", "column kind" );
			Kit.Text( this, "", "column number" );
			Kit.Text( this, Summary( folder ), "column number wide" );
		}
		else
		{
			var thumb = Kit.Box( this, "thumb" );
			Kit.Icon( thumb, "folder", "placeholder" );
			_check = Kit.Icon( thumb, "", "check" );

			var info = Kit.Box( this, "info" );
			Kit.Text( info, folder.Name, "name" );
			Kit.Text( info, Summary( folder ), "meta" );
		}

		_check.AddEventListener( "onclick", e =>
		{
			e.StopPropagation();
			shell.ToggleFolder( folder );
		} );
	}

	public override void Tick()
	{
		base.Tick();

		_check.Text = FolderCheckIcon( _folder );
		_check.SetClass( "hidden", _folder.Selectable == 0 );
		SetClass( "selected", _folder.Selectable > 0 && _folder.Selected == _folder.Selectable );
		SetClass( "partial", _folder.Selected > 0 && _folder.Selected < _folder.Selectable );
	}

	public static string FolderCheckIcon( CatalogFolder folder )
		=> folder.Selected == 0 ? "check_box_outline_blank"
			: folder.Selected == folder.Selectable ? "check_box"
			: "indeterminate_check_box";

	public static string Summary( CatalogFolder folder )
	{
		var parts = new System.Collections.Generic.List<string>();
		if ( folder.Meshes > 0 ) parts.Add( Kit.Plural( folder.Meshes, "mesh", "meshes" ) );
		if ( folder.Materials > 0 ) parts.Add( Kit.Plural( folder.Materials, "material", "materials" ) );
		if ( folder.Maps > 0 ) parts.Add( Kit.Plural( folder.Maps, "map", "maps" ) );
		return parts.Count == 0 ? "Empty" : string.Join( " · ", parts );
	}
}

/// <summary>
/// A folder in the sidebar tree: the arrow opens it in the tree, the checkbox ticks it, the rest browses to it.
/// </summary>
internal sealed class FolderTreeRow : Panel
{
	readonly ImporterShell _shell;
	readonly CatalogFolder _folder;
	readonly Label _check, _icon;

	public FolderTreeRow( ImporterShell shell, CatalogFolder folder, bool expanded )
	{
		_shell = shell;
		_folder = folder;
		AddClass( "tree-row" );
		Style.PaddingLeft = Length.Pixels( 6 + folder.Depth * 14 );
		Tooltip = string.IsNullOrEmpty( folder.Path ) ? "Content" : folder.Path;
		AddEventListener( "onclick", () => shell.OpenFolder( folder ) );

		var arrow = Kit.Icon( this, folder.HasSubfolders ? (expanded ? "expand_more" : "chevron_right") : "", "arrow" );
		arrow.AddEventListener( "onclick", e =>
		{
			e.StopPropagation();
			shell.ToggleExpanded( folder );
		} );

		_check = Kit.Icon( this, "", "check" );
		_check.AddEventListener( "onclick", e =>
		{
			e.StopPropagation();
			shell.ToggleFolder( folder );
		} );

		_icon = Kit.Icon( this, "folder", "folder-icon" );
		Kit.Text( this, folder.Name, "name" );
		Kit.Text( this, $"{folder.Selectable + folder.Maps:N0}", "count" );
	}

	public override void Tick()
	{
		base.Tick();

		var current = _shell.CurrentFolder == _folder;
		SetClass( "current", current );
		_icon.Text = current ? "folder_open" : "folder";
		_check.Text = FolderCell.FolderCheckIcon( _folder );
		_check.SetClass( "on", _folder.Selected > 0 );
		_check.SetClass( "hidden", _folder.Selectable == 0 );
	}
}
