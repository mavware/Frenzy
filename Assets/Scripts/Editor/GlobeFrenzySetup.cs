using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;

public static class GlobeFrenzySetup
{
    private const string PrefabPath = "Assets/Prefabs/AIFish.prefab";
    private const string BirdPrefabPath = "Assets/Prefabs/AIBird.prefab";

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

            // Water surface with caustics
            GameObject sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            sphere.name = "GlobeVisual";
            sphere.transform.SetParent(globe.transform);
            sphere.transform.localPosition = Vector3.zero;
            sphere.transform.localScale = Vector3.one * (r * 2f);
            Shader waterShader = Shader.Find("Universal Render Pipeline/Ocean Water");
            Material mat = waterShader != null ? new Material(waterShader) : new Material(Shader.Find("Universal Render Pipeline/Lit"));
            if (waterShader != null)
            {
                mat.SetColor("_BaseColor", new Color(0.25f, 0.72f, 0.88f, 0.92f));
                mat.SetColor("_CausticColor", new Color(1f, 0.2f, 0.55f, 1f));
                mat.SetFloat("_CausticScale", 1.2f);
                mat.SetFloat("_CausticSpeed", 0.5f);
                mat.SetFloat("_CausticStrength", 0.45f);
                mat.SetFloat("_CausticContrast", 2.2f);
            }
            else
                mat.color = new Color(0.15f, 0.25f, 0.45f);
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
                if (rend != null && rend.sharedMaterial != null && rend.sharedMaterial.shader != null
                    && !rend.sharedMaterial.shader.name.Contains("Ocean Water"))
                {
                    Shader waterShader = Shader.Find("Universal Render Pipeline/Ocean Water");
                    if (waterShader != null)
                    {
                        var mat = new Material(waterShader);
                        mat.SetColor("_BaseColor", new Color(0.25f, 0.72f, 0.88f, 0.92f));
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
            GameObject pVisual = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            pVisual.name = "Visual";
            pVisual.transform.SetParent(player.transform);
            pVisual.transform.localPosition = Vector3.zero;
            pVisual.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f); // long axis = front/back
            pVisual.transform.localScale = Vector3.one;
            Object.DestroyImmediate(pVisual.GetComponent<Collider>());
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
