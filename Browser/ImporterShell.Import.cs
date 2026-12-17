using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Editor.UnrealImporter;
using Sandbox;
using Kit = UnrealImporter.Panels.ImporterKit;

namespace UnrealImporter.Panels;

internal sealed partial class ImporterShell
{
	/// <summary>Why the import button can't run right now, or null when it can.</summary>
	string ImportBlocker()
	{
		if ( IsBusy ) return "An import is running";
		if ( !Catalog.HasProject ) return "Pick an Unreal project first";
		if ( !Settings.HasOutput ) return "Pick an output folder in the settings";
		if ( Catalog.SelectedCount == 0 ) return "Tick the meshes and materials to import";
		return null;
	}

	/// <summary>Locate ue_export.py and the right UnrealEditor-Cmd, saying what's missing when they can't be found.</summary>
	bool TryResolveTools( out string script, out string editorCmd )
	{
		editorCmd = null;
		script = HeadlessExporter.FindExportScript();
		if ( script is null )
		{
			ShowNotice( "error", "error", "Couldn't find Tools/ue_export.py in the importer library." );
			return false;
		}

		var engineVersion = UnrealLocator.ReadEngineAssociation( Catalog.UprojectPath );
		editorCmd = UnrealLocator.FindEditorCmd( engineVersion );
		if ( editorCmd is null )
		{
			ShowNotice( "error", "error", $"Couldn't find UnrealEditor-Cmd.exe for engine '{engineVersion}'. Is that Unreal version installed through the Epic Games launcher?" );
			return false;
		}

		return true;
	}

	void AskImportMap( CatalogEntry map )
	{
		if ( IsBusy )
			return;

		if ( !Settings.HasOutput )
		{
			ShowNotice( "error", "error", "Pick an output folder in the settings first." );
			return;
		}

		var what = Settings.MapOutput == MapOutput.Scene ? "a scene" : "a prefab";
		ShowNotice( "confirm", "public",
			$"Import {map.Display}? Every mesh the level uses is exported, and its layout becomes {what}. Big levels take a while.",
			confirmText: "Import map", confirm: () => _ = RunImport( map ) );
	}

	void StartImport()
	{
		if ( ImportBlocker() is not null )
			return;

		HideNotice();
		_ = RunImport( null );
	}

	/// <summary>
	/// Exports the ticked assets, or one map, through headless Unreal and imports what comes out. Everything ticked goes,
	/// whether it's in the folder being browsed or not.
	/// </summary>
	async Task RunImport( CatalogEntry map )
	{
		if ( IsBusy || !TryResolveTools( out var script, out var editorCmd ) )
			return;

		var selected = map is null ? Catalog.SelectedEntries() : new List<CatalogEntry>();
		var meshCount = selected.Count( x => x.Kind == AssetKind.Mesh );
		var what = map is not null ? map.Display
			: meshCount == selected.Count ? Kit.Plural( meshCount, "mesh", "meshes" )
			: meshCount == 0 ? Kit.Plural( selected.Count, "material", "materials" )
			: $"{Kit.Plural( meshCount, "mesh", "meshes" )} and {Kit.Plural( selected.Count - meshCount, "material", "materials" )}";

		using var progress = Application.Editor.ProgressSection();
		progress.Title = map is null ? "Exporting from Unreal" : $"Exporting map {map.Display}";
		if ( selected.Count > 0 )
			progress.TotalCount = selected.Count;

		_busy = CancellationTokenSource.CreateLinkedTokenSource( progress.GetCancel() );
		var token = _busy.Token;
		SetProgress( 0 );
		SetStatus( $"Exporting {what} through headless Unreal. This can take a few minutes." );

		try
		{
			var export = await HeadlessExporter.Run( editorCmd, Catalog.UprojectPath, selected.Select( x => x.GamePath ), script, token,
				mapGamePath: map?.GamePath, onProgress: ev => ApplyProgress( progress, ev ), naniteMode: Settings.NaniteArgument );

			if ( !export.Success )
			{
				ShowNotice( "error", "error", $"The export from Unreal failed: {export.Error ?? "no reason given."}" );
				SetStatus( "Export failed." );
				return;
			}

			progress.Title = map is null ? "Importing into s&box" : $"Importing map {map.Display}";
			var manifest = ImportManifest.Load( export.ManifestPath );
			var summary = await AssetImporter.Import( manifest, export.StagingDir, Settings.OutputFolder, token, Settings.Layout, Settings.Subfolder,
				generateLods: Settings.GenerateLods,
				lightScale: Settings.LightScale,
				materialOutput: Settings.MaterialOutput,
				perAssetFolderDepth: Settings.PerAssetDepth,
				maxTextureSize: Settings.MaxTextureSize,
				overwriteModels: Settings.OverwriteModels,
				overwriteMaterials: Settings.OverwriteMaterials,
				overwriteMap: Settings.OverwriteMap,
				mapOutput: Settings.MapOutput,
				flipNormalGreen: Settings.FlipNormalY,
				onProgress: ( done, total, name ) => ApplyProgress( progress, new ExportEvent( done, total, $"Importing {name}" ) ) );

			if ( !IsValid )
				return;

			var text = $"Imported {Kit.Plural( summary.Models, "model", "models" )}, {Kit.Plural( summary.Materials, "material", "materials" )} and {Kit.Plural( summary.Textures, "texture", "textures" )}{KeptNote( summary )}";
			text += map is null
				? $" into {ImporterSettings.Shorten( summary.OutputDir )}."
				: $", with {Kit.Plural( summary.Placements, "placement", "placements" )} in {ImporterSettings.Shorten( summary.PrefabPath )}.";

			ShowNotice( "success", "check_circle", text, summary.Warnings );
			SetStatus( "Done." );
		}
		catch ( OperationCanceledException )
		{
			if ( !IsValid ) return;
			ShowNotice( "error", "cancel", "Import cancelled. Files already written stay." );
			SetStatus( "Cancelled." );
		}
		catch ( Exception e )
		{
			Log.Warning( $"Unreal import failed: {e}" );
			if ( !IsValid ) return;
			ShowNotice( "error", "error", $"Import failed: {e.Message}" );
			SetStatus( "Import failed; the console has the details." );
		}
		finally
		{
			_busy?.Dispose();
			_busy = null;
		}
	}

	/// <summary>" (kept N existing ...)" when overwrite toggles left files alone.</summary>
	static string KeptNote( ImportSummary summary )
	{
		var parts = new List<string>();
		if ( summary.SkippedModels > 0 ) parts.Add( Kit.Plural( summary.SkippedModels, "existing model", "existing models" ) );
		if ( summary.SkippedMaterials > 0 ) parts.Add( Kit.Plural( summary.SkippedMaterials, "existing material", "existing materials" ) );
		return parts.Count == 0 ? "" : $" (kept {string.Join( " and ", parts )})";
	}

	/// <summary>Push a live export/import event into the editor's progress toast, the progress bar and the status line.</summary>
	void ApplyProgress( global::Editor.IProgressSection progress, ExportEvent ev )
	{
		if ( ev.Total is > 0 )
			progress.TotalCount = ev.Total.Value;
		if ( ev.Done is > 0 )
			progress.Current = ev.Done.Value;

		if ( ev.Done is > 0 && ev.Total is > 0 )
			SetProgress( (float)ev.Done.Value / ev.Total.Value );

		if ( string.IsNullOrEmpty( ev.Message ) )
			return;

		progress.Subtitle = ev.Message;
		SetStatus( ev.Done is > 0 && ev.Total is > 0 ? $"[{ev.Done}/{ev.Total}] {ev.Message}" : ev.Message );
	}

	void SetProgress( float fraction )
	{
		if ( IsValid )
			_progressFill.Style.Width = Sandbox.UI.Length.Percent( Math.Clamp( fraction, 0, 1 ) * 100 );
	}
}
