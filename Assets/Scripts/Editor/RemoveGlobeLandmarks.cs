using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Strips the coloured orientation markers off the globe. Nothing adds GlobeLandmarks any more, but the
/// authored scene still carries the component from when Setup Scene did, and it spawns its markers at
/// runtime - so the scene copy has to be removed by hand. This is that hand.
/// </summary>
public static class RemoveGlobeLandmarks
{
    [MenuItem("Tools/Frenzy World/Remove Globe Landmarks")]
    public static void Remove()
    {
        int removed = 0;

        foreach (var landmarks in Object.FindObjectsByType<GlobeLandmarks>(FindObjectsSortMode.None))
        {
            Undo.DestroyObjectImmediate(landmarks);
            removed++;
        }

        // The markers themselves live under a "GlobeLandmarks" child. It is created at runtime so it is
        // normally absent from the saved scene, but clean it up if a play session ever left one behind.
        var arena = Object.FindFirstObjectByType<GlobeArena>();
        if (arena != null)
        {
            Transform holder = arena.transform.Find("GlobeLandmarks");
            if (holder != null)
            {
                Undo.DestroyObjectImmediate(holder.gameObject);
                removed++;
            }
        }

        if (removed > 0)
        {
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            Debug.Log($"Removed {removed} globe landmark object(s). Save the scene to keep it.");
        }
        else
        {
            Debug.Log("No globe landmarks in the open scene -- nothing to remove.");
        }
    }
}
