using UnityEngine;

/// <summary>
/// Defines the play arena: a sphere (globe) that fish swim on.
/// Assign this as the globe center for SphericalMovement and set radius.
/// </summary>
public class GlobeArena : MonoBehaviour
{
    /// <summary>
    /// Size of the play globe. Setup Scene, GameManager's runtime build and the authored scene all read
    /// this, so the world is one size everywhere instead of three that drift apart.
    /// </summary>
    public const float DefaultRadius = 60f;

    [SerializeField] private float radius = DefaultRadius;
    [Tooltip("Depth of ocean floor below water surface (world units).")]
    [SerializeField] private float oceanFloorDepth = 0.8f;
    [SerializeField] private bool showGizmo = true;
    [Tooltip("How far the atmosphere glow shell sits outside the water surface, as a multiple of radius.")]
    [SerializeField] private float atmosphereScale = 1.07f;

    public float Radius => radius;
    public void SetRadius(float r) { radius = Mathf.Max(0.1f, r); UpdateVisualScale(); }

    public Vector3 GetCenter() => transform.position;

    /// <summary>Scales the GlobeVisual (water) and OceanFloorVisual children to match the current radius.</summary>
    public void UpdateVisualScale()
    {
        Transform visual = transform.Find("GlobeVisual");
        if (visual != null)
            visual.localScale = Vector3.one * (radius * 2f);
        Transform floor = transform.Find("OceanFloorVisual");
        if (floor != null)
        {
            float floorRadius = Mathf.Max(0.1f, radius - oceanFloorDepth);
            floor.localScale = Vector3.one * (floorRadius * 2f);
        }
        Transform air = transform.Find(GlobeSceneBuilder.AtmosphereVisualName);
        if (air != null)
            air.localScale = Vector3.one * (radius * 2f * Mathf.Max(1.001f, atmosphereScale));
    }

    /// <summary>Projects a world position onto the globe surface. Returns position on surface.</summary>
    public Vector3 ProjectOntoSurface(Vector3 worldPosition)
    {
        Vector3 fromCenter = worldPosition - GetCenter();
        if (fromCenter.sqrMagnitude < 0.0001f)
            fromCenter = Vector3.forward;
        return GetCenter() + fromCenter.normalized * radius;
    }

    /// <summary>Returns a random point on the globe surface (uniform over sphere).</summary>
    public Vector3 RandomPointOnSurface()
    {
        Vector3 dir = Random.insideUnitSphere.normalized;
        return GetCenter() + dir * radius;
    }

    /// <summary>
    /// Returns a random surface point at least <paramref name="minArcDistance"/> of arc away from
    /// <paramref name="avoidPoint"/>. Rejection-samples; if the requirement can't be met (too large for this
    /// globe), returns the furthest candidate it found so the caller always gets a usable point.
    /// </summary>
    public Vector3 RandomPointOnSurfaceAwayFrom(Vector3 avoidPoint, float minArcDistance, int attempts = 30)
    {
        // Can't ask for more than half a great circle -- that's the antipode.
        float required = Mathf.Min(minArcDistance, Mathf.PI * radius * 0.9f);

        Vector3 best = Vector3.zero;
        float bestDistance = -1f;

        for (int i = 0; i < attempts; i++)
        {
            Vector3 candidate = RandomPointOnSurface();
            float distance = ArcDistance(candidate, avoidPoint);
            if (distance >= required) return candidate;
            if (distance > bestDistance)
            {
                bestDistance = distance;
                best = candidate;
            }
        }

        return best;
    }

    /// <summary>Distance along the surface (arc) between two points on the sphere, in world units.</summary>
    public float ArcDistance(Vector3 pointA, Vector3 pointB)
    {
        Vector3 a = (pointA - GetCenter()).normalized;
        Vector3 b = (pointB - GetCenter()).normalized;
        float angle = Mathf.Acos(Mathf.Clamp(Vector3.Dot(a, b), -1f, 1f));
        return angle * radius;
    }

    private void Start()
    {
        UpdateVisualScale();
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        UpdateVisualScale();
    }

    private void OnDrawGizmos()
    {
        if (!showGizmo) return;
        Gizmos.color = new Color(0.2f, 0.5f, 0.8f, 0.15f);
        Gizmos.DrawSphere(transform.position, radius);
        Gizmos.color = new Color(0.2f, 0.5f, 0.8f, 0.5f);
        Gizmos.DrawWireSphere(transform.position, radius);
    }
#endif
}
