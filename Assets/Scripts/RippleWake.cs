using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The wake a swimming fish leaves on the water: a line of expanding foam rings shed along its path.
///
/// Each ring is one small quad laid flat on the globe, drawn by <c>Frenzy World/Ripple Wake</c> - the
/// Eldvmo pack's ring maths ported to URP (see the shader for what could and could not be reused). Rings
/// are shed along the centreline rather than in pairs: an expanding circle dropped repeatedly along a
/// path produces a V-shaped envelope on its own, which is what a real wake is, so the shape comes out of
/// the physics instead of being faked with two offset trails.
///
/// The quads are pooled and reused. A ring needs no per-frame work once placed - the shader derives its
/// whole animation from <c>_StartTime</c> - so the only cost per frame is reclaiming expired ones.
/// </summary>
[RequireComponent(typeof(SphericalMovement))]
public class RippleWake : MonoBehaviour
{
    [Tooltip("Below this speed nothing is shed - a drifting fish leaves no wake.")]
    [SerializeField] private float minSpeed = 0.6f;

    private static Mesh _quadMesh;

    private SphericalMovement _movement;
    private Fish _fish;
    private WaterFXConfig _config;
    private Transform _pool;
    private readonly List<Ripple> _ripples = new List<Ripple>();
    private Vector3 _lastPosition;
    private bool _hasLast;
    private float _nextShed;

    private class Ripple
    {
        public Transform transform;
        public MeshRenderer renderer;
        public Material material;
        public float expiresAt;
    }

    private void Awake()
    {
        _movement = GetComponent<SphericalMovement>();
        _fish = GetComponent<Fish>();
        _config = WaterFX.Config;
    }

    private void OnEnable()
    {
        // Forget where we were: re-enabling after the overworld or the boss cinematic would otherwise
        // measure one enormous frame of travel and shed a burst of rings.
        _hasLast = false;
    }

    private void OnDisable()
    {
        // The rings are pooled under a detached root, so disabling this component would leave the last
        // few sitting on the water. Retire them now rather than letting them finish.
        HideAll();
    }

    private void HideAll()
    {
        for (int i = 0; i < _ripples.Count; i++)
            if (_ripples[i].renderer != null) _ripples[i].renderer.enabled = false;
    }

    private void OnDestroy()
    {
        if (_pool != null) Destroy(_pool.gameObject);
        foreach (Ripple r in _ripples)
            if (r.material != null) Destroy(r.material);
    }

    private void LateUpdate()
    {
        // After movement has run, so the travel measured is this frame's actual movement.
        Reclaim();

        if (_config == null || !_config.wakeEnabled || _config.rippleWakeMaterial == null)
        {
            // Checked every frame rather than once in Awake, so the toggle takes effect live while the
            // game is running - which is how the rest of WaterFXConfig is tuned.
            HideAll();
            return;
        }

        Vector3 position = transform.position;
        if (!_hasLast)
        {
            _lastPosition = position;
            _hasLast = true;
            return;
        }

        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        // Airborne: a fish mid-jump is not touching the water, so it disturbs none. Checked against the
        // jump offset rather than PlayerFish's own airborne test, so anything that leaves the surface
        // stops leaving a wake without RippleWake needing to know what it is.
        bool airborne = _movement.JumpOffset > 0.01f;

        Vector3 travel = position - _lastPosition;
        _lastPosition = position;
        if (airborne || travel.magnitude / dt < minSpeed) return;

        if (Time.time < _nextShed) return;
        _nextShed = Time.time + Mathf.Max(0.02f, _config.wakeInterval);

        Shed();
    }

    private void Shed()
    {
        float bodyRadius = _fish != null ? Mathf.Max(0.05f, _fish.BodyRadius) : 1f;
        Vector3 up = _movement.PositionOnSphere;
        Vector3 forward = _movement.ForwardTangent;
        if (forward.sqrMagnitude < 1e-6f) return;

        // On the water surface itself, not at the fish - the fish rides at its own height offset, and a
        // ring floating above or sunk below the water reads as a decal rather than as disturbed water.
        Vector3 centre = _movement.GetCenter()
            + up * (_movement.GlobeRadius + _config.wakeLift)
            - forward * (bodyRadius * _config.wakeBehind);
        // Re-seat onto the sphere: stepping back along the tangent leaves the surface slightly.
        centre = _movement.GetCenter()
            + (centre - _movement.GetCenter()).normalized * (_movement.GlobeRadius + _config.wakeLift);

        Ripple r = Take();
        if (r == null) return;

        r.transform.position = centre;
        // The quad's normal is +Z, so pointing +Z along the surface normal lays it flat on the water.
        r.transform.rotation = Quaternion.LookRotation(up, forward);
        r.transform.localScale = Vector3.one * (bodyRadius * _config.wakeSize);

        // timeSinceLevelLoad, NOT Time.time: the shader ages a ripple against _Time.y, which Unity
        // resets on every scene load, while Time.time keeps counting for the whole session. This game
        // reloads the scene on every level change, so from level two onward the two clocks diverge by
        // however long the run has lasted - every ripple would compute a negative age and be discarded,
        // and the wake would simply stop existing after the first level.
        r.material.SetFloat("_StartTime", Time.timeSinceLevelLoad);
        r.material.SetFloat("_LifeTime", _config.wakeLife);
        r.material.SetFloat("_RingWidth", _config.wakeRingWidth);
        r.material.SetFloat("_Softness", _config.wakeSoftness);
        r.material.SetFloat("_MinRadius", _config.wakeMinRadius);
        r.material.SetFloat("_Trailing", _config.wakeTrailingRing);
        r.material.SetColor("_Color", WakeColour());
        r.renderer.enabled = true;
        r.expiresAt = Time.time + _config.wakeLife;
    }

    /// <summary>
    /// Foam, tinted by the world so churn reads as <i>this</i> water. Matches how the old procedural
    /// system was tinted, and is the reason the wake stays visible on fifteen differently coloured seas.
    /// </summary>
    private Color WakeColour()
    {
        WorldTheme theme = WorldThemes.Current;
        Color c = theme != null ? theme.surfaceFoam : Color.white;
        // The theme's foam is HDR on several worlds - world one's is (2.09, 1.14, 1.65) - so normalise by
        // the peak channel to get the hue at a usable intensity. That alone comes out far more saturated
        // than the foam looks on the globe, where the brightness washes it towards white, so pull it most
        // of the way back to white: the wake should read as disturbed water tinted by this sea, not as
        // coloured dye poured into it.
        float peak = Mathf.Max(c.r, Mathf.Max(c.g, c.b));
        if (peak > 1f) c = new Color(c.r / peak, c.g / peak, c.b / peak, c.a);
        c = Color.Lerp(c, Color.white, _config.wakeWhiteness);
        c.a = _config.wakeOpacity;
        return c;
    }

    private void Reclaim()
    {
        for (int i = 0; i < _ripples.Count; i++)
            if (_ripples[i].renderer != null && _ripples[i].renderer.enabled
                && Time.time >= _ripples[i].expiresAt)
                _ripples[i].renderer.enabled = false;
    }

    private Ripple Take()
    {
        for (int i = 0; i < _ripples.Count; i++)
            if (_ripples[i].renderer != null && !_ripples[i].renderer.enabled) return _ripples[i];

        if (_ripples.Count >= Mathf.Max(4, _config.wakePoolSize)) return null;

        if (_pool == null)
        {
            // Detached from the fish: the rings stay where they were shed, and parenting them to a moving,
            // tier-scaled transform would drag and resize them.
            _pool = new GameObject("WakeRipples").transform;
        }

        var go = new GameObject("Ripple");
        go.transform.SetParent(_pool);
        var filter = go.AddComponent<MeshFilter>();
        filter.sharedMesh = QuadMesh();
        var mr = go.AddComponent<MeshRenderer>();
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = false;
        mr.enabled = false;

        // One material per ring: _StartTime differs per ring, and a shared material would restart every
        // ring in the wake on each shed.
        var mat = new Material(_config.rippleWakeMaterial);
        // The asset carries an inspector preview age; a live ripple must always animate from _StartTime.
        mat.SetFloat("_AgeOverride", -1f);
        mr.sharedMaterial = mat;

        var r = new Ripple { transform = go.transform, renderer = mr, material = mat };
        _ripples.Add(r);
        return r;
    }

    /// <summary>
    /// A unit quad in the XY plane, normal +Z. Built in code rather than taken from CreatePrimitive,
    /// which would attach a MeshCollider - this game has no colliders anywhere on purpose.
    /// </summary>
    private static Mesh QuadMesh()
    {
        if (_quadMesh != null) return _quadMesh;
        _quadMesh = new Mesh { name = "WakeQuad" };
        _quadMesh.vertices = new[]
        {
            new Vector3(-0.5f, -0.5f, 0f), new Vector3(0.5f, -0.5f, 0f),
            new Vector3(-0.5f,  0.5f, 0f), new Vector3(0.5f,  0.5f, 0f),
        };
        _quadMesh.uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f) };
        _quadMesh.triangles = new[] { 0, 2, 1, 2, 3, 1 };
        _quadMesh.RecalculateNormals();
        _quadMesh.RecalculateBounds();
        return _quadMesh;
    }
}
