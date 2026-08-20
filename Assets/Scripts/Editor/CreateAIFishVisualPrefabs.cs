using UnityEngine;
using UnityEditor;

/// <summary>
/// Batch-creates visual prefabs for AI fish from FBX models in Assets/Models/.
/// Each prefab has colliders stripped and an AIFishVisualSettings component for mesh scale/rotation.
/// </summary>
public static class CreateAIFishVisualPrefabs
{
    private const string OutputFolder = "Assets/Resources/AIFishVisuals";

    // All FBX variants used across tiers and bosses.
    private static readonly string[] FbxPaths = new string[]
    {
        // Tier 0: Guppy
        "Assets/Models/GuppyFish_01.FBX",
        "Assets/Models/GuppyFish_02.FBX",
        "Assets/Models/GuppyFish_03.FBX",
        "Assets/Models/GuppyFish_04.FBX",
        // Tier 1: Clown
        "Assets/Models/ClownFish_01.FBX",
        "Assets/Models/ClownFish_02.FBX",
        "Assets/Models/ClownFish_03.FBX",
        "Assets/Models/ClownFish_04.FBX",
        // Tier 2: Butterfly
        "Assets/Models/ButterflyFish_01.FBX",
        "Assets/Models/ButterflyFish_02.FBX",
        "Assets/Models/ButterflyFish_03.FBX",
        "Assets/Models/ButterflyFish_04.FBX",
        "Assets/Models/ButterFlyFish_05.FBX",
        "Assets/Models/ButterFlyFish_06.FBX",
        "Assets/Models/ButterFlyFish_07.FBX",
        "Assets/Models/ButterFlyFish_08.FBX",
        // Tier 3: Tang
        "Assets/Models/TangFish_01.FBX",
        "Assets/Models/TangFish_02.FBX",
        "Assets/Models/TangFish_03.FBX",
        "Assets/Models/TangFish_04.FBX",
        "Assets/Models/TangFish_06.FBX",
        "Assets/Models/TangFish_07.FBX",
        "Assets/Models/TangFish_08.FBX",
        // Tier 4: Koi
        "Assets/Models/Koi_Fish_01.FBX",
        "Assets/Models/Koi_Fish_02.FBX",
        "Assets/Models/Koi_Fish_03.FBX",
        "Assets/Models/Koi_Fish_04.FBX",
        // Tier 5: Parrot
        "Assets/Models/ParrotFish_01.FBX",
        "Assets/Models/ParrotFish_02.FBX",
        "Assets/Models/ParrotFish_03.FBX",
        "Assets/Models/ParrotFish_04.FBX",
        // Boss: Arowana
        "Assets/Models/ArowanaFish_01.FBX",
        // Boss: StingRay
        "Assets/Models/StingRay_01.FBX",
        // Boss: FlowerHorn
        "Assets/Models/FlowerHorn_Fish_01.FBX",
    };

    [MenuItem("Tools/Globe Frenzy/Create AI Fish Visual Prefabs")]
    public static void CreateAllVisualPrefabs()
    {
        if (!AssetDatabase.IsValidFolder("Assets/Resources"))
            AssetDatabase.CreateFolder("Assets", "Resources");
        if (!AssetDatabase.IsValidFolder(OutputFolder))
            AssetDatabase.CreateFolder("Assets/Resources", "AIFishVisuals");

        int created = 0;
        foreach (string fbxPath in FbxPaths)
        {
            if (CreateVisualPrefab(fbxPath))
                created++;
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log($"Created {created} AI fish visual prefabs in {OutputFolder}.");
    }

    private static bool CreateVisualPrefab(string fbxPath)
    {
        GameObject source = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
        if (source == null)
        {
            Debug.LogWarning($"FBX not found at {fbxPath}, skipping.");
            return false;
        }

        string fileName = System.IO.Path.GetFileNameWithoutExtension(fbxPath);
        string prefabPath = $"{OutputFolder}/{fileName}.prefab";

        GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(source);

        // Strip colliders (visual only)
        foreach (var c in instance.GetComponentsInChildren<Collider>(true))
            Object.DestroyImmediate(c);

        // Add settings component
        if (instance.GetComponent<AIFishVisualSettings>() == null)
            instance.AddComponent<AIFishVisualSettings>();

        PrefabUtility.SaveAsPrefabAsset(instance, prefabPath);
        Object.DestroyImmediate(instance);

        return true;
    }
}
