using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Editor.Mcp;
using Sandbox;

namespace Editor.UnrealImporter;

// TEMPORARY verification tool - delete once scene import scale is confirmed.
[McpToolset( "unrealimporter", "Unreal importer debug tools" )]
public static class SceneDebugTools
{
	/// <summary>Run AssetImporter.Import on a staging folder (manifest.json + FBX + PNG).</summary>
	/// <param name="stagingDir">Staging folder containing manifest.json.</param>
	/// <param name="outputFolder">Output folder inside the project's Assets/.</param>
	/// <param name="layout">Grouped (default), Flat, ClassicSource or PerAsset.</param>
	/// <param name="materialOutput">Material (default), Terrain or Decal.</param>
	/// <param name="perAssetFolderDepth">PerAsset layout: folders up the /Game path to name each folder after (0 = own name).</param>
	/// <param name="maxTextureSize">Cap every written texture's longest edge, downscaling bigger sources (0 = keep as-is).</param>
	[McpTool( "unreal_scene_import_test" )]
	public static async Task<string> SceneImportTest( string stagingDir, string outputFolder, string layout = null, string materialOutput = null, int perAssetFolderDepth = 0, int maxTextureSize = 0 )
	{
		var manifestPath = Path.Combine( stagingDir, "manifest.json" );
		if ( !File.Exists( manifestPath ) )
			return $"no manifest.json in {stagingDir}";

		if ( !System.Enum.TryParse<ImportLayout>( layout ?? "Grouped", ignoreCase: true, out var importLayout ) )
			return $"unknown layout '{layout}'";
		if ( !System.Enum.TryParse<MaterialOutput>( materialOutput ?? "Material", ignoreCase: true, out var matOutput ) )
			return $"unknown material output '{materialOutput}'";

		var manifest = ImportManifest.Load( manifestPath );
		var summary = await AssetImporter.Import( manifest, stagingDir, outputFolder, CancellationToken.None, importLayout, materialOutput: matOutput, perAssetFolderDepth: perAssetFolderDepth, maxTextureSize: maxTextureSize );

		var result = $"models={summary.Models} materials={summary.Materials} textures={summary.Textures} " +
			$"placements={summary.Placements} prefab={summary.PrefabPath ?? "(none)"}";
		if ( summary.Warnings.Count > 0 )
			result += "\nwarnings:\n - " + string.Join( "\n - ", summary.Warnings.Take( 10 ) );

		return result;
	}

	/// <summary>TEMP: read tri/vert counts from a .uasset via UassetMeshStats.</summary>
	/// <param name="uassetPath">Absolute path to a .uasset.</param>
	[McpTool( "unreal_meshstats_test" )]
	public static async Task<string> MeshStatsTest( string uassetPath )
	{
		var stats = await UassetMeshStats.LoadAsync( uassetPath );
		if ( stats is null )
			return "no stats found";

		return $"tris={stats.Triangles} verts={stats.Vertices} mats={stats.Materials} lods={stats.LODs}";
	}

	/// <summary>TEMP: run a small headless export and log the live progress events (verifies log tailing).</summary>
	/// <param name="uprojectPath">Absolute path to the .uproject.</param>
	/// <param name="assets">';'-separated /Game asset paths to export.</param>
	[McpTool( "unreal_export_progress_test" )]
	public static async Task<string> ExportProgressTest( string uprojectPath, string assets )
	{
		var script = HeadlessExporter.FindExportScript();
		var editorCmd = UnrealLocator.FindEditorCmd( UnrealLocator.ReadEngineAssociation( uprojectPath ) );
		if ( script is null || editorCmd is null )
			return "tools not found";

		var events = new List<string>();
		var result = await HeadlessExporter.Run( editorCmd, uprojectPath, assets.Split( ';' ), script, System.Threading.CancellationToken.None,
			onProgress: ev =>
			{
				var line = $"{ev.Done}/{ev.Total} {ev.Message}";
				events.Add( line );
				Log.Info( $"UEPROG {line}" );
			} );

		return $"success={result.Success} events={events.Count}\n" + string.Join( "\n", events.TakeLast( 12 ) );
	}

	/// <summary>
	/// TEMP: synthetic tail test - fake process + slowly-written log, mirroring Run's async
	/// shape (pre-await emit, Task.Run hop, TailLog). Records each event's elapsed ms and
	/// thread id, so a dead heartbeat or an off-main-thread callback is visible directly.
	/// </summary>
	/// <summary>TEMP: same tail test but detached - returns immediately, events go to Log.Info with real console timestamps.</summary>
	[McpTool( "unreal_tail_selftest_detached" )]
	public static string TailSelfTestDetached()
	{
		_ = TailSelfTest( viaLog: true );
		return "started - read the console in ~15s, filter TAILTEST";
	}

	[McpTool( "unreal_tail_selftest" )]
	public static async Task<string> TailSelfTest( bool viaLog = false )
	{
		var mainThread = System.Environment.CurrentManagedThreadId;
		var hadContext = SynchronizationContext.Current is not null;
		var log = Path.Combine( Path.GetTempPath(), "unrealimporter_tailtest.log" );
		if ( File.Exists( log ) )
			File.Delete( log );

		var events = new List<string>();
		var sw = System.Diagnostics.Stopwatch.StartNew();
		void On( ExportEvent ev )
		{
			var line = $"{sw.ElapsedMilliseconds,6}ms t{System.Environment.CurrentManagedThreadId} {ev.Done}/{ev.Total} {ev.Message}";
			events.Add( line );
			if ( viaLog )
				Log.Info( $"TAILTEST {line}" );
		}

		On( new ExportEvent( null, null, "pre-await" ) );
		await Task.Run( () => Thread.Sleep( 300 ) );
		On( new ExportEvent( null, null, "post-taskrun" ) );

		var psi = new System.Diagnostics.ProcessStartInfo
		{
			FileName = "cmd.exe",
			Arguments = "/c ping -n 13 127.0.0.1 > nul",
			UseShellExecute = false,
			CreateNoWindow = true,
		};
		using var proc = System.Diagnostics.Process.Start( psi );

		// See HeadlessExporter.Run: Process state blocks the main thread while the child
		// lives, so the one blocking wait lives on the thread pool.
		var exitTask = Task.Run( proc.WaitForExit );

		// Burst-and-silence writer: the 5s quiet stretch is where heartbeats must show.
		_ = Task.Run( async () =>
		{
			async Task W( string s ) => await File.AppendAllTextAsync( log, s + "\r\n" );
			await Task.Delay( 1000 ); await W( "[t][  0]LogInit: booting" );
			await Task.Delay( 2000 ); await W( "[t][  0]LogAssetRegistry: scan started" );
			await Task.Delay( 5000 ); await W( "[t][  0]LogPython: === ue_export: 2 selected ===" );
			await Task.Delay( 1000 ); await W( "[t][  0]LogPython: [1/2] SM_TestA" );
			await Task.Delay( 1000 ); await W( "[t][  0]LogPython: [2/2] SM_TestB" );
		} );

		var tail = HeadlessExporter.TailLog( exitTask, log, On );
		await exitTask;
		await tail;

		return $"mainThread={mainThread} syncContext={hadContext} events={events.Count}\n" + string.Join( "\n", events );
	}

	/// <summary>Open the Unreal Importer window, for checking its UI.</summary>
	[McpTool( "unreal_open_import_window" )]
	public static string OpenImportWindow()
	{
		global::UnrealImporter.Panels.ImporterWindow.Open();
		return "opened";
	}

	/// <summary>Load a model and report its bounds in inches.</summary>
	/// <param name="modelPath">Model content path, e.g. "unrealimport/models/x.vmdl".</param>
	[McpTool( "unreal_model_bounds" )]
	public static string ModelBounds( string modelPath )
	{
		var model = Model.Load( modelPath );
		if ( model is null || model.IsError )
			return $"failed to load {modelPath}";

		var b = model.Bounds;
		return $"size=({b.Size.x:0.##}, {b.Size.y:0.##}, {b.Size.z:0.##}) in  mins=({b.Mins.x:0.##},{b.Mins.y:0.##},{b.Mins.z:0.##}) maxs=({b.Maxs.x:0.##},{b.Maxs.y:0.##},{b.Maxs.z:0.##})";
	}

	/// <summary>Bounds of every .vmdl in a folder, one json object per line.</summary>
	/// <param name="folder">Absolute folder containing .vmdl files.</param>
	[McpTool( "unreal_all_model_bounds" )]
	public static string AllModelBounds( string folder )
	{
		var sb = new System.Text.StringBuilder();
		foreach ( var f in Directory.EnumerateFiles( folder, "*.vmdl" ) )
		{
			var rel = Path.GetRelativePath( Sandbox.Project.Current.GetAssetsPath(), f ).Replace( '\\', '/' );
			var model = Model.Load( rel );
			if ( model is null || model.IsError )
			{
				sb.AppendLine( $"{{\"model\":\"{Path.GetFileName( f )}\",\"error\":true}}" );
				continue;
			}

			var b = model.Bounds;
			sb.AppendLine( System.FormattableString.Invariant(
				$"{{\"model\":\"{Path.GetFileName( f )}\",\"min\":[{b.Mins.x:0.###},{b.Mins.y:0.###},{b.Mins.z:0.###}],\"max\":[{b.Maxs.x:0.###},{b.Maxs.y:0.###},{b.Maxs.z:0.###}]}}" ) );
		}
		return sb.ToString();
	}
}
