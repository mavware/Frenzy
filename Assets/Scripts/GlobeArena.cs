using UnityEngine;

/// <summary>
/// Defines the play arena: a sphere (globe) that fish swim on.
/// Assign this as the globe center for SphericalMovement and set radius.
/// </summary>
public class GlobeArena : MonoBehaviour
{
    [SerializeField] private float radius = 10f;
    [Tooltip("Depth of ocean floor below water surface (world units).")]
    [SerializeField] private float oceanFloorDepth = 0.8f;
    [SerializeField] private bool showGizmo = true;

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
