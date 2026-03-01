using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;

public static class GlobeFrenzySetup
{
    private const string PrefabPath = "Assets/Prefabs/AIFish.prefab";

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
            GameObject sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            sphere.name = "GlobeVisual";
            sphere.transform.SetParent(globe.transform);
            sphere.transform.localPosition = Vector3.zero;
            var newArena = globe.GetComponent<GlobeArena>();
            sphere.transform.localScale = Vector3.one * (newArena != null ? newArena.Radius * 2f : 20f);
            var mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            mat.color = new Color(0.15f, 0.25f, 0.45f);
            sphere.GetComponent<Renderer>().sharedMaterial = mat;
            if (globe.GetComponent<GlobeLandmarks>() == null)
                globe.AddComponent<GlobeLandmarks>();
        }
        var arena = globe.GetComponent<GlobeArena>();
        if (arena != null)
        {
            var so = new SerializedObject(arena);
            so.FindProperty("radius").floatValue = 10f;
            so.ApplyModifiedPropertiesWithoutUndo();
            arena.UpdateVisualScale();
        }

        // Player (spawn on equator)
        GameObject player = GameObject.Find("Player");
        if (player == null)
        {
            player = new GameObject("Player");
            float radius = arena != null ? arena.Radius : 10f;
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
            so.FindProperty("heightAboveGlobe").floatValue = 25f;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        EditorSceneManager.MarkSceneDirty(scene);
        Debug.Log("Globe Frenzy scene setup complete. Create AI Fish prefab first if FishSpawner has no prefab.");
    }
}
