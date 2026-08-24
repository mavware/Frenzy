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
        // Tier 0: Guppy, cardinal, blenny, bass fry - the fish you start out able to eat
        "Assets/Models/GuppyFish_01.FBX",
        "Assets/Models/GuppyFish_02.FBX",
        "Assets/Models/GuppyFish_03.FBX",
        "Assets/Models/GuppyFish_04.FBX",
        "Assets/Models/CardinalFish_01.FBX",
        "Assets/Models/CardinalFish_02.FBX",
        "Assets/Models/Exallias_Brevis_01.FBX",
        "Assets/Models/Exallias_Brevis_02.FBX",
        "Assets/Models/CandyBassle_01.FBX",
        "Assets/Models/CandyBassle_02.FBX",
        // Tier 1: Clown, betta, mandarin, pinecone
        "Assets/Models/ClownFish_01.FBX",
        "Assets/Models/ClownFish_02.FBX",
        "Assets/Models/ClownFish_03.FBX",
        "Assets/Models/ClownFish_04.FBX",
        "Assets/Models/BettaFish_01.FBX",
        "Assets/Models/BettaFish_02.FBX",
        "Assets/Models/BettaFish_03.FBX",
        "Assets/Models/BettaFish_04.FBX",
        "Assets/Models/MandarinFish_01.FBX",
        "Assets/Models/MandarinFish_02.FBX",
        "Assets/Models/MandarinFish_03.FBX",
        "Assets/Models/MandarinFish_04.FBX",
        "Assets/Models/PineCone_Fish_01.FBX",
        "Assets/Models/PineCone_Fish_02.FBX",
        // Tier 2: Butterfly, moorish idol, filefish, and the first of the angels
        "Assets/Models/ButterflyFish_01.FBX",
        "Assets/Models/ButterflyFish_02.FBX",
        "Assets/Models/ButterflyFish_03.FBX",
        "Assets/Models/ButterflyFish_04.FBX",
        "Assets/Models/ButterFlyFish_05.FBX",
        "Assets/Models/ButterFlyFish_06.FBX",
        "Assets/Models/ButterFlyFish_07.FBX",
        "Assets/Models/ButterFlyFish_08.FBX",
        "Assets/Models/Moor_Fish_01.FBX",
        "Assets/Models/Moor_Fish_02.FBX",
        "Assets/Models/FileFish_01.FBX",
        "Assets/Models/AngelFish_01.FBX",
        "Assets/Models/AngelFish_02.FBX",
        "Assets/Models/AngelFish_03.FBX",
        "Assets/Models/AngelFish_04.FBX",
        "Assets/Models/AngelFish_05.FBX",
        "Assets/Models/AngelFish_06.FBX",
        "Assets/Models/AngelFish_07.FBX",
        // Tier 3: Tangs, surgeon, wrasse, more angels
        "Assets/Models/TangFish_01.FBX",
        "Assets/Models/TangFish_02.FBX",
        "Assets/Models/TangFish_03.FBX",
        "Assets/Models/TangFish_04.FBX",
        "Assets/Models/TangFish_06.FBX",
        "Assets/Models/TangFish_07.FBX",
        "Assets/Models/TangFish_08.FBX",
        "Assets/Models/GemTang_Fish_01.FBX",
        "Assets/Models/GemTang_Fish_02.FBX",
        "Assets/Models/GemTang_Fish_03.FBX",
        "Assets/Models/GemTang_Fish_04.FBX",
        "Assets/Models/SurgeonFish_01.FBX",
        "Assets/Models/SurgeonFish_02.FBX",
        "Assets/Models/WrasseFish_01.FBX",
        "Assets/Models/WrasseFish_02.FBX",
        "Assets/Models/WrasseFish_03.FBX",
        "Assets/Models/WrasseFish_04.FBX",
        "Assets/Models/AngelFish_08.FBX",
        "Assets/Models/AngelFish_09.FBX",
        "Assets/Models/AngelFish_10.FBX",
        "Assets/Models/AngelFish_11.FBX",
        "Assets/Models/AngelFish_12.FBX",
        "Assets/Models/AngelFish_13.FBX",
        "Assets/Models/AngelFish_14.FBX",
        // Tier 4: Koi, discus, clown trigger, the largest angels
        "Assets/Models/Koi_Fish_01.FBX",
        "Assets/Models/Koi_Fish_02.FBX",
        "Assets/Models/Koi_Fish_03.FBX",
        "Assets/Models/Koi_Fish_04.FBX",
        "Assets/Models/Symphysodem_01.FBX",
        "Assets/Models/Symphysodem_02.FBX",
        "Assets/Models/Symphysodem_03.FBX",
        "Assets/Models/Symphysodem_04.FBX",
        "Assets/Models/ClownTrigger_01.FBX",
        "Assets/Models/ClownTrigger_02.FBX",
        "Assets/Models/AngelFish_15.FBX",
        "Assets/Models/AngelFish_16.FBX",
        "Assets/Models/AngelFish_17.FBX",
        "Assets/Models/AngelFish_18.FBX",
        "Assets/Models/AngelFish_19.FBX",
        "Assets/Models/AngelFish_20.FBX",
        // Tier 5: Parrotfish, plus the spare boss-species variants. Tier 5 only spawns as a fallback boss
            // (see below), so this doubles as the pool for levels past the last authored boss.
        "Assets/Models/ParrotFish_01.FBX",
        "Assets/Models/ParrotFish_02.FBX",
        "Assets/Models/ParrotFish_03.FBX",
        "Assets/Models/ParrotFish_04.FBX",
        "Assets/Models/ArowanaFish_02.FBX",
        "Assets/Models/ArowanaFish_03.FBX",
        "Assets/Models/ArowanaFish_04.FBX",
        "Assets/Models/StingRay_02.FBX",
        "Assets/Models/FlowerHorn_Fish_02.FBX",
        "Assets/Models/Lion_Fish_02.FBX",
        "Assets/Models/PufferFish_02.FBX",
        "Assets/Models/QueenTrigger_02.FBX",
        // Bosses, one per level
        "Assets/Models/ArowanaFish_01.FBX",
        "Assets/Models/StingRay_01.FBX",
        "Assets/Models/FlowerHorn_Fish_01.FBX",
        "Assets/Models/Lion_Fish_01.FBX",
        "Assets/Models/PufferFish_01.FBX",
        "Assets/Models/QueenTrigger_01.FBX",
    };

    [MenuItem("Tools/Frenzy World/Create AI Fish Visual Prefabs")]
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

        // Carry over anything already tuned on an existing prefab. Regenerating is a routine step, and
        // meshScale in particular is *derived* - Normalize Fish Mesh Scale sets it per species so world
        // size follows Fish.sizeTier alone. Rebuilding used to reset every prefab to the default 50,
        // which silently made the long models enormous again (the level-1 boss came out 51 units long on
        // a globe 377 around).
        bool hasPrevious = false;
        float previousScale = 0f;
        Vector3 previousRotation = Vector3.zero;
        GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
        if (existing != null)
        {
            var previous = existing.GetComponent<AIFishVisualSettings>();
            if (previous != null)
            {
                hasPrevious = true;
                previousScale = previous.MeshScale;
                previousRotation = previous.VisualRotationEuler;
            }
        }

        GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(source);

        // Strip colliders (visual only)
        foreach (var c in instance.GetComponentsInChildren<Collider>(true))
            Object.DestroyImmediate(c);

        // Add settings component
        var settings = instance.GetComponent<AIFishVisualSettings>();
        if (settings == null)
            settings = instance.AddComponent<AIFishVisualSettings>();

        if (hasPrevious)
        {
            // Fields are private with read-only accessors, so go through SerializedObject - the same way
            // NormalizeFishMeshScale writes them.
            var so = new SerializedObject(settings);
            so.FindProperty("meshScale").floatValue = previousScale;
            so.FindProperty("visualRotationEuler").vector3Value = previousRotation;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        PrefabUtility.SaveAsPrefabAsset(instance, prefabPath);
        Object.DestroyImmediate(instance);

        return true;
    }
}
