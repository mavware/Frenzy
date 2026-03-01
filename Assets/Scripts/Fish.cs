using UnityEngine;

/// <summary>
/// Base class for all fish. Handles size tier (feeding hierarchy), movement on globe, and scale by tier.
/// </summary>
[RequireComponent(typeof(SphericalMovement))]
public class Fish : MonoBehaviour
{
    [Header("Size")]
    [SerializeField] private int sizeTier = 0;
    [SerializeField] private float baseScale = 0.5f;
    [SerializeField] private float scalePerTier = 0.4f;

    [Header("Eating")]
    [SerializeField] private float eatRadius = 1.5f;
    [Tooltip("Fraction of eat radius that counts as actual contact (touch). Used for being eaten and eating.")]
    [Range(0.1f, 1f)]
    [SerializeField] private float contactRadiusFraction = 0.4f;

    protected SphericalMovement sphericalMovement;
    protected GlobeArena globe;

    /// <summary>Exposes spherical movement for other systems (e.g. AI chasing).</summary>
    public SphericalMovement SphericalMovement => sphericalMovement;

    public int SizeTier => sizeTier;
    public float EatRadius => eatRadius * GetScaleForTier(sizeTier);
    /// <summary>Distance at which fish are considered touching (for eat / be eaten). Smaller than EatRadius.</summary>
    public float ContactRadius => EatRadius * contactRadiusFraction;
    public float CurrentScale => GetScaleForTier(sizeTier);

    protected virtual void Awake()
    {
        sphericalMovement = GetComponent<SphericalMovement>();
        globe = FindFirstObjectByType<GlobeArena>();
        OrientCapsuleVisual();
        ApplyScale();
    }

    /// <summary>Ensure capsule visual is long along front/back (not up). Run on Awake so prefabs work.</summary>
    private void OrientCapsuleVisual()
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

    protected void ApplyScale()
    {
        transform.localScale = Vector3.one * GetScaleForTier(sizeTier);
    }

    /// <summary>Can this fish eat the other? (We are bigger.)</summary>
    public bool CanEat(Fish other)
    {
        return other != null && sizeTier > other.SizeTier;
    }

    /// <summary>Would the other fish eat us? (They are bigger.)</summary>
    public bool WouldBeEatenBy(Fish other)
    {
        return other != null && other.SizeTier > sizeTier;
    }

    /// <summary>Square distance on the globe surface is approximated by world distance for small arcs.</summary>
    public float SqrDistanceTo(Fish other)
    {
        if (other == null) return float.MaxValue;
        return (sphericalMovement.WorldPosition - other.sphericalMovement.WorldPosition).sqrMagnitude;
    }

    public bool IsInEatRange(Fish other)
    {
        return SqrDistanceTo(other) <= EatRadius * EatRadius;
    }

    /// <summary>True if the other fish is close enough to count as contact (touch) for eating.</summary>
    public bool IsInContactRange(Fish other)
    {
        return SqrDistanceTo(other) <= ContactRadius * ContactRadius;
    }

    public virtual void OnEatenBy(Fish eater)
    {
        // Override for effects, score, etc.
        Destroy(gameObject);
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        if (baseScale < 0.01f) baseScale = 0.01f;
        if (scalePerTier < 0) scalePerTier = 0;
    }
#endif
}
