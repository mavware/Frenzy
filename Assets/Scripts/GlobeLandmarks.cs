using UnityEngine;

/// <summary>
/// Adds visible landmarks on the globe surface so you can tell orientation (where the player is).
/// Attach to the same GameObject as GlobeArena (or a child). Landmarks are fixed in world space.
/// </summary>
[RequireComponent(typeof(GlobeArena))]
public class GlobeLandmarks : MonoBehaviour
{
    [Header("Landmarks")]
    [Tooltip("Directions from globe center (normalized). These define unique points on the sphere.")]
    [SerializeField] private Vector3[] landmarkDirections = new Vector3[]
    {
        new Vector3(0, 1, 0),   // north pole
        new Vector3(0, -1, 0),  // south pole
        new Vector3(1, 0, 0),   // equator
        new Vector3(-0.7f, 0.5f, 0.7f),
        new Vector3(0.6f, -0.3f, 0.7f),
        new Vector3(-0.5f, -0.5f, -0.7f)
    };

    [SerializeField] private float landmarkScale = 1.2f;
    [SerializeField] private bool createAtRuntime = true;

    private GlobeArena _arena;
    private bool _created;

    private void Awake()
    {
        _arena = GetComponent<GlobeArena>();
        if (_arena == null) _arena = GetComponentInParent<GlobeArena>();
        if (createAtRuntime && _arena != null)
            CreateLandmarks();
    }

    private void OnEnable()
    {
        if (createAtRuntime && _arena != null && !_created)
            CreateLandmarks();
    }

    public void CreateLandmarks()
    {
        if (_arena == null || _created) return;
        _created = true;

        float r = _arena.Radius;
        Vector3 center = _arena.GetCenter();
        GameObject parent = new GameObject("GlobeLandmarks");
        parent.transform.SetParent(transform);
        parent.transform.localPosition = Vector3.zero;

        Color[] colors = new Color[]
        {
            Color.red,
            Color.blue,
            Color.yellow,
            new Color(0.2f, 0.8f, 0.2f),
            new Color(1f, 0.5f, 0f),
            new Color(0.6f, 0.2f, 0.8f)
        };

        for (int i = 0; i < landmarkDirections.Length && i < colors.Length; i++)
        {
            Vector3 dir = landmarkDirections[i].normalized;
            if (dir.sqrMagnitude < 0.01f) continue;

            GameObject mark = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            mark.name = "Landmark_" + i;
            mark.transform.SetParent(parent.transform);
            mark.transform.position = center + dir * r;
            mark.transform.localScale = Vector3.one * landmarkScale * 2f;
            mark.transform.LookAt(center + dir * (r + 2f));
            var renderer = mark.GetComponent<Renderer>();
            if (renderer != null)
            {
                // Shader.Find comes back null in a player build for any shader nothing else references,
                // and Material(null) throws - so tint the primitive's own material in that case.
                Shader lit = Shader.Find("Universal Render Pipeline/Lit");
                if (lit != null)
                    renderer.material = new Material(lit) { color = colors[i] };
                else if (renderer.material != null)
                    renderer.material.color = colors[i];
            }
            Object.Destroy(mark.GetComponent<Collider>());
        }
    }
}
