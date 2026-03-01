using UnityEngine;

/// <summary>
/// Bird flying above the globe. Same size-tier rules as fish: player grows when eating smaller, dies when touching larger.
/// </summary>
[RequireComponent(typeof(SphericalMovement))]
public class Bird : MonoBehaviour
{
    [Header("Size")]
    [SerializeField] private int sizeTier = 0;
    [SerializeField] private float baseScale = 0.4f;
    [SerializeField] private float scalePerTier = 0.35f;

    [Header("Contact")]
    [SerializeField] private float eatRadius = 1.2f;
    [Range(0.1f, 1f)]
    [SerializeField] private float contactRadiusFraction = 0.4f;
    [Tooltip("Minimum arc distance (world units) for 'flying over' contact. Birds fly above the surface so we use arc distance.")]
    [SerializeField] private float minContactArc = 1.5f;

    private SphericalMovement sphericalMovement;

    public SphericalMovement SphericalMovement => sphericalMovement;
    public int SizeTier => sizeTier;
    public float ContactRadius => Mathf.Max(minContactArc, eatRadius * GetScaleForTier(sizeTier) * contactRadiusFraction);
    public float CurrentScale => GetScaleForTier(sizeTier);

    private void Awake()
    {
        sphericalMovement = GetComponent<SphericalMovement>();
        OrientVisual();
        ApplyScale();
    }

    private void OrientVisual()
    {
        Transform visual = transform.Find("Visual");
        if (visual != null)
            visual.localRotation = Quaternion.Euler(-90f, 0f, 0f);
    }

    public float GetScaleForTier(int tier)
    {
        return baseScale + tier * scalePerTier;
    }

    public void SetSizeTier(int tier)
    {
        sizeTier = Mathf.Max(0, tier);
        ApplyScale();
    }

    private void ApplyScale()
    {
        transform.localScale = Vector3.one * GetScaleForTier(sizeTier);
    }

    public float SqrDistanceTo(Vector3 worldPosition)
    {
        return (sphericalMovement.WorldPosition - worldPosition).sqrMagnitude;
    }

    /// <summary>True when the bird is flying "over" the given position (e.g. player on surface). Uses arc distance on the globe so height difference doesn't block contact.</summary>
    public bool IsInContactRange(Vector3 worldPosition)
    {
        Vector3 center = sphericalMovement.GetCenter();
        float R = Mathf.Max(0.1f, sphericalMovement.GlobeRadius);
        Vector3 playerDir = (worldPosition - center).normalized;
        Vector3 birdDir = (sphericalMovement.WorldPosition - center).normalized;
        float dot = Vector3.Dot(playerDir, birdDir);
        float angle = Mathf.Acos(Mathf.Clamp(dot, -1f, 1f));
        float arcDist = angle * R;
        return arcDist <= ContactRadius;
    }

    public void OnEatenBy(Fish eater)
    {
        Destroy(gameObject);
    }
}
