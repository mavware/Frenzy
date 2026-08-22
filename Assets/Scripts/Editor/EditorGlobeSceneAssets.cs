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

    private static readonly Color SeafloorColor = new Color(0.45f, 0.38f, 0.28f);
    private static readonly Color FallbackWaterColor = new Color(0.15f, 0.25f, 0.45f);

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

    public void ApplyWaterMaterial(Renderer renderer, bool isNew)
    {
        if (renderer == null) return;

        // The AureDevGames water with world space UVs turned off, so it reads the sphere's own UVs.
        Material material = ApplyGlobeOceanWater.GetOrCreateMaterial();
        if (material == null)
        {
            if (!isNew) return; // leave whatever the scene already has rather than flattening it
            Shader lit = Shader.Find(RuntimeGlobeSceneAssets.LitShader);
            if (lit == null) return;
            material = new Material(lit) { color = FallbackWaterColor };
        }
        renderer.sharedMaterial = material;
    }

    public void ApplyFloorMaterial(Renderer renderer)
    {
        if (renderer == null) return;
        Shader lit = Shader.Find(RuntimeGlobeSceneAssets.LitShader);
        if (lit == null) return;
        renderer.sharedMaterial = new Material(lit) { color = SeafloorColor };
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
