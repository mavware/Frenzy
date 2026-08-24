using UnityEngine;

/// <summary>
/// Optional component on bird visual prefabs. Stores per-species mesh scale and rotation so each bird
/// renders at the correct size and orientation on the globe. Mirrors AIFishVisualSettings.
/// </summary>
public class BirdVisualSettings : MonoBehaviour
{
    [Tooltip("Scale applied to the visual when parented under the bird. Lower than the fish's 50 because the " +
        "sparrow's wingspan is large in model space - 20 puts a tier-0 bird midway between a tier-0 and a " +
        "tier-1 fish, which is where Bird.TierOffset means it to sit.")]
    [SerializeField] private float meshScale = 20f;

    [Tooltip("Local Euler rotation for the visual mesh. The sparrow imports beak = +Z and back = +Y, " +
        "matching the bird root (forward = flight direction, up = away from the globe), so zero is correct.")]
    [SerializeField] private Vector3 visualRotationEuler = Vector3.zero;

    public float MeshScale => meshScale;
    public Vector3 VisualRotationEuler => visualRotationEuler;
}
