using UnityEngine;

/// <summary>
/// The play-mode half of <see cref="IGlobeSceneAssets"/>: prefabs come from <c>Resources</c>, objects are
/// created and destroyed through the normal runtime calls, and renderers get per-instance materials.
/// </summary>
public class RuntimeGlobeSceneAssets : IGlobeSceneAssets
{
    public const string OceanWaterShader = "Universal Render Pipeline/Ocean Water";
    public const string LitShader = "Universal Render Pipeline/Lit";
    public const string AtmosphereShader = "Universal Render Pipeline/Globe Atmosphere";
    public const string PlayerVisualResource = "PlayerVisual";
    public const string PlayerAnimatorResource = "PlayerFishAnimator";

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

    public void ApplyWaterMaterial(Renderer renderer, bool isNew, WorldTheme theme)
    {
        if (renderer == null) return;

        if (_waterMaterial != null)
        {
            // A per-instance copy, so dressing it in this level's world can never write through to the
            // shared GlobeWater.mat asset.
            Material instance = Object.Instantiate(_waterMaterial);
            WorldThemes.ApplyToStylizedWater(instance, theme);
            renderer.material = instance;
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
                    renderer.material = new Material(lit) { color = theme != null ? theme.fallbackWater : Color.blue };
            }
            return;
        }

        // Already ocean water: re-dress the material we have rather than building another. Returning
        // here instead - as this used to - would leave the previous level's world on the globe.
        Shader current = renderer.sharedMaterial != null ? renderer.sharedMaterial.shader : null;
        if (!isNew && current != null && current.name.Contains("Ocean Water"))
        {
            WorldThemes.ApplyToProceduralWater(renderer.material, theme);
            return;
        }

        var material = new Material(waterShader);
        WorldThemes.ApplyToProceduralWater(material, theme);
        renderer.material = material;
    }

    public void ApplyFloorMaterial(Renderer renderer, WorldTheme theme)
    {
        if (renderer == null || theme == null) return;

        // Recolour the instance the renderer already owns. This now runs on every build rather than only
        // when the floor is created, so a fresh Material per call would make one per level load.
        Material material = renderer.sharedMaterial != null ? renderer.material : null;
        if (material == null)
        {
            Shader lit = Shader.Find(LitShader);
            if (lit == null) return;
            material = new Material(lit);
            renderer.material = material;
        }
        material.color = theme.seafloor;
    }

    /// <summary>
    /// One material for the whole session, re-dressed per level.
    ///
    /// RenderSettings is per-scene, so every load reverts the skybox to the scene's own
    /// StylizedSkybox.mat - writing to that asset in play mode would dirty it permanently, so we always
    /// assign ours instead. DontUnloadUnusedAsset because during a load it is briefly unreferenced,
    /// which is exactly when LoadScene's implicit UnloadUnusedAssets would collect it out from under
    /// this static.
    /// </summary>
    private static Material _skybox;

    public void ApplySkybox(WorldTheme theme)
    {
        if (theme == null) return;

        if (_skybox == null)
        {
            Shader shader = Shader.Find(GlobeSkybox.ShaderName);
            if (shader == null) return;
            _skybox = new Material(shader)
            {
                name = "GlobeSkybox (runtime)",
                hideFlags = HideFlags.DontUnloadUnusedAsset,
            };
        }

        GlobeSkybox.Configure(_skybox, theme);
        RenderSettings.skybox = _skybox;
        RenderSettings.ambientIntensity = theme.ambientIntensity;
        // Ambient mode is Skybox, and re-tinting an already-assigned material does not re-project the
        // ambient probe on its own.
        DynamicGI.UpdateEnvironment();
    }

    public void ApplyAtmosphereMaterial(Renderer renderer, WorldTheme theme)
    {
        if (renderer == null || theme == null) return;

        Shader shader = Shader.Find(AtmosphereShader);
        if (shader == null) return;   // no glow rather than a magenta shell

        // Per-instance, so re-dressing it each level cannot write through to anything shared.
        Material material = renderer.sharedMaterial != null && renderer.sharedMaterial.shader == shader
            ? renderer.material
            : new Material(shader);
        WorldThemes.ApplyToAtmosphere(material, theme);
        renderer.material = material;
    }

    public void ApplyGlobeMesh(GameObject target) => GlobeSphereMesh.Apply(target);
}
