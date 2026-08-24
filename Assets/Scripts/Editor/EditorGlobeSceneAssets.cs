using UnityEditor;
using UnityEngine;

/// <summary>
/// The authoring half of <see cref="IGlobeSceneAssets"/>: prefabs come from the AssetDatabase and are
/// instantiated as prefab links, destruction is immediate, and renderers are pointed at shared material
/// and mesh *assets* - a runtime-created material would be written into the scene file as an unnamed
/// copy and lost track of.
/// </summary>
public class EditorGlobeSceneAssets : IGlobeSceneAssets
{
    public const string AIFishPrefabPath = "Assets/Prefabs/AIFish.prefab";
    public const string AIBirdPrefabPath = "Assets/Prefabs/AIBird.prefab";
    public const string PlayerVisualPrefabPath = "Assets/Resources/PlayerVisual.prefab";
    public const string PlayerAnimatorPath = "Assets/Resources/PlayerFishAnimator.controller";

    private Mesh _globeMesh;

    public GameObject PlayerVisualPrefab => AssetDatabase.LoadAssetAtPath<GameObject>(PlayerVisualPrefabPath);
    public RuntimeAnimatorController PlayerAnimator => AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(PlayerAnimatorPath);
    public GameObject AIFishPrefab => AssetDatabase.LoadAssetAtPath<GameObject>(AIFishPrefabPath);
    public GameObject AIBirdPrefab => AssetDatabase.LoadAssetAtPath<GameObject>(AIBirdPrefabPath);

    public GameObject InstantiateVisual(GameObject prefab) => (GameObject)PrefabUtility.InstantiatePrefab(prefab);

    public void DestroyObject(Object obj)
    {
        if (obj != null)
            Object.DestroyImmediate(obj);
    }

    /// <summary>
    /// Deliberately ignores the world for its main branch. This assigns the *shared* GlobeWater.mat
    /// asset, so tinting it would bake one level's water permanently into a file every other level also
    /// uses. Worlds are a play-mode thing; the saved scene shows the untinted material, which is exactly
    /// world 1's water.
    /// </summary>
    public void ApplyWaterMaterial(Renderer renderer, bool isNew, WorldTheme theme)
    {
        if (renderer == null) return;

        // The AureDevGames water with world space UVs turned off, so it reads the sphere's own UVs.
        Material material = ApplyGlobeOceanWater.GetOrCreateMaterial();
        if (material == null)
        {
            if (!isNew) return; // leave whatever the scene already has rather than flattening it
            Shader lit = Shader.Find(RuntimeGlobeSceneAssets.LitShader);
            if (lit == null) return;
            // This one is ours, created here and embedded in the scene, so it can wear the world.
            material = new Material(lit) { color = theme != null ? theme.fallbackWater : Color.blue };
        }
        renderer.sharedMaterial = material;
    }

    public void ApplyFloorMaterial(Renderer renderer, WorldTheme theme)
    {
        if (renderer == null || theme == null) return;

        Material material = renderer.sharedMaterial;

        // A material saved on disk was assigned on purpose and is shared with anything else using it.
        if (material != null && EditorUtility.IsPersistent(material)) return;

        // Otherwise this is the scene's own embedded material - FrenzyWorld.unity has exactly one and
        // should keep having exactly one. Reuse it: this runs on every build now, not only when the
        // floor is created, so creating a new Material each time would orphan the previous one inside
        // the .unity file and add another on every Setup Scene.
        if (material == null)
        {
            Shader lit = Shader.Find(RuntimeGlobeSceneAssets.LitShader);
            if (lit == null) return;
            material = new Material(lit) { name = "Seafloor" };
            renderer.sharedMaterial = material;
        }

        material.color = theme.seafloor;
        EditorUtility.SetDirty(renderer);
    }

    /// <summary>
    /// Assigns the saved skybox asset rather than a runtime material, which a saved scene could not
    /// reference. Only writes the asset's values when creating it - see GetOrCreateSkyboxMaterial.
    /// </summary>
    public void ApplySkybox(WorldTheme theme)
    {
        if (theme == null) return;

        Material mat = FrenzyWorldSetup.GetOrCreateSkyboxMaterial(theme, overwrite: false);
        if (mat == null) return;

        RenderSettings.skybox = mat;
        RenderSettings.ambientIntensity = theme.ambientIntensity;
        DynamicGI.UpdateEnvironment();
    }

    /// <summary>
    /// The shell is generated, never authored, so unlike the water there is no shared asset to protect -
    /// but the scene stores it as an embedded material, so reuse the one that is already there rather
    /// than orphaning a new one on every Setup Scene.
    /// </summary>
    public void ApplyAtmosphereMaterial(Renderer renderer, WorldTheme theme)
    {
        if (renderer == null || theme == null) return;

        Shader shader = Shader.Find(RuntimeGlobeSceneAssets.AtmosphereShader);
        if (shader == null) return;

        Material material = renderer.sharedMaterial;
        if (material == null || material.shader != shader || EditorUtility.IsPersistent(material))
        {
            material = new Material(shader) { name = "GlobeAtmosphere" };
            renderer.sharedMaterial = material;
        }
        WorldThemes.ApplyToAtmosphere(material, WorldThemes.Authored);
        EditorUtility.SetDirty(renderer);
    }

    public void ApplyGlobeMesh(GameObject target)
    {
        if (target == null) return;
        var filter = target.GetComponent<MeshFilter>();
        if (filter == null) return;
        // Cached: GetOrCreateMesh rebuilds and re-saves the asset, and a build applies it to two spheres.
        _globeMesh ??= ApplyGlobeOceanWater.GetOrCreateMesh();
        if (_globeMesh != null)
            filter.sharedMesh = _globeMesh;
    }
}
