using UnityEngine;

/// <summary>
/// Hands a few facts across a scene load, so finishing a level and starting the next one read as one
/// continuous shot rather than two screens with a cut between them.
///
/// Loading a scene destroys everything in it, so this is static - the same trick GameManager uses to keep
/// the level number. It is deliberately tiny: just enough for the incoming level to know it should pick up
/// the camera exactly where the overworld put it and fly down without asking again.
/// </summary>
public static class LevelTransition
{
    /// <summary>True when the next scene load was triggered by the overworld's Dive In button.</summary>
    public static bool FromOverworld;

    /// <summary>Unit direction from the globe centre to the camera when the overworld handed over.</summary>
    public static Vector3 CameraDirection = Vector3.up;

    /// <summary>Camera distance from the globe centre at hand-over.</summary>
    public static float CameraDistance;

    /// <summary>Record where the camera was, so the next level can open on the identical framing.</summary>
    public static void CaptureCamera(Vector3 cameraPosition, Vector3 globeCentre)
    {
        Vector3 offset = cameraPosition - globeCentre;
        CameraDistance = offset.magnitude;
        CameraDirection = CameraDistance > 0.0001f ? offset / CameraDistance : Vector3.up;
        FromOverworld = true;
    }

    public static void Clear()
    {
        FromOverworld = false;
    }

    /// <summary>
    /// Statics survive a domain reload being skipped, so clear them at the start of every play session -
    /// otherwise a run could begin thinking it had just come from an overworld that never happened.
    /// </summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        FromOverworld = false;
        CameraDirection = Vector3.up;
        CameraDistance = 0f;
    }
}
