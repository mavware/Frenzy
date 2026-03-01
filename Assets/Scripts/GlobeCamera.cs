using UnityEngine;

/// <summary>
/// Top-down style camera that looks at the globe and optionally follows the player.
/// Keeps the globe in view; can orbit or lock to follow target.
/// </summary>
public class GlobeCamera : MonoBehaviour
{
    [Header("Target")]
    [SerializeField] private Transform followTarget;
    [SerializeField] private Transform globeCenter;
    [SerializeField] private GlobeArena globeArena;

    [Header("Position")]
    [Tooltip("Base distance from globe center to camera.")]
    [SerializeField] private float heightAboveGlobe = 25f;
    [Tooltip("Extra distance per unit of player scale (camera pulls back as player grows).")]
    [SerializeField] private float distancePerPlayerScale = 2f;
    [Tooltip("Base degrees behind the player. Increases with player size.")]
    [SerializeField] private float offsetBehindDegrees = 25f;
    [Tooltip("Extra degrees behind per unit of player scale (wider view when bigger).")]
    [SerializeField] private float extraOffsetPerPlayerScale = 4f;
    [SerializeField] private float smoothSpeed = 5f;

    [Header("Fallback")]
    [SerializeField] private Vector3 fixedPosition = new Vector3(0, 20, 0);

    /// <summary>Default camera height from globe center: radius + 10, capped at 50. (e.g. radius 20 → 30, radius 30 → 40.)</summary>
    public static float HeightForRadius(float radius)
    {
        return Mathf.Min(radius + 10f, 50f);
    }

    public void SetTargets(Transform follow, Transform globe, float height)
    {
        followTarget = follow;
        globeCenter = globe;
        heightAboveGlobe = height;
    }

    /// <summary>Set only the base distance from globe center (e.g. when globe size changes).</summary>
    public void SetHeight(float height)
    {
        heightAboveGlobe = height;
    }

    private void Awake()
    {
        if (globeArena != null) globeCenter = globeArena.transform;
        if (globeCenter == null && followTarget != null)
            globeCenter = followTarget.parent;
    }

    private void LateUpdate()
    {
        Vector3 center = globeCenter != null ? globeCenter.position : Vector3.zero;

        Vector3 camPos;
        if (followTarget != null)
        {
            Vector3 targetOnSphere = (followTarget.position - center).normalized;
            Vector3 behindDir = targetOnSphere;

            var movement = followTarget.GetComponent<SphericalMovement>();
            var fish = followTarget.GetComponent<Fish>();
            float offsetDeg = offsetBehindDegrees;
            if (fish != null)
                offsetDeg += fish.CurrentScale * extraOffsetPerPlayerScale;
            offsetDeg = Mathf.Clamp(offsetDeg, 0f, 89f);

            if (movement != null && movement.ForwardTangent.sqrMagnitude > 0.01f)
            {
                // Position camera behind the player: move from player position backward along the surface
                Vector3 forward = movement.ForwardTangent.normalized;
                float offsetRad = offsetDeg * Mathf.Deg2Rad;
                behindDir = (targetOnSphere * Mathf.Cos(offsetRad) - forward * Mathf.Sin(offsetRad)).normalized;
            }

            float cameraDistance = heightAboveGlobe;
            if (fish != null)
                cameraDistance += fish.CurrentScale * distancePerPlayerScale;
            camPos = center + behindDir * cameraDistance;
        }
        else
        {
            camPos = center + Vector3.up * heightAboveGlobe;
        }

        transform.position = Vector3.Lerp(transform.position, camPos, smoothSpeed * Time.deltaTime);

        // Orient so we look at the target and the camera's bottom points at the globe center (up = radial outward)
        Vector3 toTarget = (followTarget != null ? followTarget.position : center) - transform.position;
        Vector3 radialUp = (transform.position - center).normalized;
        if (toTarget.sqrMagnitude > 0.001f)
        {
            Vector3 lookForward = toTarget.normalized;
            if (Vector3.Dot(lookForward, radialUp) < 0.999f) // not parallel
                transform.rotation = Quaternion.LookRotation(lookForward, radialUp);
            else
                transform.rotation = Quaternion.LookRotation(lookForward, Vector3.up);
        }
        else
            transform.rotation = Quaternion.LookRotation(transform.forward, radialUp);
    }
}
