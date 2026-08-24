using UnityEngine;

/// <summary>
/// Keeps a transform on the surface of a sphere (globe) and provides tangent-space movement.
/// Attach to any object that should move on the globe surface.
/// </summary>
[RequireComponent(typeof(Transform))]
public class SphericalMovement : MonoBehaviour
{
    [Header("Globe")]
    [Tooltip("Assign the globe arena, or leave empty to auto-find. Radius and center always come from here.")]
    [SerializeField] private GlobeArena globeArena;

    [Header("Orientation")]
    [Tooltip("World axis used as 'north pole' for the globe (e.g. Vector3.up)")]
    [SerializeField] private Vector3 globeUp = Vector3.up;
    [Tooltip("Extra height above the globe surface (e.g. 2 for birds flying above water).")]
    [SerializeField] private float heightOffset;

    /// <summary>Set height above the globe surface (e.g. bird flight altitude). Use 0 for objects on the surface.</summary>
    public void SetHeightOffset(float offset) { heightOffset = Mathf.Max(0f, offset); }

    private Vector3 _positionOnSphere;   // normalized direction from center
    private Vector3 _forwardTangent;     // movement forward, tangent to sphere
    private float _headingDegrees;       // angle around the globe (0 = east, 90 = north along equator)
    private float _jumpOffset;           // radial offset above surface (for jump)

    public Vector3 PositionOnSphere => IsPositionValid() ? _positionOnSphere : globeUp.normalized;
    public Vector3 ForwardTangent => _forwardTangent;
    public float GlobeRadius => globeArena != null ? globeArena.Radius : 10f;
    public float EffectiveRadius => GlobeRadius + heightOffset;
    public Transform GlobeCenter => globeArena != null ? globeArena.transform : null;
    public Vector3 WorldPosition => GetWorldPosition();

    private void Awake()
    {
        if (globeArena == null)
            globeArena = FindFirstObjectByType<GlobeArena>();

        // Initialize position from current transform
        Vector3 toMe = transform.position - GetCenter();
        if (toMe.sqrMagnitude > 0.001f)
        {
            _positionOnSphere = toMe.normalized;
            _forwardTangent = Vector3.ProjectOnPlane(transform.forward, _positionOnSphere).normalized;
            if (_forwardTangent.sqrMagnitude < 0.01f)
                _forwardTangent = Vector3.ProjectOnPlane(Vector3.forward, _positionOnSphere).normalized;
        }
        else
        {
            _positionOnSphere = globeUp.normalized;
            _forwardTangent = Vector3.ProjectOnPlane(Vector3.forward, _positionOnSphere).normalized;
        }

        SnapToSphere();
    }

    public Vector3 GetCenter()
    {
        return globeArena != null ? globeArena.GetCenter() : Vector3.zero;
    }

    private bool IsPositionValid()
    {
        if (float.IsNaN(_positionOnSphere.x) || float.IsNaN(_positionOnSphere.y) || float.IsNaN(_positionOnSphere.z))
            return false;
        return _positionOnSphere.sqrMagnitude >= 0.0001f;
    }

    /// <summary>Recover position from transform or globe up if internal state is invalid (fixes stuck/can't collide).</summary>
    public void RecoverPosition()
    {
        if (IsPositionValid()) return;
        Vector3 center = GetCenter();
        Vector3 toMe = transform.position - center;
        if (!float.IsNaN(toMe.x) && !float.IsNaN(toMe.y) && !float.IsNaN(toMe.z) && toMe.sqrMagnitude > 0.01f)
        {
            _positionOnSphere = toMe.normalized;
            if (float.IsNaN(_positionOnSphere.x)) _positionOnSphere = globeUp.normalized;
        }
        else
            _positionOnSphere = globeUp.normalized;
        _forwardTangent = Vector3.ProjectOnPlane(Vector3.forward, _positionOnSphere).normalized;
        if (_forwardTangent.sqrMagnitude < 0.01f)
            _forwardTangent = Vector3.Cross(globeUp, _positionOnSphere).normalized;
        SnapToSphere();
    }

    /// <summary>
    /// Advance along the great circle running through this position in the given tangent direction.
    ///
    /// A step of arc length d on a sphere of radius r is a rotation of d/r radians in the plane spanned by
    /// the position and the heading, which moves both together:
    ///
    ///     p' = p·cos(a) + t·sin(a)
    ///     t' = t·cos(a) - p·sin(a)
    ///
    /// Exact, and defined everywhere on the sphere. This used to integrate theta and phi separately and
    /// clamp theta away from the poles, which made the poles sticky: anything heading over one could not
    /// cross, so it pinned itself to a ring 1 degree out and whipped around it (the phi step is divided by
    /// sin(theta), which the clamp held at 0.02). Fish that wandered north or south stayed there, which is
    /// most of what "the fish all congregate in the same places" was. There is no pole here to get caught
    /// on - the rotation carries a fish straight over one and out the other side.
    ///
    /// t' is also the correct parallel transport of the heading, so swimming "straight" traces a real
    /// great circle rather than drifting.
    /// </summary>
    public void MoveInTangentDirection(Vector3 worldTangentDirection, float speed)
    {
        RecoverPosition();
        RefreshGlobeIfNeeded();
        if (GlobeRadius < 0.1f) return;
        if (!IsPositionValid()) return;

        Vector3 up = _positionOnSphere.normalized;
        Vector3 tangent = Vector3.ProjectOnPlane(worldTangentDirection, up);
        float tangentLen = tangent.magnitude;
        if (tangentLen < 0.0001f) return;
        tangent /= tangentLen;

        // Arc length over radius. Birds use EffectiveRadius, so flying higher covers the same ground speed.
        float angle = speed * Time.deltaTime / EffectiveRadius;
        if (Mathf.Abs(angle) < 1e-7f) return;

        float cos = Mathf.Cos(angle);
        float sin = Mathf.Sin(angle);
        Vector3 newPos = up * cos + tangent * sin;
        Vector3 newTangent = tangent * cos - up * sin;

        if (float.IsNaN(newPos.x) || newPos.sqrMagnitude < 0.5f) return;

        _positionOnSphere = newPos.normalized;
        // Perpendicular already by construction; re-projected only to stop float drift accumulating.
        _forwardTangent = Vector3.ProjectOnPlane(newTangent, _positionOnSphere).normalized;
        if (_forwardTangent.sqrMagnitude < 0.01f)
            EnsureForwardTangentValid(_positionOnSphere);
        SnapToSphere();
    }

    /// <summary>
    /// Point in a uniformly random direction along the surface. Spawners call this: without it every
    /// creature inherits the prefab's identity rotation, so their headings all start as the same world
    /// axis projected onto the sphere - a vector field whose flow lines are the meridians of that axis.
    /// Every fish then swims a meridian and they all pile into the two points those meridians meet at.
    /// </summary>
    public void SetRandomHeading()
    {
        Vector3 up = PositionOnSphere;
        // Any axis not parallel to up gives a first tangent to measure the angle from.
        Vector3 reference = Vector3.Cross(up, Mathf.Abs(up.y) < 0.9f ? Vector3.up : Vector3.right);
        if (reference.sqrMagnitude < 0.0001f)
            reference = Vector3.Cross(up, Vector3.forward);
        reference = reference.normalized;

        Vector3 other = Vector3.Cross(up, reference).normalized;
        float angle = Random.Range(0f, Mathf.PI * 2f);
        _forwardTangent = (reference * Mathf.Cos(angle) + other * Mathf.Sin(angle)).normalized;
        if (_forwardTangent.sqrMagnitude < 0.01f)
            EnsureForwardTangentValid(up);
        SnapToSphere();
    }

    private void EnsureForwardTangentValid(Vector3 up)
    {
        if (_forwardTangent.sqrMagnitude > 0.01f)
        {
            _forwardTangent = Vector3.ProjectOnPlane(_forwardTangent, up).normalized;
            if (_forwardTangent.sqrMagnitude > 0.01f) return;
        }
        // Degenerate (e.g. at pole): pick a stable tangent (e.g. along equator)
        Vector3 right = Vector3.Cross(globeUp, up);
        if (right.sqrMagnitude < 0.0001f)
            right = Vector3.Cross(up, Vector3.forward);
        _forwardTangent = right.normalized;
    }

    /// <summary>Set position by a direction from globe center (will be normalized).</summary>
    public void SetPositionOnSphere(Vector3 directionFromCenter)
    {
        if (directionFromCenter.sqrMagnitude < 0.0001f)
            _positionOnSphere = globeUp.normalized;
        else
            _positionOnSphere = directionFromCenter.normalized;
        SnapToSphere();
    }

    /// <summary>Set forward in the tangent plane (will be projected and normalized).</summary>
    public void SetForwardTangent(Vector3 tangentDirection)
    {
        _forwardTangent = Vector3.ProjectOnPlane(tangentDirection, _positionOnSphere).normalized;
        if (_forwardTangent.sqrMagnitude < 0.01f)
            _forwardTangent = Vector3.ProjectOnPlane(transform.forward, _positionOnSphere).normalized;
    }

    /// <summary>
    /// How far above the surface a jump currently holds this object. Zero while swimming, so it doubles
    /// as "is this thing actually in the water" - which is what the wake asks before leaving any.
    /// </summary>
    public float JumpOffset => _jumpOffset;

    /// <summary>Set radial offset above the surface (e.g. for jump). 0 = on surface.</summary>
    public void SetJumpOffset(float offset)
    {
        _jumpOffset = Mathf.Max(0f, offset);
    }

    /// <summary>Turn in place on the globe. Positive angle = turn right, negative = turn left. Does not move position.</summary>
    public void Turn(float angleRadians)
    {
        RecoverPosition();
        if (!IsPositionValid()) return;
        EnsureForwardTangentValid(_positionOnSphere.normalized);
        Vector3 up = _positionOnSphere.normalized;
        Vector3 right = Vector3.Cross(up, _forwardTangent).normalized;
        if (right.sqrMagnitude < 0.01f) return;
        float c = Mathf.Cos(angleRadians);
        float s = Mathf.Sin(angleRadians);
        _forwardTangent = (c * _forwardTangent + s * right).normalized;
        SnapToSphere();
    }

    /// <summary>Face a world position (e.g. target). Forward will point toward it on the sphere.</summary>
    public void FaceToward(Vector3 worldTarget)
    {
        Vector3 center = GetCenter();
        Vector3 toTarget = (worldTarget - center).normalized;
        _forwardTangent = Vector3.ProjectOnPlane(toTarget - Vector3.Dot(toTarget, _positionOnSphere) * _positionOnSphere, _positionOnSphere).normalized;
        if (_forwardTangent.sqrMagnitude < 0.01f) return;
    }

    private void LateUpdate()
    {
        RefreshGlobeIfNeeded();
        if (!IsPositionValid())
            RecoverPosition();
        else
            SnapToSphere();
    }

    private void RefreshGlobeIfNeeded()
    {
        if (globeArena != null) return;
        globeArena = FindFirstObjectByType<GlobeArena>();
    }

    private void SnapToSphere()
    {
        RefreshGlobeIfNeeded();
        if (!IsPositionValid())
        {
            RecoverPosition();
            return;
        }
        Vector3 center = GetCenter();
        Vector3 up = _positionOnSphere.normalized;
        if (float.IsNaN(up.x) || up.sqrMagnitude < 0.5f) return;
        float radius = GlobeRadius + heightOffset + _jumpOffset;
        transform.position = center + up * radius;
        if (_forwardTangent.sqrMagnitude > 0.01f)
            transform.rotation = Quaternion.LookRotation(_forwardTangent.normalized, up);
        else
            transform.rotation = Quaternion.FromToRotation(Vector3.up, up);
    }

    private Vector3 GetWorldPosition()
    {
        Vector3 dir = IsPositionValid() ? _positionOnSphere.normalized : globeUp.normalized;
        return GetCenter() + dir * (GlobeRadius + heightOffset + _jumpOffset);
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        if (globeArena != null && globeArena.Radius < 0.1f)
            globeArena.SetRadius(0.1f);
    }
#endif
}
