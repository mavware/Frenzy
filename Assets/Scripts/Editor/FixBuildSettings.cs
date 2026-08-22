using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Puts the real playable scene into Build Settings, under a real name.
///
/// The project shipped with only the empty SampleScene enabled, so a build contained no level at all and
/// only "worked" because GameManager rebuilds the world at runtime through GlobeSceneBuilder. That also
/// made the runtime build the only thing a player ever saw, which is why the authored scene was free to
/// drift out of date.
///
/// Renaming is safe: level progression is SceneManager.LoadScene(GetActiveScene().name), so it follows
/// whatever the scene is called, and Build Settings entries carry the guid.
/// </summary>
public static class FixBuildSettings
{
    private const string LegacyScenePath = "Assets/Some scene.unity";
    private const string MainScenePath = "Assets/Scenes/FrenzyWorld.unity";
    private const string TemplateScenePath = "Assets/Scenes/SampleScene.unity";
    private const string ScenesFolder = "Assets/Scenes";

    [MenuItem("Tools/Frenzy World/Fix Build Settings Scenes")]
    public static void FixScenes()
    {
        if (!MoveMainScene()) return;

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

        Debug.Log($"Build Settings updated: '{MainScenePath}' is now scene 0 (enabled); "
            + $"'{TemplateScenePath}' listed but disabled.");
    }

    /// <summary>
    /// Move the playable scene to <see cref="MainScenePath"/>. Returns false only when it cannot be found
    /// at either path, or when the user declines to save it first.
    /// </summary>
    private static bool MoveMainScene()
    {
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(MainScenePath) != null)
            return true; // already moved; this runs again only to re-apply Build Settings

        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(LegacyScenePath) == null)
        {
            Debug.LogError($"Playable scene not found at '{MainScenePath}' or '{LegacyScenePath}' — "
                + "Build Settings not changed.");
            return false;
        }

        // Moving a scene that is open with unsaved edits would strand those edits, so settle them first.
        Scene open = SceneManager.GetSceneByPath(LegacyScenePath);
        if (open.IsValid() && open.isDirty && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
        {
            Debug.LogWarning("Scene has unsaved changes and was not saved — nothing was renamed or changed.");
            return false;
        }

        if (!AssetDatabase.IsValidFolder(ScenesFolder))
            AssetDatabase.CreateFolder("Assets", "Scenes");

        // MoveAsset keeps the guid, so the .meta, Build Settings and any asset reference all follow.
        string error = AssetDatabase.MoveAsset(LegacyScenePath, MainScenePath);
        if (!string.IsNullOrEmpty(error))
        {
            Debug.LogError($"Could not move '{LegacyScenePath}' to '{MainScenePath}': {error}");
            return false;
        }

        Debug.Log($"Renamed '{LegacyScenePath}' to '{MainScenePath}'.");
        return true;
    }
}
