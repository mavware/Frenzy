using UnityEngine;
using UnityEditor;
using UnityEditor.Animations;

/// <summary>
/// Creates an Animator Controller for the player fish that plays the AngelFish_04 swim animation
/// when the "Speed" parameter is greater than 0.1 (driven by Fish.SetMovementSpeed).
/// </summary>
public static class CreatePlayerFishAnimator
{
    private const string FbxPath = "Assets/Models/AngelFish_04.FBX";
    private const string ControllerPath = "Assets/Resources/PlayerFishAnimator.controller";
    private const string SpeedParam = "Speed";

    [MenuItem("Tools/Frenzy World/Create Player Fish Animator Controller")]
    public static void CreateController()
    {
        Object[] assets = AssetDatabase.LoadAllAssetsAtPath(FbxPath);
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
            Debug.LogWarning("No AnimationClip found in " + FbxPath + ". Ensure the FBX has Import Animation enabled and contains a clip.");
            return;
        }

        // Ensure swim animation loops (FBX clips often import with Loop off).
        if (swimClip.wrapMode != WrapMode.Loop)
        {
            swimClip.wrapMode = WrapMode.Loop;
            EditorUtility.SetDirty(swimClip);
        }

        if (!AssetDatabase.IsValidFolder("Assets/Resources"))
            AssetDatabase.CreateFolder("Assets", "Resources");

        AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
        controller.AddParameter(SpeedParam, AnimatorControllerParameterType.Float);

        AnimatorStateMachine root = controller.layers[0].stateMachine;
        AnimatorState idleState = root.AddState("Idle");
        idleState.writeDefaultValues = true;
        AnimatorState swimState = root.AddState("Swim");
        swimState.motion = swimClip;
        swimState.writeDefaultValues = true;

        root.defaultState = idleState;

        AnimatorStateTransition toSwim = idleState.AddTransition(swimState);
        toSwim.AddCondition(AnimatorConditionMode.Greater, 0.1f, SpeedParam);
        toSwim.duration = 0.1f;
        toSwim.hasExitTime = false;

        AnimatorStateTransition toIdle = swimState.AddTransition(idleState);
        toIdle.AddCondition(AnimatorConditionMode.Less, 0.1f, SpeedParam);
        toIdle.duration = 0.1f;
        toIdle.hasExitTime = false;

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Selection.activeObject = controller;
        Debug.Log("Created " + ControllerPath + " with Idle/Swim driven by parameter \"" + SpeedParam + "\". Assign this controller to the player Visual's Animator (or it will be assigned at runtime if present in Resources).");
    }
}
