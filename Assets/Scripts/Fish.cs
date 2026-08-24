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
    [Tooltip("Optional multiplier (e.g. 1.5 for boss).")]
    [SerializeField] private float scaleMultiplier = 1f;

    [Header("Visual")]
    [Tooltip("Local rotation (Euler) for the Visual mesh. Default -90 X faces forward on the sphere; adjust if the model is wrong way (e.g. add 0,180,0 to flip).")]
    [SerializeField] private Vector3 visualRotationEuler = new Vector3(-90f, 0f, 0f);

    [Header("Animation")]
    [Tooltip("Animator parameter set when fish moves (e.g. Speed). Leave empty to skip.")]
    [SerializeField] private string movementSpeedParam = "Speed";
    private Animator _animator;

    public Vector3 VisualRotationEuler => visualRotationEuler;
    public void SetVisualRotationEuler(Vector3 euler) { visualRotationEuler = euler; OrientCapsuleVisual(); }

    [Header("Eating")]
    [Tooltip("Body radius (in unscaled local units) used only when the Visual has no renderers to measure.")]
    [SerializeField] private float fallbackBodyRadius = 1.5f;
    [Tooltip("How far two bodies must interpenetrate to count as touching. 1 = trigger the moment the body " +
        "spheres graze; lower values require more visible overlap first.")]
    [Range(0.2f, 1.2f)]
    [SerializeField] private float contactOverlapFraction = 0.8f;

    /// <summary>Body radius measured from the Visual, in local units before tier scaling. -1 = not measured yet.</summary>
    private float _localBodyRadius = -1f;

    protected SphericalMovement sphericalMovement;
    protected GlobeArena globe;

    /// <summary>Exposes spherical movement for other systems (e.g. AI chasing).</summary>
    public SphericalMovement SphericalMovement => sphericalMovement;

    public int SizeTier => sizeTier;

    private bool _isPlayerChecked;
    private bool _isPlayer;

    /// <summary>
    /// True when this is the player's fish. Cached: the proximity loops ask this of every fish in the
    /// level several times a frame, and GetComponent is not free at that rate.
    /// </summary>
    public bool IsPlayer
    {
        get
        {
            if (!_isPlayerChecked)
            {
                _isPlayer = GetComponent<PlayerFish>() != null;
                _isPlayerChecked = true;
            }
            return _isPlayer;
        }
    }

    /// <summary>World-space radius of this fish's body, measured from the Visual mesh and scaled by tier.</summary>
    public float BodyRadius => LocalBodyRadius * CurrentScale;
    public float EatRadius => BodyRadius;
    /// <summary>This fish's share of a contact test. Two fish touch when their centers are within the sum of both.</summary>
    public float ContactRadius => BodyRadius * contactOverlapFraction;
    public float CurrentScale => GetScaleForTier(sizeTier) * scaleMultiplier;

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
    /// Call after swapping the Visual child so the body radius is re-measured from the new mesh.
    /// The spawner does this for AI fish; GameManager does it for the player.
    /// </summary>
    public void RefreshBodyMeasurement()
    {
        _localBodyRadius = -1f;
    }

    /// <summary>
    /// Half the mean of the Visual's length and height, in this transform's local space (so tier scale is
    /// applied on top). A fish is elongated, so a single sphere splits the difference between nose-to-tail
    /// and dorsal-to-belly rather than using either extreme.
    /// Uses Mesh.bounds, not vertices - the FBXs import with Read/Write disabled, so vertex data is not
    /// available at runtime.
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

            // Transform the mesh AABB's 8 corners into our local space and take their extent.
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

        Vector3 size = max - min;
        float radius = (size.z + size.y) * 0.25f;
        return radius > 0.0001f ? radius : fallbackBodyRadius;
    }

    protected virtual void Awake()
    {
        sphericalMovement = GetComponent<SphericalMovement>();
        globe = FindFirstObjectByType<GlobeArena>();
        _animator = GetComponentInChildren<Animator>();
        OrientCapsuleVisual();
        ApplyScale();
        ActorRegistry.Add(this);
    }

    /// <summary>By lifetime, not by enabled state - see ActorRegistry.</summary>
    protected virtual void OnDestroy()
    {
        ActorRegistry.Remove(this);
    }

    /// <summary>Call each frame with movement speed (0 = idle, 1 = normal move). Drives Animator parameter for swim animation.</summary>
    public void SetMovementSpeed(float speed)
    {
        if (_animator == null)
            _animator = GetComponentInChildren<Animator>();
        if (_animator != null && !string.IsNullOrEmpty(movementSpeedParam))
            _animator.SetFloat(movementSpeedParam, speed);
    }

    /// <summary>Set Animator playback speed (e.g. 2 = double speed during jump/dash).</summary>
    public void SetAnimationSpeed(float speed)
    {
        if (_animator == null)
            _animator = GetComponentInChildren<Animator>();
        if (_animator != null)
            _animator.speed = Mathf.Max(0.01f, speed);
    }

    /// <summary>Apply base rotation to Visual so mesh faces forward. Run on Awake so prefabs work.</summary>
    private void OrientCapsuleVisual()
    {
        Transform visual = transform.Find("Visual");
        if (visual != null)
            visual.localRotation = Quaternion.Euler(visualRotationEuler);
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
        transform.localScale = Vector3.one * GetScaleForTier(sizeTier) * scaleMultiplier;
    }

    /// <summary>Set scale multiplier (e.g. 1.5 for boss so largest enemy is half again as big).</summary>
    public void SetScaleMultiplier(float multiplier)
    {
        scaleMultiplier = Mathf.Max(0.01f, multiplier);
        ApplyScale();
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
        if (other == null) return false;
        float reach = EatRadius + other.BodyRadius;
        return SqrDistanceTo(other) <= reach * reach;
    }

    /// <summary>
    /// True if the two fish are touching. Symmetric: the test is against the sum of both bodies' radii,
    /// so a small fish meeting a big one triggers as soon as either body reaches the other.
    /// </summary>
    public bool IsInContactRange(Fish other)
    {
        if (other == null) return false;
        float touching = ContactRadius + other.ContactRadius;
        return SqrDistanceTo(other) <= touching * touching;
    }

    public virtual void OnEatenBy(Fish eater)
    {
        // Something the size of this fish just went down: leave a puff where it was. Destroy is deferred
        // to the end of the frame, but the burst is spawned from the position now, so it does not matter
        // that this object is on its way out.
        Vector3 radialUp = sphericalMovement != null ? sphericalMovement.PositionOnSphere : Vector3.up;
        WaterFX.PlayOneShot(WaterFX.Config?.eaten, transform.position, radialUp, SizeBasisFor(BodyRadius));
        Destroy(gameObject);
    }

    /// <summary>
    /// A bigger meal makes a bigger burst. Body radius is divided down to a multiplier near 1 for an
    /// ordinary fish, so the scale configured on the effect stays the value you actually see.
    ///
    /// The floor is 1 rather than something smaller: the smallest fish are a third of a body radius, and
    /// scaling their burst down in proportion took it to five pixels on screen. A guppy still gets a
    /// smaller puff than a boss, but never one too small to notice.
    /// </summary>
    public static float SizeBasisFor(float bodyRadius)
    {
        return Mathf.Clamp(bodyRadius / 1.5f, 1f, 3f);
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        if (baseScale < 0.01f) baseScale = 0.01f;
        if (scalePerTier < 0) scalePerTier = 0;
        if (fallbackBodyRadius < 0.01f) fallbackBodyRadius = 0.01f;
        _localBodyRadius = -1f;
    }
#endif
}
