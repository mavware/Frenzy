using UnityEngine;

/// <summary>
/// Optional component on the PlayerVisual prefab. When present, GameManager uses this scale
/// when instantiating the player visual so you can tune size per-prefab without code changes.
/// </summary>
public class PlayerVisualSettings : MonoBehaviour
{
    [Tooltip("Scale applied to the visual when parented under the player (FBX models are often tiny; e.g. 50).")]
    [SerializeField] private float meshScale = 50f;

    public float MeshScale => meshScale;
}
