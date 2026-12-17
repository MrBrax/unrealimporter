# Unreal Importer

A drop-in s&box editor tool that imports Unreal Engine / Fab static meshes into s&box as
`.vmdl` + `.vmat` + textures.

It drives a headless Unreal pass (`UnrealEditor-Cmd.exe -run=pythonscript`) to pull raw
FBX/PNG out of a `.uproject`, then generates the s&box assets from that staging folder
inside the editor.

## Requirements

- s&box (editor)
- A local Unreal Engine install matching the source project's `EngineAssociation`
  (found via the registry, then the standard Epic Games install root)
- The Unreal project you're importing from, as a `.uproject` folder

## Usage

1. In the s&box editor, open **Tools → Unreal Importer**.
2. Pick the Unreal project folder (the one containing the `.uproject`).
3. Tick the static meshes you want.
4. Choose an output folder (defaults to `Assets/unrealimport`), pick a layout, and export.

The editor may be unresponsive while Unreal runs.

### Output layouts

| Layout | FBX + vmdl | vmat + textures | Map prefab |
| --- | --- | --- | --- |
| **Grouped** (default) | `<output>/models` | `<output>/materials`, `<output>/textures` | `<output>` |
| **Flat** | `<output>` | `<output>` | `<output>` |
| **Classic Source** | `Assets/models/<sub>` | `Assets/materials/<sub>` | `Assets/prefabs/<sub>` |

Classic Source ignores the picked output folder and hangs off the project's `Assets` root
instead, type-first like a Source game. Its subfolder is free text (`Props/Barrels` nests);
leave it empty to write straight into `Assets/models` and `Assets/materials`.

## How it works

| Stage | Where | What |
| --- | --- | --- |
| Export | `Tools/ue_export.py` | Runs inside headless Unreal. Emits FBX + PNG + `manifest.json` per mesh. Produces nothing s&box specific. |
| Import | `Import/AssetImporter.cs` | Reads the manifest, generates `.vmdl` / `.vmat` via `Kv3Writer`. |
| Textures | `Import/TextureProcessor.cs` | RMA channel splitting, normal-map green flip, tint baking. |
| Engine lookup | `Import/UnrealLocator.cs` | Finds `UnrealEditor-Cmd.exe` for the project's engine version. |

## Installing

The repo is plain editor code with no `.sbproj`: drop it anywhere inside your project's
`Editor` folder and it compiles into the editor assembly. As a submodule:

```
git submodule add https://github.com/MrBrax/unrealimporter.git Editor/Libraries/unrealimporter
```

Don't put it under a folder named `Editor` or `UnitTest` inside the project's `Editor`
folder: s&box skips folders with those names when compiling.

`HeadlessExporter.FindExportScript()` looks for `Tools/ue_export.py` at
`Editor/Libraries/unrealimporter` first, then searches the rest of the `Editor` folder.
