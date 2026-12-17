using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Sandbox;

namespace Editor.UnrealImporter;

/// <summary>What an imported map becomes on disk.</summary>
public enum MapOutput
{
	/// <summary>A .prefab - drop it into any scene.</summary>
	Prefab,

	/// <summary>A standalone .scene.</summary>
	Scene,
}

/// <summary>
/// Turns a manifest "scene" section (raw Unreal placements + lights) into an s&amp;box
/// .prefab or .scene: one static GameObject per placement with a ModelRenderer and a
/// static ModelCollider, plus Point/Spot/Directional lights.
///
/// The output is built as a REAL temporary Scene through the engine's own object model
/// (GameObjects, Components) and saved with the engine's serializers - the prefab via
/// EditorUtility.Prefabs.ConvertGameObjectToPrefab (which keeps the root guid and
/// refreshes live instances when overwriting), the scene via SceneFile + SaveToDisk
/// (which preserves a re-imported scene's SceneProperties). No hand-written JSON.
///
/// Coordinate conversion (Unreal cm left-handed X-fwd/Y-right/Z-up -> Source inch
/// right-handed X-fwd/Y-left/Z-up) mirrors across the XZ plane:
///   position (x, -y, z) / 2.54      quaternion mirror: (-x, y, -z, w)
///
/// The FBX mesh path adds a twist: UE's exporter negates Y and Source 2's importer
/// rotates 90°, so an imported mesh's local axes are UE's with X and Y SWAPPED
/// (verified against UE bounding boxes: sbox (x,y,z) = ue (y,x,z)/2.54). A model
/// placement must compensate: R' = S·R·M, i.e. the mirrored quaternion post-multiplied
/// by yaw -90, and non-uniform scale swaps x/y. Lights carry no mesh, so they use the
/// plain mirror.
/// </summary>
public static class ScenePrefabBuilder
{
	const float UeToInch = 1f / 2.54f;

	/// <summary>
	/// Build &lt;scene name&gt;.prefab or .scene under outputRoot. modelsByGamePath maps the
	/// manifest's /Game mesh paths to imported vmdl content paths; mirroredByGamePath the
	/// variants for mirrored (odd-negative-scale) placements. When overwrite is false an
	/// existing file is left untouched. Returns the written (or kept) file's absolute path.
	/// </summary>
	public static string Build( ManifestScene scene, IReadOnlyDictionary<string, string> modelsByGamePath, string outputRoot, List<string> warnings,
		IReadOnlyDictionary<string, string> mirroredByGamePath = null, float lightScale = 1f, MapOutput output = MapOutput.Prefab, bool overwrite = true )
	{
		var name = Sanitize( scene.Name );
		var path = Path.Combine( outputRoot, name + (output == MapOutput.Scene ? ".scene" : ".prefab") );

		if ( !overwrite && File.Exists( path ) )
		{
			warnings.Add( $"scene: {Path.GetFileName( path )} already exists and map overwrite is off - kept as-is." );
			return path;
		}

		var missingMeshes = new HashSet<string>();
		var missingMirrors = new HashSet<string>();

		// A throwaway scene holds the real object graph while we build and serialize it.
		var buildScene = new Scene();
		try
		{
			using ( buildScene.Push() )
			{
				// Prefabs hang everything off one root; a scene's placements sit at top level.
				GameObject root = null;
				if ( output == MapOutput.Prefab )
				{
					root = buildScene.CreateObject();
					root.Name = name;
					root.Flags |= GameObjectFlags.Static;
				}

				foreach ( var p in scene.Placements ?? new() )
				{
					if ( string.IsNullOrEmpty( p.Mesh ) || !modelsByGamePath.TryGetValue( p.Mesh, out var vmdl ) )
					{
						if ( p.Mesh is not null )
							missingMeshes.Add( p.Mesh );
						continue;
					}

					// True mirrors (odd negative axes) swap to the mirrored model variant.
					if ( p.Scale is { Length: >= 3 } && NegativeCount( p.Scale ) % 2 == 1 )
					{
						if ( mirroredByGamePath is not null && mirroredByGamePath.TryGetValue( p.Mesh, out var mirrored ) )
							vmdl = mirrored;
						else
							missingMirrors.Add( p.Mesh );
					}

					var model = Model.Load( vmdl );
					if ( model is null || model.IsError )
					{
						missingMeshes.Add( p.Mesh );
						continue;
					}

					var go = CreateObject( buildScene, root, p.Name, p.Pos, p.Rot, p.Scale, isMesh: true );

					var renderer = go.Components.Create<ModelRenderer>();
					renderer.Model = model;

					// Imported maps never move - static collision plus the Static flag lets
					// physics, navmesh and cached shadow maps treat them as immovable.
					var collider = go.Components.Create<ModelCollider>();
					collider.Model = model;
					collider.Static = true;
				}

				foreach ( var l in scene.Lights ?? new() )
					CreateLight( buildScene, root, l, lightScale );

				foreach ( var m in missingMirrors )
					warnings.Add( $"scene: no mirrored model for {m}, its flipped placements will render inside-out." );

				foreach ( var m in missingMeshes )
					warnings.Add( $"scene: no imported model for {m}, its placements were skipped." );

				if ( output == MapOutput.Prefab )
				{
					// Keeps the root guid when overwriting, so scene instances of the prefab
					// stay linked and refresh in every open editor session.
					if ( EditorUtility.Prefabs.ConvertGameObjectToPrefab( root, path ) is null )
						warnings.Add( $"scene: failed to write {Path.GetFileName( path )} - see console." );
				}
				else
				{
					SaveSceneFile( buildScene, path, warnings );
				}
			}
		}
		finally
		{
			buildScene.Destroy();
		}

		return path;
	}

	/// <summary>
	/// Save the build scene's objects as a .scene through the asset system. A re-import
	/// updates the EXISTING SceneFile resource - its id, SceneProperties (navmesh setup
	/// and the like) and any user tuning outside GameObjects survive.
	/// </summary>
	static void SaveSceneFile( Scene buildScene, string path, List<string> warnings )
	{
		var asset = global::Editor.AssetSystem.FindByPath( path ) ?? global::Editor.AssetSystem.CreateResource( "scene", path );
		if ( asset is null )
		{
			warnings.Add( $"scene: could not create {Path.GetFileName( path )} - see console." );
			return;
		}

		if ( !asset.TryLoadResource<SceneFile>( out var file ) || file is null )
			file = new SceneFile { Id = Guid.NewGuid() };

		if ( file.Id == Guid.Empty )
			file.Id = Guid.NewGuid();

		file.GameObjects = buildScene.Children
			.Select( c => c.Serialize() )
			.Where( j => j is not null )
			.ToArray();

		if ( !asset.SaveToDisk( file ) )
			warnings.Add( $"scene: failed to save {Path.GetFileName( path )} - see console." );
	}

	/// <summary>
	/// A static GameObject at the converted Unreal transform, parented under root (or the
	/// scene itself when root is null).
	/// </summary>
	static GameObject CreateObject( Scene scene, GameObject root, string name, float[] uePos, float[] ueRot, float[] ueScale, bool isMesh )
	{
		var go = scene.CreateObject();
		if ( root is not null )
			go.Parent = root;

		go.Name = string.IsNullOrEmpty( name ) ? "unnamed" : name;
		go.Flags |= GameObjectFlags.Static;

		var scale = ueScale ?? new float[] { 1, 1, 1 };
		if ( isMesh && scale.Length >= 3 )
			scale = new[] { scale[1], scale[0], scale[2] };   // mesh local axes are swapped

		var rot = ConvertRotation( ueRot, isMesh );
		(rot, scale) = ResolveNegativeScale( rot, scale );

		var pos = ConvertPosition( uePos );
		go.LocalPosition = new Vector3( pos[0], pos[1], pos[2] );
		go.LocalRotation = new Rotation( rot[0], rot[1], rot[2], rot[3] );
		go.LocalScale = new Vector3( scale[0], scale[1], scale.Length > 2 ? scale[2] : 1f );

		return go;
	}

	static void CreateLight( Scene scene, GameObject root, ManifestLight l, float lightScale )
	{
		var go = CreateObject( scene, root, l.Name ?? l.Type, l.Pos, l.Rot, null, isMesh: false );
		var color = LightColor( l, lightScale );

		switch ( l.Type )
		{
			case "point":
			{
				var light = go.Components.Create<PointLight>();
				light.LightColor = color;
				light.Radius = Round( (l.Radius ?? 1000f) * UeToInch );
				break;
			}
			case "spot":
			{
				var light = go.Components.Create<SpotLight>();
				light.LightColor = color;
				light.Radius = Round( (l.Radius ?? 1000f) * UeToInch );
				light.ConeInner = Round( l.InnerCone ?? 30f );
				light.ConeOuter = Round( l.OuterCone ?? 45f );
				break;
			}
			case "directional":
			{
				var light = go.Components.Create<DirectionalLight>();
				light.LightColor = color;
				light.Shadows = true;
				break;
			}
			default:
				go.Destroy();
				break;
		}
	}

	static int NegativeCount( float[] s ) => (s[0] < 0 ? 1 : 0) + (s[1] < 0 ? 1 : 0) + (s[2] < 0 ? 1 : 0);

	// 180° rotations about local X / Y / Z, quaternion xyzw.
	static readonly float[][] Rot180 = { new float[] { 1, 0, 0, 0 }, new float[] { 0, 1, 0, 0 }, new float[] { 0, 0, 1, 0 } };

	/// <summary>
	/// s&amp;box doesn't flip triangle winding for negative GameObject scale, so negative axes
	/// must not reach the output. diag(-a,-b,c) == rot180_z * diag(a,b,c): an EVEN number of
	/// negative axes folds into a 180° local rotation (about the remaining positive axis).
	/// An ODD count is a true mirror, served by the model's mirrored variant M = diag(-1,1,1)
	/// (ScaleAndMirror across local X). The sign pattern factors as sign = M * Q with Q a
	/// 180° rotation (sign matrices commute): negative x -> Q = identity; negative y ->
	/// rot180_z; negative z -> rot180_y; all three -> rot180_x. Callers pick the mirrored
	/// model for odd counts.
	/// </summary>
	static (float[] rot, float[] scale) ResolveNegativeScale( float[] rot, float[] scale )
	{
		if ( scale.Length < 3 || NegativeCount( scale ) == 0 )
			return (rot, scale);

		int negatives = NegativeCount( scale );
		int axis = -1;
		if ( negatives == 2 )
		{
			axis = Array.FindIndex( scale, v => v >= 0 );      // rotate about the positive axis
		}
		else if ( negatives == 1 )
		{
			// X-mirrored model: sign pattern (-,+,+) is the model itself; (+,-,+) needs
			// rot180 about Z on top of it; (+,+,-) rot180 about Y.
			int neg = Array.FindIndex( scale, v => v < 0 );
			axis = neg switch { 1 => 2, 2 => 1, _ => -1 };
		}
		else if ( negatives == 3 )
		{
			axis = 0;                                          // (-,-,-) = M * rot180_x
		}

		if ( axis >= 0 )
			rot = MulQuat( rot, Rot180[axis] );

		return (rot, new[] { Math.Abs( scale[0] ), Math.Abs( scale[1] ), Math.Abs( scale[2] ) });
	}

	static float[] ConvertPosition( float[] p )
	{
		if ( p is null || p.Length < 3 )
			return new float[] { 0, 0, 0 };

		return new[] { p[0] * UeToInch, -p[1] * UeToInch, p[2] * UeToInch };
	}

	// Yaw -90: compensates the X<->Y swap the FBX mesh pipeline bakes into mesh space.
	static readonly float[] MeshAxisFix = { 0, 0, -0.70710678f, 0.70710678f };

	static float[] ConvertRotation( float[] q, bool isMesh )
	{
		if ( q is null || q.Length < 4 )
			q = new float[] { 0, 0, 0, 1 };

		var mirrored = new[] { -q[0], q[1], -q[2], q[3] };
		return isMesh ? MulQuat( mirrored, MeshAxisFix ) : mirrored;
	}

	/// <summary>Hamilton product a*b (xyzw): rotation b in local space followed by a.</summary>
	static float[] MulQuat( float[] a, float[] b )
	{
		return new[]
		{
			a[3] * b[0] + a[0] * b[3] + a[1] * b[2] - a[2] * b[1],
			a[3] * b[1] - a[0] * b[2] + a[1] * b[3] + a[2] * b[0],
			a[3] * b[2] + a[0] * b[1] - a[1] * b[0] + a[2] * b[3],
			a[3] * b[3] - a[0] * b[0] - a[1] * b[1] - a[2] * b[2],
		};
	}

	/// <summary>
	/// A ~1000 cd source (strong ceiling fixture) maps to HDR magnitude 1.0. Calibrated
	/// visually against the CCA subway terminal: UE relies on auto-exposure to pull
	/// physically-lit interiors (dozens of overlapping 500-1000 cd lights) down to
	/// comfortable levels, s&amp;box doesn't - mapping generously blows every surface to
	/// white. Hand-placed lights in this project sit at ~0.35-2 HDR magnitude.
	/// </summary>
	const float RefCandela = 1000f;

	/// <summary>
	/// Legacy UNITLESS lights aren't physical: UE4-scale authoring puts a strong lamp
	/// around 1000-5000. Converting them through UE's official unitless-&gt;candela factor
	/// (16/10000) lands at fractions of a candela and everything goes black, so they get
	/// their own perceptual reference instead (calibrated with the same 0.4 factor as
	/// the candela path).
	/// </summary>
	const float RefUnitless = 5000f;

	/// <summary>
	/// s&amp;box lights carry brightness in LightColor's HDR magnitude. Scale the Unreal
	/// chroma by intensity: candela for physically-united point/spot lights, a UE4-scale
	/// heuristic for UNITLESS ones, lux for directional. Raw UE intensities are
	/// unit-dependent - comparing them without units is what made imports blinding.
	/// sqrt compresses the huge dynamic range of authored UE values.
	/// </summary>
	static Color LightColor( ManifestLight l, float lightScale )
	{
		var c = l.Color is { Length: >= 3 } ? l.Color : new float[] { 1, 1, 1 };

		float brightness;
		if ( l.Type == "directional" && l.Intensity is > 0 )
			brightness = Math.Clamp( MathF.Sqrt( l.Intensity.Value / 5f ), 0.5f, 2.5f );   // lux; UE legacy suns sit ~2-15
		else if ( l.Units?.StartsWith( "UNITLESS" ) == true && l.Intensity is > 0 )
			brightness = Math.Clamp( MathF.Sqrt( l.Intensity.Value / RefUnitless ), 0.05f, 2f );
		else if ( l.Candela is > 0 )
			brightness = Math.Clamp( MathF.Sqrt( l.Candela.Value / RefCandela ), 0.05f, 2f );
		else if ( l.Intensity is > 0 )
			brightness = Math.Clamp( MathF.Sqrt( l.Intensity.Value / 8f ), 0.25f, 4f );  // old manifests: unit unknown
		else
			brightness = 1f;

		brightness = Math.Clamp( brightness * lightScale, 0.02f, 4f );

		return new Color( c[0] * brightness, c[1] * brightness, c[2] * brightness, 1f );
	}

	static float Round( float v ) => (float)Math.Round( v, 3 );

	static string Sanitize( string s )
	{
		if ( string.IsNullOrEmpty( s ) )
			return "unnamed_scene";

		var chars = s.ToLowerInvariant().ToCharArray();
		for ( int i = 0; i < chars.Length; i++ )
		{
			var ch = chars[i];
			if ( ch is not ((>= 'a' and <= 'z') or (>= '0' and <= '9') or '_') )
				chars[i] = '_';
		}
		return new string( chars );
	}
}
