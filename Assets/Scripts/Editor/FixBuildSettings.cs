using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Puts the real playable scene into Build Settings. The project shipped with only the empty
/// SampleScene enabled, so builds relied on GameManager rebuilding the world at runtime.
/// </summary>
public static class FixBuildSettings
{
    private const string MainScenePath = "Assets/Some scene.unity";
    private const string TemplateScenePath = "Assets/Scenes/SampleScene.unity";

    [MenuItem("Tools/Globe Frenzy/Fix Build Settings Scenes")]
    public static void FixScenes()
    {
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(MainScenePath) == null)
        {
            Debug.LogError($"Scene not found: {MainScenePath} — Build Settings not changed.");
            return;
        }

        var scenes = new List<EditorBuildSettingsScene>
        {
            // Index 0: the scene that actually loads at startup.
            new EditorBuildSettingsScene(MainScenePath, true)
        };

        // Keep the empty template listed but excluded from builds.
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(TemplateScenePath) != null)
            scenes.Add(new EditorBuildSettingsScene(TemplateScenePath, false));

        EditorBuildSettings.scenes = scenes.ToArray();
        AssetDatabase.SaveAssets();

        Debug.Log($"Build Settings updated: '{MainScenePath}' is now scene 0 (enabled); " +
                  $"'{TemplateScenePath}' listed but disabled.");
    }
}
