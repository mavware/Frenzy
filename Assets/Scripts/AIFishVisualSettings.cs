using UnityEngine;

/// <summary>
/// Optional component on AI fish visual prefabs. Stores per-species mesh scale and rotation
/// so each species renders at the correct size and orientation on the globe.
/// Mirrors PlayerVisualSettings for the player fish.
/// </summary>
public class AIFishVisualSettings : MonoBehaviour
{
    [Tooltip("Scale applied to the visual when parented under the fish (FBX models are often tiny; e.g. 50).")]
    [SerializeField] private float meshScale = 50f;

    [Tooltip("Local Euler rotation for the visual mesh so the model faces forward on the sphere. " +
        "The fish FBXs import nose = +Z and dorsal = +Y, which already matches the fish root " +
        "(forward = swim direction, up = away from the globe), so zero is correct for them.")]
    [SerializeField] private Vector3 visualRotationEuler = Vector3.zero;

    public float MeshScale => meshScale;
    public Vector3 VisualRotationEuler => visualRotationEuler;
}
