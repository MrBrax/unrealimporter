using Editor;
using Sandbox;

namespace UnrealImporter.Panels;

/// <summary>
/// Opens the Unreal Importer: pick an Unreal project, tick the static meshes and materials to bring over, and export
/// them to s&amp;box (FBX + vmat + vmdl) through a headless Unreal pass. A panel UI window, not a Qt widget.
/// </summary>
public static class ImporterWindow
{
	static PanelWindow _window;

	public static void Open()
	{
		if ( _window is { IsOpen: true } )
		{
			_window.Show();
			_window.Focus();
			return;
		}

		_window = new PanelWindow( "Unreal Importer", new Vector2( 1440, 880 ) )
		{
			BackgroundColor = ImporterStyles.Background,
			MinSize = new Vector2( 1040, 600 )
		};

		_window.Root.AddClass( "uim-root" );
		_window.Root.StyleSheet.Parse( ImporterStyles.Sheet );
		_window.Root.AddChild( new ImporterShell( _window ) );
	}
}

/// <summary>
/// The Tools menu entry. The editor rebuilds that menu from [EditorApp] widgets only, clearing anything [Menu] put there,
/// and creates and shows the widget when picked - so this one opens the panel window instead and never appears itself.
/// </summary>
[EditorApp( "Unreal Importer", "move_to_inbox", "Import Unreal / Fab meshes, materials and maps into s&box" )]
public sealed class ImporterLauncher : Widget
{
	public ImporterLauncher() : base( null ) { }

	public override void Show()
	{
		ImporterWindow.Open();
		Destroy();
	}
}
