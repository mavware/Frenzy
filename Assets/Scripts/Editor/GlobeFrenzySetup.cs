using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;

public static class GlobeFrenzySetup
{
    private const string PrefabPath = "Assets/Prefabs/AIFish.prefab";
    private const string BirdPrefabPath = "Assets/Prefabs/AIBird.prefab";
    private const string AureWaterMaterialPath = "Assets/AureDevGames/Water Stylized Shader Orto & Perspective Camera/PresetMaterials/M_StylizedOceanWater.mat";

    [MenuItem("Tools/Globe Frenzy/Create AI Bird Prefab")]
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

    [MenuItem("Tools/Globe Frenzy/Create AI Fish Prefab")]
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

    [MenuItem("Tools/Globe Frenzy/Setup Player Visual (AngelFish_04)")]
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

    [MenuItem("Tools/Globe Frenzy/Apply Stylized Skybox")]
    public static void ApplyStylizedSkybox()
    {
        Shader shader = Shader.Find("Skybox/Stylized Cosmic");
        if (shader == null)
        {
            Debug.LogWarning("Skybox/Stylized Cosmic shader not found. Ensure Assets/Shaders/StylizedSkybox.shader exists.");
            return;
        }
        string matPath = "Assets/Materials/StylizedSkybox.mat";
        if (!AssetDatabase.IsValidFolder("Assets/Materials"))
            AssetDatabase.CreateFolder("Assets", "Materials");
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
        if (mat == null)
        {
            mat = new Material(shader);
            mat.SetColor("_TintTop", new Color(0.08f, 0.05f, 0.18f, 1f));
            mat.SetColor("_TintMid", new Color(0.35f, 0.15f, 0.45f, 1f));
            mat.SetColor("_TintHorizon", new Color(0.7f, 0.25f, 0.6f, 1f));
            mat.SetFloat("_StarDensity", 0.5f);
            mat.SetFloat("_StarBrightness", 1.4f);
            mat.SetFloat("_StarSize", 4f);
            mat.SetFloat("_GradientSharpness", 1.5f);
            AssetDatabase.CreateAsset(mat, matPath);
            AssetDatabase.SaveAssets();
        }
        RenderSettings.skybox = mat;
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        Debug.Log("Stylized cosmic skybox applied. Tweak in Lighting window or Assets/Materials/StylizedSkybox.mat");
    }

    [MenuItem("Tools/Globe Frenzy/Setup AI Fish Tier Config")]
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

        config.bossEntries = new FishTierConfig.BossEntry[3];
        for (int i = 0; i < 3; i++)
        {
            var boss = new FishTierConfig.BossEntry();
            boss.level = i + 1;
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

    [MenuItem("Tools/Globe Frenzy/Setup Scene")]
    public static void SetupScene()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (!scene.isLoaded) return;

        // Globe
        GameObject globe = GameObject.Find("Globe");
        if (globe == null)
        {
            globe = new GameObject("Globe");
            globe.AddComponent<GlobeArena>();
            var newArena = globe.GetComponent<GlobeArena>();
            float r = newArena != null ? newArena.Radius : 10f;

            // Ocean floor (sphere just under water surface)
            GameObject floorSphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            floorSphere.name = "OceanFloorVisual";
            floorSphere.transform.SetParent(globe.transform);
            floorSphere.transform.localPosition = Vector3.zero;
            floorSphere.transform.localScale = Vector3.one;
            var floorMat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            floorMat.color = new Color(0.45f, 0.38f, 0.28f);
            floorSphere.GetComponent<Renderer>().sharedMaterial = floorMat;
            Object.DestroyImmediate(floorSphere.GetComponent<Collider>());

            // Water surface (AureDevGames preset if present, else built-in ocean)
            GameObject sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            sphere.name = "GlobeVisual";
            sphere.transform.SetParent(globe.transform);
            sphere.transform.localPosition = Vector3.zero;
            sphere.transform.localScale = Vector3.one * (r * 2f);
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(AureWaterMaterialPath);
            if (mat == null)
            {
                Shader waterShader = Shader.Find("Universal Render Pipeline/Ocean Water");
                mat = waterShader != null ? new Material(waterShader) : new Material(Shader.Find("Universal Render Pipeline/Lit"));
                if (waterShader != null)
                {
                    mat.SetColor("_BaseColor", new Color(0.25f, 0.72f, 0.88f, 0.58f));
                    mat.SetColor("_CausticColor", new Color(1f, 0.2f, 0.55f, 1f));
                    mat.SetFloat("_CausticScale", 1.2f);
                    mat.SetFloat("_CausticSpeed", 0.5f);
                    mat.SetFloat("_CausticStrength", 0.45f);
                    mat.SetFloat("_CausticContrast", 2.2f);
                }
                else
                    mat.color = new Color(0.15f, 0.25f, 0.45f);
            }
            sphere.GetComponent<Renderer>().sharedMaterial = mat;
            if (globe.GetComponent<GlobeLandmarks>() == null)
                globe.AddComponent<GlobeLandmarks>();
        }
        else
        {
            // Ensure existing globe has ocean floor and water material
            if (globe.transform.Find("OceanFloorVisual") == null)
            {
                var arena = globe.GetComponent<GlobeArena>();
                float r = arena != null ? arena.Radius : 10f;
                GameObject floorSphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                floorSphere.name = "OceanFloorVisual";
                floorSphere.transform.SetParent(globe.transform);
                floorSphere.transform.localPosition = Vector3.zero;
                floorSphere.transform.localScale = Vector3.one;
                var floorMat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                floorMat.color = new Color(0.45f, 0.38f, 0.28f);
                floorSphere.GetComponent<Renderer>().sharedMaterial = floorMat;
                Object.DestroyImmediate(floorSphere.GetComponent<Collider>());
            }
            var waterVisual = globe.transform.Find("GlobeVisual");
            if (waterVisual != null)
            {
                var rend = waterVisual.GetComponent<Renderer>();
                if (rend != null)
                {
                    Material aureMat = AssetDatabase.LoadAssetAtPath<Material>(AureWaterMaterialPath);
                    if (aureMat != null)
                        rend.sharedMaterial = aureMat;
                    else if (rend.sharedMaterial == null || rend.sharedMaterial.shader == null || !rend.sharedMaterial.shader.name.Contains("Ocean Water"))
                    {
                        Shader waterShader = Shader.Find("Universal Render Pipeline/Ocean Water");
                        if (waterShader != null)
                        {
                            var mat = new Material(waterShader);
                            mat.SetColor("_BaseColor", new Color(0.25f, 0.72f, 0.88f, 0.58f));
                            mat.SetColor("_CausticColor", new Color(1f, 0.2f, 0.55f, 1f));
                            mat.SetFloat("_CausticScale", 1.2f);
                            mat.SetFloat("_CausticSpeed", 0.5f);
                            mat.SetFloat("_CausticStrength", 0.45f);
                            mat.SetFloat("_CausticContrast", 2.2f);
                            rend.sharedMaterial = mat;
                        }
                    }
                }
            }
        }
        var arenaFinal = globe.GetComponent<GlobeArena>();
        if (arenaFinal != null)
        {
            var so = new SerializedObject(arenaFinal);
            so.FindProperty("radius").floatValue = 10f;
            so.ApplyModifiedPropertiesWithoutUndo();
            arenaFinal.UpdateVisualScale();
        }

        // Player (spawn on equator)
        GameObject player = GameObject.Find("Player");
        if (player == null)
        {
            player = new GameObject("Player");
            float radius = arenaFinal != null ? arenaFinal.Radius : 10f;
            player.transform.position = new Vector3(radius, 0f, 0f);
            player.AddComponent<SphericalMovement>();
            var playerFishComp = player.AddComponent<Fish>();
            playerFishComp.SetSizeTier(1);
            player.AddComponent<PlayerFish>();
            GameObject pVisual;
            GameObject visualPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/PlayerVisual.prefab");
            if (visualPrefab != null)
            {
                pVisual = (GameObject)PrefabUtility.InstantiatePrefab(visualPrefab);
                pVisual.name = "Visual";
                foreach (var c in pVisual.GetComponentsInChildren<Collider>(true))
                    Object.DestroyImmediate(c);
            }
            else
            {
                pVisual = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                pVisual.name = "Visual";
                Object.DestroyImmediate(pVisual.GetComponent<Collider>());
            }
            pVisual.transform.SetParent(player.transform, false);
            pVisual.transform.localPosition = Vector3.zero;
            // Only the capsule fallback needs the -90 pitch: its long axis is +Y, while the fish
            // FBXs already import nose = +Z / dorsal = +Y, matching the fish root's own axes.
            pVisual.transform.localRotation = visualPrefab != null
                ? Quaternion.identity
                : Quaternion.Euler(-90f, 0f, 0f);
            pVisual.transform.localScale = Vector3.one;
        }

        // GameManager
        GameObject gm = GameObject.Find("GameManager");
        if (gm == null)
        {
            gm = new GameObject("GameManager");
            gm.AddComponent<GameManager>();
            gm.AddComponent<GameUI>();
        }

        // FishSpawner
        GameObject spawner = GameObject.Find("FishSpawner");
        if (spawner == null)
        {
            spawner = new GameObject("FishSpawner");
            var fs = spawner.AddComponent<FishSpawner>();
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            if (prefab != null)
            {
                SerializedObject so = new SerializedObject(fs);
                so.FindProperty("aiFishPrefab").objectReferenceValue = prefab;
                so.FindProperty("globe").objectReferenceValue = globe.GetComponent<GlobeArena>();
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        // Camera
        Camera cam = Object.FindFirstObjectByType<Camera>();
        if (cam != null && cam.GetComponent<GlobeCamera>() == null)
        {
            cam.gameObject.AddComponent<GlobeCamera>();
            var gc = cam.GetComponent<GlobeCamera>();
            SerializedObject so = new SerializedObject(gc);
            so.FindProperty("followTarget").objectReferenceValue = player.transform;
            so.FindProperty("globeCenter").objectReferenceValue = globe.transform;
            so.FindProperty("heightAboveGlobe").floatValue = GlobeCamera.HeightForRadius(arenaFinal != null ? arenaFinal.Radius : 10f);
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        EditorSceneManager.MarkSceneDirty(scene);
        Debug.Log("Globe Frenzy scene setup complete. Create AI Fish prefab first if FishSpawner has no prefab.");
    }
}
