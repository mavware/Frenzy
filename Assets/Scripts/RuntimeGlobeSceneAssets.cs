using UnityEngine;

/// <summary>
/// The play-mode half of <see cref="IGlobeSceneAssets"/>: prefabs come from <c>Resources</c>, objects are
/// created and destroyed through the normal runtime calls, and renderers get per-instance materials.
/// </summary>
public class RuntimeGlobeSceneAssets : IGlobeSceneAssets
{
    public const string OceanWaterShader = "Universal Render Pipeline/Ocean Water";
    public const string LitShader = "Universal Render Pipeline/Lit";
    public const string PlayerVisualResource = "PlayerVisual";
    public const string PlayerAnimatorResource = "PlayerFishAnimator";

    private static readonly Color SeafloorColor = new Color(0.45f, 0.38f, 0.28f);
    private static readonly Color FallbackWaterColor = new Color(0.15f, 0.25f, 0.45f);

    private readonly Material _waterMaterial;
    private readonly GameObject _aiFishPrefab;
    private readonly GameObject _aiBirdPrefab;

    /// <param name="waterMaterial">Optional authored water material. When null the built-in ocean shader is used.</param>
    public RuntimeGlobeSceneAssets(Material waterMaterial, GameObject aiFishPrefab, GameObject aiBirdPrefab)
    {
        _waterMaterial = waterMaterial;
        _aiFishPrefab = aiFishPrefab;
        _aiBirdPrefab = aiBirdPrefab;
    }

    public GameObject PlayerVisualPrefab => Resources.Load<GameObject>(PlayerVisualResource);
    public RuntimeAnimatorController PlayerAnimator => Resources.Load<RuntimeAnimatorController>(PlayerAnimatorResource);
    public GameObject AIFishPrefab => _aiFishPrefab;
    public GameObject AIBirdPrefab => _aiBirdPrefab;

    public GameObject InstantiateVisual(GameObject prefab) => Object.Instantiate(prefab);

    public void DestroyObject(Object obj)
    {
        if (obj != null)
            Object.Destroy(obj);
    }

    public void ApplyWaterMaterial(Renderer renderer, bool isNew)
    {
        if (renderer == null) return;

        if (_waterMaterial != null)
        {
            renderer.material = Object.Instantiate(_waterMaterial);
            return;
        }

        Shader waterShader = Shader.Find(OceanWaterShader);
        if (waterShader == null)
        {
            Debug.LogWarning("Ocean Water shader not found. Assign a water material (e.g. AureDevGames) on "
                + "GameManager or add OceanWater.shader.");
            if (isNew)
            {
                // A sphere this build just created still has the primitive's default material, so give it
                // something ocean-coloured rather than leaving it grey. An authored one is left alone.
                Shader lit = Shader.Find(LitShader);
                if (lit != null)
                    renderer.material = new Material(lit) { color = FallbackWaterColor };
            }
            return;
        }

        Shader current = renderer.sharedMaterial != null ? renderer.sharedMaterial.shader : null;
        if (!isNew && current != null && current.name.Contains("Ocean Water"))
            return;

        var material = new Material(waterShader);
        material.SetColor("_BaseColor", new Color(0.25f, 0.72f, 0.88f, 0.58f));
        material.SetColor("_CausticColor", new Color(1f, 0.2f, 0.55f, 1f));
        material.SetFloat("_CausticScale", 1.2f);
        material.SetFloat("_CausticSpeed", 0.5f);
        material.SetFloat("_CausticStrength", 0.45f);
        material.SetFloat("_CausticContrast", 2.2f);
        renderer.material = material;
    }

    public void ApplyFloorMaterial(Renderer renderer)
    {
        if (renderer == null) return;
        Shader lit = Shader.Find(LitShader);
        if (lit == null) return;
        renderer.material = new Material(lit) { color = SeafloorColor };
    }

    public void ApplyGlobeMesh(GameObject target) => GlobeSphereMesh.Apply(target);
}
