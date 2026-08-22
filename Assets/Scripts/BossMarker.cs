using UnityEngine;

/// <summary>
/// A gold chevron that hovers over the boss so you can pick it out of a crowded globe. It bobs and spins
/// in place, always pointing down at the fish it belongs to.
///
/// It is a standalone object that follows the boss rather than a child of it, deliberately: the boss's
/// root is scaled by tier and re-oriented every frame by SphericalMovement, and a child would inherit
/// both - the marker would grow with the boss and roll with its heading instead of standing upright off
/// the surface. Following in world space keeps it the size and orientation we asked for.
/// </summary>
public class BossMarker : MonoBehaviour
{
    [Tooltip("Resting height above the boss, as a multiple of the boss's body radius.")]
    [SerializeField] private float heightAboveBoss = 2.2f;
    [Tooltip("Marker size as a multiple of the boss's body radius.")]
    [SerializeField] private float sizeFraction = 0.75f;
    [Tooltip("How far the marker bobs, as a multiple of its own size.")]
    [SerializeField] private float bobAmplitude = 0.35f;
    [Tooltip("Bobs per second.")]
    [SerializeField] private float bobSpeed = 1.4f;
    [Tooltip("Degrees per second the marker spins about its vertical axis.")]
    [SerializeField] private float spinSpeed = 70f;

    private Fish _boss;
    private GlobeArena _arena;
    private float _spin;

    /// <summary>Create a marker hovering over <paramref name="boss"/>. Returns null if there is no boss.</summary>
    public static BossMarker Attach(Fish boss)
    {
        if (boss == null) return null;

        var go = new GameObject("BossMarker");
        var marker = go.AddComponent<BossMarker>();
        marker.Bind(boss);
        return marker;
    }

    private void Bind(Fish boss)
    {
        _boss = boss;
        _arena = FindFirstObjectByType<GlobeArena>();
        BuildVisual();
        UpdatePose(0f);
    }

    /// <summary>Take the marker off screen - used when the boss dies and the camera moves in on it.</summary>
    public void Hide()
    {
        gameObject.SetActive(false);
    }

    private void BuildVisual()
    {
        var visual = new GameObject("Chevron");
        visual.transform.SetParent(transform, false);

        var filter = visual.AddComponent<MeshFilter>();
        filter.sharedMesh = BuildChevronMesh();

        var renderer = visual.AddComponent<MeshRenderer>();
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;

        // Unlit: a marker should read the same however the globe happens to be lit, and it is meant to
        // pop rather than sit in the scene.
        Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
        if (shader == null) shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader != null)
        {
            var mat = new Material(shader);
            mat.color = UITheme.VictoryAccent;   // the same gold the level banner uses
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", UITheme.VictoryAccent);
            renderer.material = mat;
        }
    }

    /// <summary>
    /// A square-based pyramid with the apex pointing down (-Y), so it reads as an arrow aimed at the boss.
    /// Built here rather than shipped as an asset - it is 5 vertices and saves a prefab to keep in sync.
    /// </summary>
    private static Mesh BuildChevronMesh()
    {
        var mesh = new Mesh { name = "BossMarkerChevron" };

        const float half = 0.5f;
        const float height = 1.0f;
        Vector3 apex = new Vector3(0f, -height * 0.5f, 0f);
        Vector3 a = new Vector3(-half, height * 0.5f, -half);
        Vector3 b = new Vector3(half, height * 0.5f, -half);
        Vector3 c = new Vector3(half, height * 0.5f, half);
        Vector3 d = new Vector3(-half, height * 0.5f, half);

        mesh.vertices = new[] { apex, a, b, c, d };

        int[] faces =
        {
            0, 2, 1,   // four faces running down to the apex
            0, 3, 2,
            0, 4, 3,
            0, 1, 4,
            1, 2, 3,   // the flat top
            1, 3, 4
        };

        // Emit each face both ways. The material is unlit, so a back face is indistinguishable from a
        // front one, and this removes any chance of the marker showing holes if a winding is inverted.
        var triangles = new int[faces.Length * 2];
        for (int i = 0; i < faces.Length; i += 3)
        {
            triangles[i * 2 + 0] = faces[i];
            triangles[i * 2 + 1] = faces[i + 1];
            triangles[i * 2 + 2] = faces[i + 2];
            triangles[i * 2 + 3] = faces[i];
            triangles[i * 2 + 4] = faces[i + 2];
            triangles[i * 2 + 5] = faces[i + 1];
        }
        mesh.triangles = triangles;
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    private void LateUpdate()
    {
        // The boss is gone (eaten, or the level reloaded) - the marker has nothing left to mark.
        if (_boss == null)
        {
            Destroy(gameObject);
            return;
        }

        UpdatePose(Time.deltaTime);
    }

    private void UpdatePose(float deltaTime)
    {
        Vector3 centre = _arena != null ? _arena.GetCenter() : Vector3.zero;
        Vector3 bossPos = _boss.transform.position;

        // "Up" on a globe is away from the centre, not world +Y.
        Vector3 radialUp = (bossPos - centre).normalized;
        if (radialUp.sqrMagnitude < 0.001f) radialUp = Vector3.up;

        float radius = Mathf.Max(_boss.BodyRadius, 0.01f);
        float size = radius * sizeFraction;
        float bob = Mathf.Sin(Time.time * bobSpeed * Mathf.PI * 2f) * size * bobAmplitude;

        transform.position = bossPos + radialUp * (radius * heightAboveBoss + bob);
        transform.localScale = Vector3.one * size;

        _spin += spinSpeed * deltaTime;
        transform.rotation = Quaternion.AngleAxis(_spin, radialUp) * Quaternion.FromToRotation(Vector3.up, radialUp);
    }
}
