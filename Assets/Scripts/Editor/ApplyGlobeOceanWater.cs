using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Makes the AureDevGames stylized water read evenly over the globe.
///
/// That shader is written for a flat ocean plane. Its CalculateUVs subgraph has a "World Space UV"
/// keyword: on, every UV - foam, normals, ripples - comes from world XZ, which is a planar projection.
/// Wrapped onto a sphere that means the pattern is correct near the poles, smears into vertical streaks
/// around the y=0 belt, and mirrors between hemispheres. The keyword's other branch reads mesh UVs
/// instead, which is what a sphere wants.
///
/// So this does two things: it turns that keyword off on a project-owned copy of the material, and it
/// gives the globe a mesh whose UVs are actually even (see GlobeSphereMesh - Unity's primitive Sphere
/// pinches its UVs to a point at each pole, which would just trade one artifact for another).
///
/// The vendored preset is copied rather than edited: it belongs to the package and is also used by
/// SeaEnvironmentStylized.prefab.
/// </summary>
public static class ApplyGlobeOceanWater
{
    private const string AurePresetPath = "Assets/AureDevGames/Water Stylized Shader Orto & Perspective Camera/PresetMaterials/M_StylizedOceanWater.mat";
    private const string MaterialPath = "Assets/Materials/GlobeWater.mat";
    private const string MeshPath = "Assets/Meshes/GlobeSphere.asset";
    private const string WorldSpaceUvKeyword = "_WORLD_SPACE_UV";

    /// <summary>
    /// How many times the water pattern repeats across the globe, as a multiplier on the AureDevGames
    /// preset's own tiling values (so the balance between foam and normals is kept - only the overall
    /// size changes). Mesh UVs run 0-1 across a whole cube face, roughly a quarter of the way round the
    /// globe, so this is the number of repeats over that span. Bigger = smaller tiles.
    /// </summary>
    private const float TilingScale = 5f;

    /// <summary>The properties that scale with UV size. Values are read from the untouched Aure preset.</summary>
    private static readonly string[] TilingProperties =
        { "_SurfaceFoamTiling", "_IntersectionFoamTiling", "_NormalScale" };

    [MenuItem("Tools/Frenzy World/Apply Globe Ocean Water")]
    public static void Apply()
    {
        var arena = Object.FindFirstObjectByType<GlobeArena>();

        Material mat = GetOrCreateMaterial();
        Mesh mesh = GetOrCreateMesh();
        if (mat == null) return;

        int changes = 0;

        // GameManager copies waterMaterial onto the globe at runtime, so it has to point at the fixed
        // material too or the authored swap is undone the moment you press play.
        var gm = Object.FindFirstObjectByType<GameManager>();
        if (gm != null)
        {
            var so = new SerializedObject(gm);
            var prop = so.FindProperty("waterMaterial");
            if (prop == null)
                Debug.LogWarning("GameManager has no 'waterMaterial' field -- was it renamed?");
            else if (prop.objectReferenceValue != mat)
            {
                prop.objectReferenceValue = mat;
                so.ApplyModifiedProperties();
                changes++;
            }
        }
        else
        {
            Debug.LogWarning("No GameManager in the open scene -- skipped repointing waterMaterial.");
        }

        if (arena == null)
        {
            Debug.LogWarning("No GlobeArena in the open scene -- skipped the globe visuals.");
        }
        else
        {
            changes += ApplyToChild(arena.transform, "GlobeVisual", mat, mesh);
            changes += ApplyToChild(arena.transform, "OceanFloorVisual", null, mesh);
            arena.UpdateVisualScale();
        }

        if (changes > 0)
        {
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            Debug.Log($"Globe ocean water applied ({changes} change(s)). Save the scene to keep it.");
        }
        else
        {
            Debug.Log("Globe ocean water already applied -- nothing to change.");
        }
    }

    private static int ApplyToChild(Transform globe, string childName, Material mat, Mesh mesh)
    {
        Transform child = globe.Find(childName);
        if (child == null)
        {
            Debug.LogWarning($"No {childName} under the Globe -- skipped.");
            return 0;
        }

        int changes = 0;

        if (mat != null)
        {
            var rend = child.GetComponent<Renderer>();
            if (rend != null && rend.sharedMaterial != mat)
            {
                Undo.RecordObject(rend, "Apply Globe Ocean Water");
                rend.sharedMaterial = mat;
                EditorUtility.SetDirty(rend);
                changes++;
            }
        }

        if (mesh != null)
        {
            var filter = child.GetComponent<MeshFilter>();
            if (filter != null && filter.sharedMesh != mesh)
            {
                Undo.RecordObject(filter, "Apply Globe Ocean Water");
                filter.sharedMesh = mesh;
                EditorUtility.SetDirty(filter);
                changes++;
            }
        }

        return changes;
    }

    /// <summary>
    /// The single water material every setup path shares. A copy of the AureDevGames preset with world
    /// space UVs turned off, so it samples the sphere's own UVs.
    /// </summary>
    public static Material GetOrCreateMaterial()
    {
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
        if (mat != null)
        {
            DisableWorldSpaceUv(mat);
            return mat;
        }

        Material preset = AssetDatabase.LoadAssetAtPath<Material>(AurePresetPath);
        if (preset == null)
        {
            Debug.LogWarning($"AureDevGames water preset not found at {AurePresetPath}.");
            return null;
        }

        if (!AssetDatabase.IsValidFolder("Assets/Materials"))
            AssetDatabase.CreateFolder("Assets", "Materials");

        mat = new Material(preset) { name = "GlobeWater" };
        DisableWorldSpaceUv(mat);
        ApplyTiling(mat, preset);
        AssetDatabase.CreateAsset(mat, MaterialPath);
        AssetDatabase.SaveAssets();
        Debug.Log($"Created {MaterialPath} from the AureDevGames preset, with world space UVs off.");
        return mat;
    }

    private static void DisableWorldSpaceUv(Material mat)
    {
        // A ShaderGraph boolean keyword is driven by both a float property and the keyword itself; setting
        // only one leaves the material and the compiled variant disagreeing.
        if (mat.IsKeywordEnabled(WorldSpaceUvKeyword) || mat.GetFloat(WorldSpaceUvKeyword) != 0f)
        {
            mat.DisableKeyword(WorldSpaceUvKeyword);
            mat.SetFloat(WorldSpaceUvKeyword, 0f);
            EditorUtility.SetDirty(mat);
        }
    }

    /// <summary>
    /// Re-derives the tiling from the untouched Aure preset every time, rather than scaling whatever is
    /// currently on the material. That keeps this idempotent - running it twice gives the same answer
    /// instead of compounding, which is what made the first pass end up at 193 repeats per face.
    /// </summary>
    [MenuItem("Tools/Frenzy World/Set Water Tiling")]
    public static void SetWaterTiling()
    {
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
        Material preset = AssetDatabase.LoadAssetAtPath<Material>(AurePresetPath);
        if (mat == null || preset == null)
        {
            Debug.LogWarning("Run 'Apply Globe Ocean Water' first -- no water material to retile.");
            return;
        }

        ApplyTiling(mat, preset);
        AssetDatabase.SaveAssets();
    }

    private static void ApplyTiling(Material mat, Material preset)
    {
        var report = new System.Text.StringBuilder();
        foreach (string prop in TilingProperties)
        {
            if (!mat.HasProperty(prop) || !preset.HasProperty(prop)) continue;
            float value = preset.GetFloat(prop) * TilingScale;
            mat.SetFloat(prop, value);
            report.Append($" {prop}={value:0.##}");
        }

        EditorUtility.SetDirty(mat);
        Debug.Log($"Water tiling set to {TilingScale:0.##}x the preset:{report}. "
            + "Larger tiles = lower numbers; tune these three on " + MaterialPath + " and they will stick "
            + "(Apply Globe Ocean Water never overwrites an existing material's tiling).");
    }

    /// <summary>The even-UV globe mesh, saved as an asset so the authored scene can reference it.</summary>
    public static Mesh GetOrCreateMesh()
    {
        if (!AssetDatabase.IsValidFolder("Assets/Meshes"))
            AssetDatabase.CreateFolder("Assets", "Meshes");

        Mesh built = GlobeSphereMesh.Build(GlobeSphereMesh.DefaultSubdivisions);
        Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(MeshPath);
        if (existing != null)
        {
            // Overwrite in place so anything already pointing at this asset keeps working.
            EditorUtility.CopySerialized(built, existing);
            EditorUtility.SetDirty(existing);
            AssetDatabase.SaveAssets();
            return existing;
        }

        AssetDatabase.CreateAsset(built, MeshPath);
        AssetDatabase.SaveAssets();
        Debug.Log($"Created {MeshPath} ({built.vertexCount} verts).");
        return built;
    }
}
