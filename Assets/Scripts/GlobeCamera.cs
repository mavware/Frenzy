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
    [Tooltip("Degrees behind the player at the starting size. 0 = directly overhead.")]
    [SerializeField] private float offsetBehindDegrees = 5f;
    [Tooltip("Degrees behind the player once fully grown. Lower than the starting value swings the camera " +
        "overhead as the player grows, so a big fish sees more of the globe around it. Keep the gap small - " +
        "the effect reads best as a slight lean, and going near 0 flattens the view into pure top-down.")]
    [SerializeField] private float offsetBehindDegreesWhenLargest = 4f;
    [Tooltip("Fallback max size tier used to pace the swing when there is no GameManager.")]
    [SerializeField] private int fallbackMaxSizeTier = 5;
    [SerializeField] private float smoothSpeed = 5f;

    [Header("Fallback")]
    [SerializeField] private Vector3 fixedPosition = new Vector3(0, 20, 0);

    /// <summary>Tier the player started at, captured on the first frame so growth is measured from there.</summary>
    private int _startTier = -1;

    /// <summary>Default camera height from globe center: radius + 10. (e.g. radius 20 → 30, radius 30 → 40.)</summary>
    public static float HeightForRadius(float radius)
    {
        return radius + 12f;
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
        UpdatePose(Time.deltaTime);
    }

    /// <summary>
    /// Place and aim the camera for one step. Called every frame by LateUpdate; exposed so setup code and
    /// tests can drive it directly (pass a large deltaTime to snap rather than ease in).
    /// </summary>
    public void UpdatePose(float deltaTime)
    {
        Vector3 center = globeCenter != null ? globeCenter.position : Vector3.zero;

        Vector3 camPos;
        if (followTarget != null)
        {
            Vector3 targetOnSphere = (followTarget.position - center).normalized;
            Vector3 behindDir = targetOnSphere;

            var movement = followTarget.GetComponent<SphericalMovement>();
            var fish = followTarget.GetComponent<Fish>();

            // Swing overhead as the player grows: a bigger fish needs to see more of the globe around it,
            // and a shallow chase angle hides everything past its own body.
            float offsetDeg = offsetBehindDegrees;
            if (fish != null)
            {
                if (_startTier < 0) _startTier = fish.SizeTier;
                int maxTier = GameManager.Instance != null ? GameManager.Instance.MaxSizeTier : fallbackMaxSizeTier;
                float growth = maxTier > _startTier
                    ? Mathf.InverseLerp(_startTier, maxTier, fish.SizeTier)
                    : 0f;
                offsetDeg = Mathf.Lerp(offsetBehindDegrees, offsetBehindDegreesWhenLargest, growth);
            }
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

        transform.position = Vector3.Lerp(transform.position, camPos, Mathf.Clamp01(smoothSpeed * deltaTime));

        // Orient so we look at the target and the camera's bottom points at the globe center (up = radial outward)
        Vector3 toTarget = (followTarget != null ? followTarget.position : center) - transform.position;
        Vector3 radialUp = (transform.position - center).normalized;
        if (toTarget.sqrMagnitude > 0.001f)
        {
            Vector3 lookForward = toTarget.normalized;
            Vector3 up = radialUp;

            // Looking straight down, the radial axis is (anti)parallel to the view direction and no longer
            // defines an orientation - LookRotation would roll arbitrarily. Fall back to the player's
            // heading, which is tangent to the surface and so always perpendicular to a top-down view.
            if (Mathf.Abs(Vector3.Dot(lookForward, up)) > 0.99f)
            {
                var targetMovement = followTarget != null ? followTarget.GetComponent<SphericalMovement>() : null;
                if (targetMovement != null && targetMovement.ForwardTangent.sqrMagnitude > 0.01f)
                    up = targetMovement.ForwardTangent.normalized;
                else if (Mathf.Abs(Vector3.Dot(lookForward, Vector3.up)) > 0.99f)
                    up = Vector3.forward;
                else
                    up = Vector3.up;
            }

            transform.rotation = Quaternion.LookRotation(lookForward, up);
        }
        else
            transform.rotation = Quaternion.LookRotation(transform.forward, radialUp);
    }
}
