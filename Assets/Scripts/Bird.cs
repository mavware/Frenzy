using UnityEngine;

/// <summary>
/// Bird flying above the globe. Same size-tier rules as fish: player grows when eating smaller, dies when touching larger.
/// </summary>
[RequireComponent(typeof(SphericalMovement))]
public class Bird : MonoBehaviour
{
    [Header("Flight")]
    [Tooltip("Distance above the globe surface (world units). Birds fly at this height.")]
    [SerializeField] private float heightAboveGlobe = 2f;

    [Header("Size")]
    [SerializeField] private int sizeTier = 0;
    [SerializeField] private float baseScale = 0.4f;
    [SerializeField] private float scalePerTier = 0.35f;

    /// <summary>
    /// A bird sits half a step above the fish tier it is given - in world size and in the feeding
    /// hierarchy alike - so a tier-2 bird is bigger than every tier-2 fish and smaller than every tier-3
    /// one. On whole tiers a bird was the one creature that could be neither prey nor threat: a same-tier
    /// bird was inert, untinted, and indistinguishable from one you were allowed to eat, yet bouncing off
    /// it taught you nothing about which it was.
    /// Compare a bird against a fish through <see cref="SizeRank"/>, never <see cref="SizeTier"/>.
    /// </summary>
    public const float TierOffset = 0.5f;

    [Header("Visual")]
    [Tooltip("Local rotation (Euler) for the Visual mesh. -90 X suits the capsule placeholder, whose long " +
        "axis is +Y; the bird models import beak = +Z and need zero. The spawner sets this when it swaps in a model.")]
    [SerializeField] private Vector3 visualRotationEuler = new Vector3(-90f, 0f, 0f);

    [Header("Contact")]
    [Tooltip("Body radius (in unscaled local units) used only when the Visual has no renderers to measure.")]
    [SerializeField] private float fallbackBodyRadius = 1.2f;
    [Tooltip("How far two bodies must interpenetrate to count as touching. 1 = trigger the moment the body " +
        "spheres graze; lower values require more visible overlap first.")]
    [Range(0.2f, 1.2f)]
    [SerializeField] private float contactOverlapFraction = 0.8f;
    [Tooltip("Floor on the contact distance (world units) so tiny birds stay catchable.")]
    [SerializeField] private float minContactDistance = 1.5f;

    /// <summary>Body radius measured from the Visual, in local units before tier scaling. -1 = not measured yet.</summary>
    private float _localBodyRadius = -1f;

    private SphericalMovement sphericalMovement;

    public SphericalMovement SphericalMovement => sphericalMovement;
    public int SizeTier => sizeTier;

    /// <summary>
    /// This bird's place in the size hierarchy, on the same scale as <see cref="Fish.SizeTier"/> but
    /// offset by <see cref="TierOffset"/> - so it never lands exactly on a fish tier and every fish/bird
    /// pairing resolves to eat or be eaten.
    /// </summary>
    public float SizeRank => sizeTier + TierOffset;

    /// <summary>World-space radius of this bird's body, measured from the Visual mesh and scaled by tier.</summary>
    public float BodyRadius => LocalBodyRadius * CurrentScale;
    /// <summary>This bird's share of a contact test. Callers add their own radius to it.</summary>
    public float ContactRadius => Mathf.Max(minContactDistance, BodyRadius * contactOverlapFraction);
    public float CurrentScale => GetScaleForTier(sizeTier);

    public Vector3 VisualRotationEuler => visualRotationEuler;

    /// <summary>Set the Visual's base rotation (the spawner calls this after swapping in a model).</summary>
    public void SetVisualRotationEuler(Vector3 euler)
    {
        visualRotationEuler = euler;
        OrientVisual();
    }

    /// <summary>Call after swapping the Visual child so the body radius is re-measured from the new mesh.</summary>
    public void RefreshBodyMeasurement()
    {
        _localBodyRadius = -1f;
    }

    private float LocalBodyRadius
    {
        get
        {
            if (_localBodyRadius < 0f)
                _localBodyRadius = MeasureLocalBodyRadius();
            return _localBodyRadius;
        }
    }

    /// <summary>
    /// Half the mean of the Visual's length and wingspan, in this transform's local space (tier scale is
    /// applied on top). Uses Mesh.bounds rather than vertices, which are unavailable at runtime because the
    /// models import with Read/Write disabled. Mirrors Fish.MeasureLocalBodyRadius.
    /// </summary>
    private float MeasureLocalBodyRadius()
    {
        Transform visual = transform.Find("Visual");
        if (visual == null) return fallbackBodyRadius;

        bool any = false;
        Vector3 min = Vector3.one * float.MaxValue;
        Vector3 max = Vector3.one * float.MinValue;

        foreach (Renderer r in visual.GetComponentsInChildren<Renderer>(true))
        {
            Mesh mesh = null;
            if (r is SkinnedMeshRenderer smr) mesh = smr.sharedMesh;
            if (mesh == null)
            {
                MeshFilter mf = r.GetComponent<MeshFilter>();
                if (mf != null) mesh = mf.sharedMesh;
            }
            if (mesh == null) continue;

            Matrix4x4 toLocal = transform.worldToLocalMatrix * r.transform.localToWorldMatrix;
            Bounds b = mesh.bounds;
            for (int i = 0; i < 8; i++)
            {
                Vector3 corner = new Vector3(
                    (i & 1) == 0 ? b.min.x : b.max.x,
                    (i & 2) == 0 ? b.min.y : b.max.y,
                    (i & 4) == 0 ? b.min.z : b.max.z);
                Vector3 p = toLocal.MultiplyPoint3x4(corner);
                min = Vector3.Min(min, p);
                max = Vector3.Max(max, p);
                any = true;
            }
        }

        if (!any) return fallbackBodyRadius;

        // A bird's wingspan (X) is its widest span, so average it with body length rather than using height.
        Vector3 size = max - min;
        float radius = (size.z + size.x) * 0.25f;
        return radius > 0.0001f ? radius : fallbackBodyRadius;
    }

    private void Awake()
    {
        sphericalMovement = GetComponent<SphericalMovement>();
        sphericalMovement.SetHeightOffset(heightAboveGlobe);
        OrientVisual();
        ApplyScale();
        ActorRegistry.Add(this);
    }

    /// <summary>By lifetime, not by enabled state - see ActorRegistry.</summary>
    private void OnDestroy()
    {
        ActorRegistry.Remove(this);
    }

    private void OrientVisual()
    {
        Transform visual = transform.Find("Visual");
        if (visual != null)
            visual.localRotation = Quaternion.Euler(visualRotationEuler);
    }

    /// <summary>
    /// World scale for a bird on the given tier. Half a tier's worth of growth above the fish of the same
    /// number (see <see cref="TierOffset"/>), so what you can and cannot eat is legible at a glance.
    /// </summary>
    public float GetScaleForTier(int tier)
    {
        return baseScale + (tier + TierOffset) * scalePerTier;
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

    /// <summary>
    /// True when the given position is touching this bird in 3D space (actual collision).
    /// Pass the other body's contact radius so a large fish doesn't have to line its centre up with the
    /// bird - birds are capsules, so their own radius alone is far smaller than a grown player.
    /// </summary>
    public bool IsInContactRange(Vector3 worldPosition, float otherContactRadius = 0f)
    {
        float sqrDist = (sphericalMovement.WorldPosition - worldPosition).sqrMagnitude;
        float r = ContactRadius + Mathf.Max(0f, otherContactRadius);
        return sqrDist <= r * r;
    }

    public void OnEatenBy(Fish eater)
    {
        Vector3 radialUp = sphericalMovement != null ? sphericalMovement.PositionOnSphere : Vector3.up;
        WaterFX.PlayOneShot(WaterFX.Config?.eaten, transform.position, radialUp, Fish.SizeBasisFor(BodyRadius));
        Destroy(gameObject);
    }
}
