using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;

public static class FrenzyWorldSetup
{
    private const string PrefabPath = EditorGlobeSceneAssets.AIFishPrefabPath;
    private const string BirdPrefabPath = EditorGlobeSceneAssets.AIBirdPrefabPath;

    [MenuItem("Tools/Frenzy World/Create AI Bird Prefab")]
    public static void CreateAIBirdPrefab()
    {
        if (!AssetDatabase.IsValidFolder("Assets/Prefabs"))
            AssetDatabase.CreateFolder("Assets", "Prefabs");

        GameObject root = new GameObject("AIBird");
        var sm = root.AddComponent<SphericalMovement>();
        var so = new SerializedObject(sm);
        so.FindProperty("heightOffset").floatValue = 2f;
        so.ApplyModifiedPropertiesWithoutUndo();
        root.AddComponent<Bird>();
        root.AddComponent<AIBird>();

        GameObject visual = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        visual.name = "Visual";
        visual.transform.SetParent(root.transform);
        visual.transform.localPosition = Vector3.zero;
        visual.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
        visual.transform.localScale = Vector3.one;
        Object.DestroyImmediate(visual.GetComponent<Collider>());

        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, BirdPrefabPath);
        Object.DestroyImmediate(root);
        AssetDatabase.Refresh();
        Selection.activeObject = prefab;
        Debug.Log("Created AI Bird prefab at " + BirdPrefabPath);
    }

    [MenuItem("Tools/Frenzy World/Create AI Fish Prefab")]
    public static void CreateAIFishPrefab()
    {
        // Create prefab folder
        if (!AssetDatabase.IsValidFolder("Assets/Prefabs"))
            AssetDatabase.CreateFolder("Assets", "Prefabs");

        GameObject root = new GameObject("AIFish");
        root.AddComponent<SphericalMovement>();
        root.AddComponent<Fish>();
        root.AddComponent<AIFish>();

        GameObject visual = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        visual.name = "Visual";
        visual.transform.SetParent(root.transform);
        visual.transform.localPosition = Vector3.zero;
        visual.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f); // long axis = front/back
        visual.transform.localScale = Vector3.one;
        Object.DestroyImmediate(visual.GetComponent<Collider>()); // No physics collision on fish visual

        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        Object.DestroyImmediate(root);
        AssetDatabase.Refresh();
        Selection.activeObject = prefab;
        Debug.Log("Created AI Fish prefab at " + PrefabPath);
    }

    [MenuItem("Tools/Frenzy World/Setup Player Visual (AngelFish_04)")]
    public static void SetupPlayerVisualAngelFish()
    {
        const string fbxPath = "Assets/Models/AngelFish_04.FBX";
        const string resourcesPath = "Assets/Resources/PlayerVisual.prefab";
        if (AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath) == null)
        {
            Debug.LogWarning("AngelFish_04.FBX not found at " + fbxPath + ". Create Resources/PlayerVisual manually from your FBX.");
            return;
        }
        if (!AssetDatabase.IsValidFolder("Assets/Resources"))
            AssetDatabase.CreateFolder("Assets", "Resources");
        GameObject source = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
        GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(source);
        foreach (var c in instance.GetComponentsInChildren<Collider>(true))
            Object.DestroyImmediate(c);
        if (instance.GetComponent<PlayerVisualSettings>() == null)
            instance.AddComponent<PlayerVisualSettings>();
        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(instance, resourcesPath);
        Object.DestroyImmediate(instance);
        AssetDatabase.Refresh();
        Selection.activeObject = prefab;
        Debug.Log("Player visual prefab created at " + resourcesPath + ". The player will use AngelFish_04 at runtime when this prefab exists in Resources.");
    }

    [MenuItem("Tools/Frenzy World/Apply Stylized Skybox")]
    public static void ApplyStylizedSkybox()
    {
        // From the menu this is an explicit "make the asset match the code" action, so it overwrites.
        Material mat = GetOrCreateSkyboxMaterial(WorldThemes.Authored, overwrite: true);
        if (mat == null) return;

        RenderSettings.skybox = mat;
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        Debug.Log("Stylized cosmic skybox applied. Tweak in Lighting window or Assets/Materials/StylizedSkybox.mat");
    }

    /// <summary>
    /// The saved skybox asset, dressed in <paramref name="theme"/>. The author-time path needs a real
    /// asset rather than the runtime material, because a scene cannot reference one created at runtime.
    /// </summary>
    /// <param name="overwrite">
    /// True to rewrite an existing asset's values. Setup Scene passes false, following the builder's own
    /// rule that values a designer may have tuned are written only when the asset is created - this
    /// material has already drifted from the code once.
    /// </param>
    public static Material GetOrCreateSkyboxMaterial(WorldTheme theme, bool overwrite)
    {
        Shader shader = Shader.Find(GlobeSkybox.ShaderName);
        if (shader == null)
        {
            Debug.LogWarning("Skybox/Stylized Cosmic shader not found. Ensure Assets/Shaders/StylizedSkybox.shader exists.");
            return null;
        }

        const string matPath = "Assets/Materials/StylizedSkybox.mat";
        if (!AssetDatabase.IsValidFolder("Assets/Materials"))
            AssetDatabase.CreateFolder("Assets", "Materials");

        Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
        if (mat == null)
        {
            mat = new Material(shader);
            GlobeSkybox.Configure(mat, theme);
            AssetDatabase.CreateAsset(mat, matPath);
            AssetDatabase.SaveAssets();
            return mat;
        }

        if (overwrite)
        {
            GlobeSkybox.Configure(mat, theme);
            EditorUtility.SetDirty(mat);
            AssetDatabase.SaveAssets();
        }
        return mat;
    }

    [MenuItem("Tools/Frenzy World/Setup AI Fish Tier Config")]
    public static void SetupAIFishTierConfig()
    {
        if (!AssetDatabase.IsValidFolder("Assets/Resources"))
            AssetDatabase.CreateFolder("Assets", "Resources");

        const string configPath = "Assets/Resources/FishTierConfig.asset";
        FishTierConfig config = AssetDatabase.LoadAssetAtPath<FishTierConfig>(configPath);
        if (config == null)
        {
            config = ScriptableObject.CreateInstance<FishTierConfig>();
            AssetDatabase.CreateAsset(config, configPath);
        }

        // Tier entries: tier -> species FBX variants
        string[][] tierFbxNames = new string[][]
        {
            new[] { "GuppyFish_01", "GuppyFish_02", "GuppyFish_03", "GuppyFish_04" },                             // Tier 0
            new[] { "ClownFish_01", "ClownFish_02", "ClownFish_03", "ClownFish_04" },                              // Tier 1
            new[] { "ButterflyFish_01", "ButterflyFish_02", "ButterflyFish_03", "ButterflyFish_04",
                    "ButterFlyFish_05", "ButterFlyFish_06", "ButterFlyFish_07", "ButterFlyFish_08" },              // Tier 2
            new[] { "TangFish_01", "TangFish_02", "TangFish_03", "TangFish_04",
                    "TangFish_06", "TangFish_07", "TangFish_08" },                                                 // Tier 3
            new[] { "Koi_Fish_01", "Koi_Fish_02", "Koi_Fish_03", "Koi_Fish_04" },                                  // Tier 4
            new[] { "ParrotFish_01", "ParrotFish_02", "ParrotFish_03", "ParrotFish_04" },                           // Tier 5
        };

        string[] tierSpecies = { "GuppyFish", "ClownFish", "ButterflyFish", "TangFish", "Koi_Fish", "ParrotFish" };

        config.tierEntries = new FishTierConfig.TierEntry[tierFbxNames.Length];
        for (int tier = 0; tier < tierFbxNames.Length; tier++)
        {
            var entry = new FishTierConfig.TierEntry();
            entry.tier = tier;
            entry.meshScale = 50f;
            entry.visualRotationEuler = Vector3.zero; // FBX fish import nose = +Z, dorsal = +Y

            // Load visual prefabs
            string[] names = tierFbxNames[tier];
            var prefabs = new System.Collections.Generic.List<GameObject>();
            foreach (string name in names)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Resources/AIFishVisuals/{name}.prefab");
                if (prefab != null)
                    prefabs.Add(prefab);
                else
                    Debug.LogWarning($"Visual prefab not found: AIFishVisuals/{name}.prefab — run 'Create AI Fish Visual Prefabs' first.");
            }
            entry.visualPrefabs = prefabs.ToArray();

            // Load animator controller
            string controllerPath = CreateAIFishAnimators.GetControllerPath(tierSpecies[tier]);
            entry.animatorController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(controllerPath);
            if (entry.animatorController == null)
                Debug.LogWarning($"Animator not found: {controllerPath} — run 'Create AI Fish Animator Controllers' first.");

            config.tierEntries[tier] = entry;
        }

        // Boss entries: level -> species
        string[] bossNames = { "ArowanaFish_01", "StingRay_01", "FlowerHorn_Fish_01" };
        string[] bossSpecies = { "ArowanaFish", "StingRay", "FlowerHorn_Fish" };
        // Shown on the level banner ("Level 1: Arowana"), so these are the species as a player would say
        // it - not the prefab name.
        string[] bossDisplayNames = { "Arowana", "Sting Ray", "Flowerhorn" };

        config.bossEntries = new FishTierConfig.BossEntry[3];
        for (int i = 0; i < 3; i++)
        {
            var boss = new FishTierConfig.BossEntry();
            boss.level = i + 1;
            boss.displayName = bossDisplayNames[i];
            boss.meshScale = 50f;
            boss.visualRotationEuler = Vector3.zero; // FBX fish import nose = +Z, dorsal = +Y

            boss.visualPrefab = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Resources/AIFishVisuals/{bossNames[i]}.prefab");
            if (boss.visualPrefab == null)
                Debug.LogWarning($"Boss visual prefab not found: AIFishVisuals/{bossNames[i]}.prefab — run 'Create AI Fish Visual Prefabs' first.");

            string controllerPath = CreateAIFishAnimators.GetControllerPath(bossSpecies[i]);
            boss.animatorController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(controllerPath);
            if (boss.animatorController == null)
                Debug.LogWarning($"Boss animator not found: {controllerPath} — run 'Create AI Fish Animator Controllers' first.");

            config.bossEntries[i] = boss;
        }

        EditorUtility.SetDirty(config);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Selection.activeObject = config;
        Debug.Log("FishTierConfig created/updated at " + configPath + ". Inspect to tune meshScale and rotation per tier.");
    }

    [MenuItem("Tools/Frenzy World/Setup Scene")]
    public static void SetupScene()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (!scene.isLoaded) return;

        // The hierarchy itself is defined once, in GlobeSceneBuilder, and built again by GameManager on
        // every scene load. All this path adds is where the assets come from and saving the result.
        GameManager manager = GlobeSceneBuilder.EnsureGameManager();
        GlobeSceneBuilder.Build(new EditorGlobeSceneAssets(), new GlobeSceneBuilder.Options
        {
            playerVisualRotation = manager.PlayerVisualRotation,
            // The saved scene is dressed in level 1's world. Every other world exists only in play mode,
            // because this path assigns shared material assets it must not tint.
            theme = WorldThemes.Authored,
        });

        EditorSceneManager.MarkSceneDirty(scene);
        Debug.Log("Frenzy World scene setup complete. Create AI Fish prefab first if FishSpawner has no prefab.");
    }
}
