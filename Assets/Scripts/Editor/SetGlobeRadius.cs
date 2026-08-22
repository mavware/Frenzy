using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Resizes the authored globe to GlobeArena.DefaultRadius. The radius lives on a component in the scene,
/// so changing the constant alone does nothing to the scene that is actually played - this pushes it
/// through.
///
/// Everything downstream is derived, so nothing else needs touching: UpdateVisualScale rescales the water
/// and ocean floor, and GlobeSceneBuilder recomputes the camera height from the radius on
/// every scene load.
/// </summary>
public static class SetGlobeRadius
{
    [MenuItem("Tools/Frenzy World/Set Globe Radius")]
    public static void Apply()
    {
        var arena = Object.FindFirstObjectByType<GlobeArena>();
        if (arena == null)
        {
            Debug.LogWarning("No GlobeArena in the open scene.");
            return;
        }

        float previous = arena.Radius;
        if (Mathf.Approximately(previous, GlobeArena.DefaultRadius))
        {
            Debug.Log($"Globe radius is already {previous:0.#} -- nothing to change.");
            return;
        }

        Undo.RecordObject(arena, "Set Globe Radius");
        arena.SetRadius(GlobeArena.DefaultRadius);   // also calls UpdateVisualScale
        EditorUtility.SetDirty(arena);

        // The follow camera's resting distance is stored on the component as well; the runtime resets it
        // from the radius, but fixing it here keeps the editor view honest.
        var globeCam = Object.FindFirstObjectByType<GlobeCamera>();
        if (globeCam != null)
        {
            Undo.RecordObject(globeCam, "Set Globe Radius");
            globeCam.SetHeight(GlobeCamera.HeightForRadius(GlobeArena.DefaultRadius));
            EditorUtility.SetDirty(globeCam);
        }

        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        Debug.Log($"Globe radius {previous:0.#} -> {GlobeArena.DefaultRadius:0.#}. Save the scene to keep it.");
    }
}
