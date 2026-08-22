using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// A gold arrow pinned to the edge of the screen, pointing the way to the boss.
///
/// <see cref="BossMarker"/> hovers over the boss itself, which only helps once you can already see it -
/// and on a globe the boss spends most of its time behind the horizon. This is the other half: whenever
/// the boss is off screen or round the curve, the arrow says which way to swim, so clearing a level is
/// navigation rather than wandering and hoping to bump into it.
/// </summary>
public class BossArrow : MonoBehaviour
{
    [Tooltip("Distance from the screen edge, as a fraction of the shorter screen dimension.")]
    [SerializeField] private float edgeMarginFraction = 0.07f;
    [Tooltip("Arrow size in canvas units (the canvas is authored at 1920x1080).")]
    [SerializeField] private float size = 64f;
    [Tooltip("How much the arrow pulses, as a fraction of its size, and how many pulses per second.")]
    [SerializeField] private float pulseAmount = 0.12f;
    [SerializeField] private float pulseSpeed = 1.6f;

    [Header("Proximity fade")]
    [Tooltip("How far the boss can be before the arrow stops showing at all, as a fraction of the way " +
        "around the globe (1 = the far side). Beyond this you are on your own - the arrow is for closing " +
        "the last stretch, not for walking you to the boss from anywhere on the planet.")]
    [Range(0f, 1f)]
    [SerializeField] private float fadeOutDistance = 0.55f;
    [Tooltip("Distance, in the same units, at or inside which the arrow is fully opaque.")]
    [Range(0f, 1f)]
    [SerializeField] private float fullStrengthDistance = 0.25f;
    [Tooltip("Alpha per second. Low enough that the arrow eases in rather than snapping on when the boss " +
        "drifts across the threshold.")]
    [SerializeField] private float fadeSpeed = 2.5f;

    private RectTransform _canvasRect;
    private RectTransform _rect;
    private Image _image;
    private Camera _camera;
    private GlobeArena _arena;
    private Fish _boss;
    private Shadow _shadow;
    private Color _baseColor;
    private Color _baseShadowColor;
    private float _alpha;

    /// <summary>
    /// Create the arrow under <paramref name="parent"/>, positioning itself against <paramref name="canvas"/>.
    /// It finds the boss itself, once one exists.
    /// </summary>
    public static BossArrow Attach(Canvas canvas, Transform parent)
    {
        if (canvas == null || parent == null) return null;

        var go = new GameObject("BossArrow");
        go.transform.SetParent(parent, false);
        var arrow = go.AddComponent<BossArrow>();
        arrow.Build(canvas);
        return arrow;
    }

    private void Build(Canvas canvas)
    {
        _canvasRect = canvas.GetComponent<RectTransform>();

        _rect = gameObject.AddComponent<RectTransform>();
        _rect.anchorMin = _rect.anchorMax = new Vector2(0.5f, 0.5f);
        _rect.pivot = new Vector2(0.5f, 0.5f);
        _rect.sizeDelta = new Vector2(size, size);

        _image = gameObject.AddComponent<Image>();
        _image.sprite = UITheme.Triangle;
        _image.color = UITheme.VictoryAccent;   // the same gold as the boss marker and the level banner
        _image.raycastTarget = false;

        _shadow = gameObject.AddComponent<Shadow>();
        _shadow.effectColor = new Color(0f, 0.05f, 0.1f, 0.7f);
        _shadow.effectDistance = new Vector2(0f, -4f);

        // Kept so the fade scales the authored alpha instead of overwriting it - the shadow is already
        // semi-transparent and would otherwise go solid the moment the arrow appeared.
        _baseColor = _image.color;
        _baseShadowColor = _shadow.effectColor;

        _alpha = 0f;
        _image.enabled = false;
    }

    private void LateUpdate()
    {
        // Everything is a fade now, including going away: the arrow eases out when you can see the boss
        // or when it drops out of range, rather than blinking off mid-glance.
        float target = ShouldShow(out Vector3 bossPosition) ? UpdatePose(bossPosition) : 0f;
        _alpha = Mathf.MoveTowards(_alpha, target, fadeSpeed * Time.deltaTime);
        ApplyAlpha();
    }

    private void ApplyAlpha()
    {
        bool visible = _alpha > 0.01f;
        _image.enabled = visible;
        if (!visible) return;

        _image.color = new Color(_baseColor.r, _baseColor.g, _baseColor.b, _baseColor.a * _alpha);
        if (_shadow != null)
            _shadow.effectColor = new Color(_baseShadowColor.r, _baseShadowColor.g, _baseShadowColor.b,
                _baseShadowColor.a * _alpha);
    }

    /// <summary>
    /// Aim the arrow at the boss and return the alpha it wants. Zero when the boss is plainly in view -
    /// the marker hovering over it does that job better than an arrow at the edge of the screen.
    /// </summary>
    private float UpdatePose(Vector3 bossPosition)
    {
        Vector3 screenPoint = _camera.WorldToScreenPoint(bossPosition);
        bool behindCamera = screenPoint.z <= 0f;
        if (behindCamera)
        {
            // Behind the camera the projection is mirrored through the centre, so flip it back before
            // taking a direction from it.
            screenPoint.x = Screen.width - screenPoint.x;
            screenPoint.y = Screen.height - screenPoint.y;
        }

        Vector2 centre = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
        Vector2 toBoss = new Vector2(screenPoint.x, screenPoint.y) - centre;

        bool onScreen = !behindCamera
            && screenPoint.x >= 0f && screenPoint.x <= Screen.width
            && screenPoint.y >= 0f && screenPoint.y <= Screen.height;

        if (onScreen && !BehindHorizon(bossPosition))
            return 0f;   // you can see the boss - the marker above it takes over from here

        if (toBoss.sqrMagnitude < 1f) toBoss = Vector2.up;   // dead centre: any direction will do

        // Slide along the direction to the boss until we hit the inset border of the screen. Scaling by
        // the smaller of the two axis ratios lands on whichever edge is reached first, corners included.
        float margin = Mathf.Min(Screen.width, Screen.height) * edgeMarginFraction;
        float halfWidth = Mathf.Max(1f, Screen.width * 0.5f - margin);
        float halfHeight = Mathf.Max(1f, Screen.height * 0.5f - margin);
        float t = Mathf.Min(halfWidth / Mathf.Max(Mathf.Abs(toBoss.x), 0.0001f),
                            halfHeight / Mathf.Max(Mathf.Abs(toBoss.y), 0.0001f));
        Vector2 edgePoint = centre + toBoss * t;

        RectTransformUtility.ScreenPointToLocalPointInRectangle(_canvasRect, edgePoint, null, out Vector2 local);
        _rect.anchoredPosition = local;

        // The sprite points up (+Y), so it needs the angle measured from up, not from right.
        float angle = Mathf.Atan2(toBoss.y, toBoss.x) * Mathf.Rad2Deg - 90f;
        _rect.localRotation = Quaternion.Euler(0f, 0f, angle);

        float pulse = 1f + Mathf.Sin(Time.unscaledTime * pulseSpeed * Mathf.PI * 2f) * pulseAmount;
        _rect.localScale = Vector3.one * pulse;

        return ProximityAlpha(bossPosition);
    }

    /// <summary>
    /// Fades in as the player closes on the boss. Distance is measured as the arc between the two along
    /// the surface - the only distance that means anything on a sphere, where the straight line between
    /// two fish can run through the planet - and normalised so that 0 is on top of the boss and 1 is the
    /// far side of the globe. Independent of globe radius, so retuning the arena does not retune this.
    /// </summary>
    private float ProximityAlpha(Vector3 bossPosition)
    {
        Transform player = PlayerFish.Current != null ? PlayerFish.Current.transform : null;
        if (player == null) return 1f;

        Vector3 centre = _arena != null ? _arena.GetCenter() : Vector3.zero;
        Vector3 toPlayer = (player.position - centre).normalized;
        Vector3 toBoss = (bossPosition - centre).normalized;
        if (toPlayer.sqrMagnitude < 0.001f || toBoss.sqrMagnitude < 0.001f) return 1f;

        float angle = Mathf.Acos(Mathf.Clamp(Vector3.Dot(toPlayer, toBoss), -1f, 1f));
        float distance = angle / Mathf.PI;

        // InverseLerp handles the reversed range: full strength when near, nothing past the fade-out.
        return Mathf.InverseLerp(fadeOutDistance, fullStrengthDistance, distance);
    }

    /// <summary>
    /// True when the boss is round the curve of the globe. A point on a sphere faces the camera only while
    /// its own surface normal still has the camera on the near side of it.
    /// </summary>
    private bool BehindHorizon(Vector3 bossPosition)
    {
        Vector3 centre = _arena != null ? _arena.GetCenter() : Vector3.zero;
        Vector3 outward = (bossPosition - centre).normalized;
        return Vector3.Dot(outward, _camera.transform.position - bossPosition) <= 0f;
    }

    /// <summary>Find the pieces we need, and decide whether an arrow makes sense at all right now.</summary>
    private bool ShouldShow(out Vector3 bossPosition)
    {
        bossPosition = Vector3.zero;

        // Only while the level is actually being played: not over the end-of-level cards, and not during
        // the opening shot, which is showing off the whole globe on purpose.
        if (GameManager.Instance == null || GameManager.Instance.IsGameOver) return false;
        if (PlayerFish.Current == null || !PlayerFish.Current.enabled) return false;

        if (_camera == null) _camera = Camera.main;
        if (_camera == null) return false;
        if (_arena == null) _arena = FindFirstObjectByType<GlobeArena>();

        if (_boss == null) _boss = FindBoss();
        if (_boss == null) return false;

        bossPosition = _boss.transform.position;
        return true;
    }

    private static Fish FindBoss()
    {
        var all = ActorRegistry.AllFish;
        for (int i = 0; i < all.Count; i++)
        {
            Fish f = all[i];
            if (f == null || f.IsPlayer) continue;
            if (GameManager.Instance.IsBoss(f)) return f;
        }
        return null;
    }
}
