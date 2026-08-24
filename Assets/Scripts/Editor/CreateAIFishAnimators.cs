using UnityEngine;
using UnityEditor;
using UnityEditor.Animations;

/// <summary>
/// Batch-creates Animator Controllers for AI fish species. Each controller has Idle/Swim states
/// driven by a "Speed" float parameter, matching the player fish animator pattern.
/// </summary>
public static class CreateAIFishAnimators
{
    private const string SpeedParam = "Speed";
    private const string OutputFolder = "Assets/Resources/FishAnimators";
    private const string VisualPrefabFolder = "Assets/Resources/AIFishVisuals";
    /// <summary>Playback rate for the Idle state. Every fish FBX ships exactly one clip (a 1s swim cycle),
    /// so "idle" is that same cycle played lazily rather than a separate animation.</summary>
    private const float IdleAnimationSpeed = 0.35f;

    // One representative FBX per species (all variants share the same skeleton).
    private static readonly string[] SpeciesFbxPaths = new string[]
    {
        "Assets/Models/GuppyFish_01.FBX",
        "Assets/Models/CardinalFish_01.FBX",
        "Assets/Models/Exallias_Brevis_01.FBX",
        "Assets/Models/CandyBassle_01.FBX",
        "Assets/Models/ClownFish_01.FBX",
        "Assets/Models/BettaFish_01.FBX",
        "Assets/Models/MandarinFish_01.FBX",
        "Assets/Models/PineCone_Fish_01.FBX",
        "Assets/Models/ButterflyFish_01.FBX",
        "Assets/Models/ButterFlyFish_05.FBX",
        "Assets/Models/Moor_Fish_01.FBX",
        "Assets/Models/FileFish_01.FBX",
        "Assets/Models/AngelFish_01.FBX",
        "Assets/Models/TangFish_01.FBX",
        "Assets/Models/GemTang_Fish_01.FBX",
        "Assets/Models/SurgeonFish_01.FBX",
        "Assets/Models/WrasseFish_01.FBX",
        "Assets/Models/Koi_Fish_01.FBX",
        "Assets/Models/Symphysodem_01.FBX",
        "Assets/Models/ClownTrigger_01.FBX",
        "Assets/Models/ParrotFish_01.FBX",
        "Assets/Models/ArowanaFish_02.FBX",
        "Assets/Models/StingRay_02.FBX",
        "Assets/Models/FlowerHorn_Fish_02.FBX",
        "Assets/Models/Lion_Fish_02.FBX",
        "Assets/Models/PufferFish_02.FBX",
        "Assets/Models/QueenTrigger_02.FBX",
    };

    [MenuItem("Tools/Frenzy World/Create AI Fish Animator Controllers")]
    public static void CreateAllControllers()
    {
        if (!AssetDatabase.IsValidFolder("Assets/Resources"))
            AssetDatabase.CreateFolder("Assets", "Resources");
        if (!AssetDatabase.IsValidFolder(OutputFolder))
            AssetDatabase.CreateFolder("Assets/Resources", "FishAnimators");

        int created = 0;
        foreach (string fbxPath in SpeciesFbxPaths)
        {
            if (CreateControllerForFbx(fbxPath))
                created++;
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log($"Created {created} AI fish animator controllers in {OutputFolder}.");
    }

    /// <summary>Extract species name from FBX path (e.g. "Assets/Models/GuppyFish_01.FBX" -> "GuppyFish").</summary>
    public static string GetSpeciesName(string fbxPath)
    {
        string filename = System.IO.Path.GetFileNameWithoutExtension(fbxPath);
        // Strip trailing _## variant number
        int lastUnderscore = filename.LastIndexOf('_');
        if (lastUnderscore > 0)
        {
            string suffix = filename.Substring(lastUnderscore + 1);
            if (int.TryParse(suffix, out _))
                return filename.Substring(0, lastUnderscore);
        }
        return filename;
    }

    public static string GetControllerPath(string speciesName)
    {
        return $"{OutputFolder}/{speciesName}Animator.controller";
    }

    /// <summary>
    /// Turn on loopTime for a model's clips. This is the importer setting that actually persists -
    /// AnimationClip.wrapMode is only a runtime hint and is discarded on reimport, which left most of
    /// the fish clips playing once and freezing.
    /// </summary>
    public static bool EnsureClipsLoop(string fbxPath)
    {
        var importer = AssetImporter.GetAtPath(fbxPath) as ModelImporter;
        if (importer == null) return false;

        ModelImporterClipAnimation[] clips = importer.clipAnimations;
        if (clips == null || clips.Length == 0)
            clips = importer.defaultClipAnimations;
        if (clips == null || clips.Length == 0) return false;

        bool changed = false;
        for (int i = 0; i < clips.Length; i++)
        {
            if (clips[i].loopTime) continue;
            clips[i].loopTime = true;
            changed = true;
        }
        if (!changed) return false;

        importer.clipAnimations = clips;
        importer.SaveAndReimport();
        return true;
    }

    /// <summary>
    /// Repair looping on every fish model, not just the nine the controllers reference. Cheap insurance
    /// if a controller is ever re-pointed at a different variant.
    /// </summary>
    [MenuItem("Tools/Frenzy World/Fix Fish Animation Looping")]
    public static void FixAllFishClipLooping()
    {
        string[] guids = AssetDatabase.FindAssets("t:Model", new[] { "Assets/Models" });
        int fixedCount = 0;
        try
        {
            AssetDatabase.StartAssetEditing();
            for (int i = 0; i < guids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                if (path.Contains("/Birds/")) continue;   // birds are handled by CreateBirdVisuals
                EditorUtility.DisplayProgressBar("Fix Fish Animation Looping", path, (float)i / guids.Length);
                if (EnsureClipsLoop(path)) fixedCount++;
            }
        }
        finally
        {
            EditorUtility.ClearProgressBar();
            AssetDatabase.StopAssetEditing();
            AssetDatabase.Refresh();
        }
        Debug.Log($"[CreateAIFishAnimators] Enabled looping on {fixedCount} fish model(s).");
    }

    /// <summary>
    /// Give every spawned fish variant an animator built from its own rig.
    ///
    /// Clips bind to bones by transform path, and the pack's variants do not share skeletons - the tier-2
    /// "ButterflyFish" entries are really TearDrop, Copperband, BigLongNose and Goldring, each with its own
    /// bone names. A single per-species controller therefore only drives the one variant it was built from
    /// and leaves the rest frozen. This builds one controller per visual prefab and attaches it there, so
    /// the spawner does not have to guess which controller fits the model it picked.
    /// </summary>
    [MenuItem("Tools/Frenzy World/Create Per-Variant Fish Animators")]
    public static void CreatePerVariantControllers()
    {
        if (!AssetDatabase.IsValidFolder(OutputFolder))
        {
            Debug.LogWarning($"[CreateAIFishAnimators] {OutputFolder} missing - run 'Create AI Fish Animator Controllers' first.");
            return;
        }

        string[] guids = AssetDatabase.FindAssets("t:Prefab", new[] { VisualPrefabFolder });
        int built = 0, attached = 0, skipped = 0;

        foreach (string guid in guids)
        {
            string prefabPath = AssetDatabase.GUIDToAssetPath(guid);
            GameObject prefabAsset = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            if (prefabAsset == null) { skipped++; continue; }

            // The visual prefab is an instance of its FBX, so ask Unity where it came from.
            string fbxPath = AssetDatabase.GetAssetPath(
                PrefabUtility.GetCorrespondingObjectFromSource(prefabAsset) as GameObject ?? prefabAsset);
            if (string.IsNullOrEmpty(fbxPath) || fbxPath == prefabPath)
                fbxPath = "Assets/Models/" + System.IO.Path.GetFileNameWithoutExtension(prefabPath) + ".FBX";

            AnimationClip clip = null;
            foreach (Object o in AssetDatabase.LoadAllAssetsAtPath(fbxPath))
                if (o is AnimationClip c && !c.legacy && !c.name.StartsWith("__")) { clip = c; break; }
            if (clip == null)
            {
                Debug.LogWarning($"[CreateAIFishAnimators] No clip for {prefabPath} (looked in {fbxPath}).");
                skipped++;
                continue;
            }

            EnsureClipsLoop(fbxPath);
            string name = System.IO.Path.GetFileNameWithoutExtension(prefabPath);
            string controllerPath = $"{OutputFolder}/{name}Animator.controller";
            if (BuildController(clip, controllerPath)) built++;

            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(controllerPath);
            if (controller == null) { skipped++; continue; }

            GameObject contents = PrefabUtility.LoadPrefabContents(prefabPath);
            try
            {
                Animator animator = contents.GetComponent<Animator>();
                if (animator == null) animator = contents.AddComponent<Animator>();
                animator.runtimeAnimatorController = controller;
                animator.applyRootMotion = false;
                animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
                PrefabUtility.SaveAsPrefabAsset(contents, prefabPath);
                attached++;
            }
            finally { PrefabUtility.UnloadPrefabContents(contents); }
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log($"[CreateAIFishAnimators] Built {built} per-variant controller(s), attached {attached} to visual prefabs, skipped {skipped}.");
    }

    private static bool CreateControllerForFbx(string fbxPath)
    {
        if (AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath) == null)
        {
            Debug.LogWarning($"FBX not found at {fbxPath}, skipping.");
            return false;
        }

        Object[] assets = AssetDatabase.LoadAllAssetsAtPath(fbxPath);
        AnimationClip swimClip = null;
        foreach (var o in assets)
        {
            if (o is AnimationClip clip && !clip.legacy)
            {
                swimClip = clip;
                break;
            }
        }

        if (swimClip == null)
        {
            Debug.LogWarning($"No AnimationClip found in {fbxPath}. Ensure Import Animation is enabled.");
            return false;
        }

        EnsureClipsLoop(fbxPath);

        string speciesName = GetSpeciesName(fbxPath);
        return BuildController(swimClip, GetControllerPath(speciesName));
    }

    /// <summary>Idle/Swim controller driven by the Speed float, both states playing <paramref name="swimClip"/>.</summary>
    private static bool BuildController(AnimationClip swimClip, string controllerPath)
    {
        AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(controllerPath);
        controller.AddParameter(SpeedParam, AnimatorControllerParameterType.Float);

        AnimatorStateMachine root = controller.layers[0].stateMachine;
        AnimatorState idleState = root.AddState("Idle");
        idleState.motion = swimClip;              // only one clip exists; idle = the same cycle, slowed down
        idleState.speed = IdleAnimationSpeed;
        idleState.writeDefaultValues = true;
        AnimatorState swimState = root.AddState("Swim");
        swimState.motion = swimClip;
        swimState.writeDefaultValues = true;

        // Default to Swim: an AI fish that never writes Speed still animates instead of freezing.
        root.defaultState = swimState;

        AnimatorStateTransition toSwim = idleState.AddTransition(swimState);
        toSwim.AddCondition(AnimatorConditionMode.Greater, 0.1f, SpeedParam);
        toSwim.duration = 0.1f;
        toSwim.hasExitTime = false;

        AnimatorStateTransition toIdle = swimState.AddTransition(idleState);
        toIdle.AddCondition(AnimatorConditionMode.Less, 0.1f, SpeedParam);
        toIdle.duration = 0.1f;
        toIdle.hasExitTime = false;

        return true;
    }
}
