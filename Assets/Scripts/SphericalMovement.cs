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

    /// <summary>Move using spherical coordinates (theta, phi). Stable everywhere - no pole singularities. northSouth: +1 = north (W), -1 = south (S). eastWest: +1 = east (D), -1 = west (A).</summary>
    public void MoveInSphericalCoordinates(float northSouth, float eastWest, float speed)
    {
        RecoverPosition();
        RefreshGlobeIfNeeded();
        if (GlobeRadius < 0.1f) return;

        Vector3 p = _positionOnSphere.normalized;
        float y = Mathf.Clamp(p.y, -1f, 1f);
        float theta = Mathf.Acos(y);
        float phi = Mathf.Atan2(p.z, p.x);

        const float poleEpsilon = 0.02f;
        float dTheta = (-northSouth) * speed * Time.deltaTime / EffectiveRadius;
        float sinTheta = Mathf.Sin(theta);
        float dPhi = Mathf.Abs(sinTheta) < poleEpsilon ? 0f : (eastWest * speed * Time.deltaTime / (EffectiveRadius * sinTheta));

        theta = Mathf.Clamp(theta + dTheta, poleEpsilon, Mathf.PI - poleEpsilon);
        phi += dPhi;

        float st = Mathf.Sin(theta);
        _positionOnSphere = new Vector3(st * Mathf.Cos(phi), Mathf.Cos(theta), st * Mathf.Sin(phi)).normalized;
        _forwardTangent = Vector3.ProjectOnPlane(new Vector3(st * Mathf.Cos(phi + 0.01f), Mathf.Cos(theta), st * Mathf.Sin(phi + 0.01f)) - _positionOnSphere, _positionOnSphere).normalized;
        if (_forwardTangent.sqrMagnitude < 0.01f)
            EnsureForwardTangentValid(_positionOnSphere);
        SnapToSphere();
    }

    /// <summary>Move in a world-space tangent direction. Updates via spherical (theta,phi) so position never corrupts or snaps to pole.</summary>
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

        float y = Mathf.Clamp(up.y, -1f, 1f);
        float theta = Mathf.Acos(y);
        float phi = Mathf.Atan2(up.z, up.x);

        const float poleEpsilon = 0.02f;
        float st = Mathf.Max(Mathf.Sin(theta), 0.02f);
        float a = Mathf.Cos(theta) * (tangent.x * Mathf.Cos(phi) + tangent.z * Mathf.Sin(phi)) - tangent.y * Mathf.Sin(theta);
        float b = -tangent.x * Mathf.Sin(phi) + tangent.z * Mathf.Cos(phi);
        bool nearNorthPole = theta <= poleEpsilon * 2f;
        bool nearSouthPole = theta >= Mathf.PI - poleEpsilon * 2f;
        if (nearNorthPole || nearSouthPole)
        {
            // Only fix b (phi component) when it's degenerate; keep a so we can move off the pole.
            float txzSq = tangent.x * tangent.x + tangent.z * tangent.z;
            if (txzSq < 0.0001f)
                b = 1f;
            else if (Mathf.Abs(b) < 0.01f)
            {
                float tangentAngle = Mathf.Atan2(tangent.z, tangent.x);
                float phiDeg = phi * Mathf.Rad2Deg;
                float tangentDeg = tangentAngle * Mathf.Rad2Deg;
                float diff = Mathf.DeltaAngle(phiDeg, tangentDeg) * Mathf.Deg2Rad;
                b = diff > 0f ? 1f : (diff < 0f ? -1f : 1f);
            }
        }
        float dt = speed * Time.deltaTime / EffectiveRadius;
        theta += a * dt;
        phi += (b / st) * dt;

        theta = Mathf.Clamp(theta, poleEpsilon, Mathf.PI - poleEpsilon);
        float sinT = Mathf.Sin(theta);
        Vector3 newPos = new Vector3(sinT * Mathf.Cos(phi), Mathf.Cos(theta), sinT * Mathf.Sin(phi));
        if (float.IsNaN(newPos.x) || newPos.sqrMagnitude < 0.5f) return;
        _positionOnSphere = newPos.normalized;
        _forwardTangent = Vector3.ProjectOnPlane(tangent, _positionOnSphere).normalized;
        if (_forwardTangent.sqrMagnitude < 0.01f)
            EnsureForwardTangentValid(_positionOnSphere);
        SnapToSphere();
    }

    /// <summary>Move in tangent plane: x = strafe (right), y = forward. Uses persistent forward so poles don't trap the player.</summary>
    public void MoveTangent(float strafe, float forward, float speed)
    {
        Vector3 up = _positionOnSphere;
        EnsureForwardTangentValid(up);

        // Build basis from our persistent forward: right = perpendicular to forward in tangent plane.
        Vector3 right = Vector3.Cross(up, _forwardTangent);
        if (right.sqrMagnitude < 0.0001f)
            right = Vector3.Cross(globeUp, up);
        if (right.sqrMagnitude < 0.0001f)
            right = Vector3.Cross(up, Vector3.forward);
        right = right.normalized;

        Vector3 tangentVelocity = (right * strafe + _forwardTangent * forward).normalized * speed;
        _positionOnSphere = (_positionOnSphere + tangentVelocity * Time.deltaTime / EffectiveRadius).normalized;
        // Keep forward in tangent plane and update to movement direction when moving
        if (tangentVelocity.sqrMagnitude > 0.0001f)
            _forwardTangent = Vector3.ProjectOnPlane(tangentVelocity, _positionOnSphere).normalized;
        EnsureForwardTangentValid(_positionOnSphere);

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
