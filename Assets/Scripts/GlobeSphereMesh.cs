using UnityEngine;

/// <summary>
/// Generates the globe's sphere mesh as a "spherified cube": six subdivided grids pushed out onto a
/// sphere.
///
/// Unity's built-in Sphere primitive is a UV sphere, which is the wrong shape for water. Its triangles
/// bunch up at the poles and stretch at the equator, its UVs pinch to a point at each pole, and it has a
/// seam where the longitude wraps. Any textured surface mapped through those UVs - foam, normals, ripples -
/// inherits all three faults.
///
/// A spherified cube has no pole singularity: every face is a regular grid, so triangle size and UV
/// density are near-uniform over the whole globe. Each face maps to the full 0-1 UV square, so a tiling
/// texture repeats the same way everywhere.
///
/// The mesh is radius 0.5 (diameter 1) to match Unity's primitive Sphere, because GlobeArena.UpdateVisualScale
/// sets localScale to radius * 2 and expects a unit-diameter mesh.
/// </summary>
public static class GlobeSphereMesh
{
    public const int DefaultSubdivisions = 32;

    private static Mesh _cached;
    private static int _cachedSubdivisions;

    /// <summary>Shared mesh for runtime use. Generated once and reused.</summary>
    public static Mesh Get(int subdivisions = DefaultSubdivisions)
    {
        if (_cached != null && _cachedSubdivisions == subdivisions) return _cached;
        _cached = Build(subdivisions);
        _cachedSubdivisions = subdivisions;
        return _cached;
    }

    /// <summary>Swap a GameObject's MeshFilter over to the globe sphere. Safe to call on a null or mesh-less object.</summary>
    public static void Apply(GameObject target, int subdivisions = DefaultSubdivisions)
    {
        if (target == null) return;
        var filter = target.GetComponent<MeshFilter>();
        if (filter == null) return;
        filter.sharedMesh = Get(subdivisions);
    }

    /// <summary>Build a fresh mesh. Callers that need a persistent asset (editor tooling) use this directly.</summary>
    public static Mesh Build(int subdivisions)
    {
        int n = Mathf.Clamp(subdivisions, 1, 128);
        int perFace = (n + 1) * (n + 1);

        var vertices = new Vector3[perFace * 6];
        var normals = new Vector3[perFace * 6];
        var uvs = new Vector2[perFace * 6];
        var triangles = new int[n * n * 6 * 6];

        // Each face is described by its outward axis and the two axes spanning it.
        Vector3[] faceNormal = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
        Vector3[] faceRight = { Vector3.back, Vector3.forward, Vector3.right, Vector3.right, Vector3.right, Vector3.left };
        Vector3[] faceUp = { Vector3.up, Vector3.up, Vector3.back, Vector3.forward, Vector3.up, Vector3.up };

        int vi = 0;
        int ti = 0;
        for (int face = 0; face < 6; face++)
        {
            int faceStart = vi;

            for (int y = 0; y <= n; y++)
            {
                for (int x = 0; x <= n; x++)
                {
                    float u = (float)x / n;
                    float v = (float)y / n;

                    // Point on the cube face, each axis in -1..1.
                    Vector3 onCube = faceNormal[face]
                        + faceRight[face] * (u * 2f - 1f)
                        + faceUp[face] * (v * 2f - 1f);

                    Vector3 dir = Spherify(onCube);
                    vertices[vi] = dir * 0.5f;
                    normals[vi] = dir;
                    uvs[vi] = new Vector2(u, v);
                    vi++;
                }
            }

            for (int y = 0; y < n; y++)
            {
                for (int x = 0; x < n; x++)
                {
                    int a = faceStart + y * (n + 1) + x;
                    int b = a + 1;
                    int c = a + (n + 1);
                    int d = c + 1;

                    triangles[ti++] = a; triangles[ti++] = c; triangles[ti++] = b;
                    triangles[ti++] = b; triangles[ti++] = c; triangles[ti++] = d;
                }
            }
        }

        // The six faces do not all wind the same way from a single formula, so rather than hand-tune each
        // one, flip any triangle whose normal points back at the globe centre.
        for (int i = 0; i < triangles.Length; i += 3)
        {
            Vector3 v0 = vertices[triangles[i]];
            Vector3 v1 = vertices[triangles[i + 1]];
            Vector3 v2 = vertices[triangles[i + 2]];
            if (Vector3.Dot(Vector3.Cross(v1 - v0, v2 - v0), v0) < 0f)
                (triangles[i + 1], triangles[i + 2]) = (triangles[i + 2], triangles[i + 1]);
        }

        var mesh = new Mesh { name = "GlobeSphere" };
        // 6 * 33 * 33 is over the 65535 limit at higher subdivisions, so index wide.
        mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        mesh.vertices = vertices;
        mesh.normals = normals;          // exact on a sphere: the normal is the direction itself
        mesh.uv = uvs;
        mesh.triangles = triangles;
        mesh.RecalculateTangents();      // the water's normal maps need them
        mesh.RecalculateBounds();
        return mesh;
    }

    /// <summary>
    /// Maps a point on a cube face onto the unit sphere. Plain normalisation works but bunches area up at
    /// the face centres; this spreads it evenly, which is the whole point of using a cube sphere.
    /// </summary>
    private static Vector3 Spherify(Vector3 p)
    {
        float x2 = p.x * p.x;
        float y2 = p.y * p.y;
        float z2 = p.z * p.z;
        return new Vector3(
            p.x * Mathf.Sqrt(Mathf.Max(0f, 1f - y2 * 0.5f - z2 * 0.5f + y2 * z2 / 3f)),
            p.y * Mathf.Sqrt(Mathf.Max(0f, 1f - z2 * 0.5f - x2 * 0.5f + z2 * x2 / 3f)),
            p.z * Mathf.Sqrt(Mathf.Max(0f, 1f - x2 * 0.5f - y2 * 0.5f + x2 * y2 / 3f)));
    }
}
