using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Drifts a field of translucent bubbles up across a UI panel. Purely decorative, but it stops the
/// end-of-level overlays reading as a flat rectangle dropped on top of the game and ties them to the
/// underwater setting.
///
/// Bubbles are Image components using UITheme.Circle, driven on unscaled time so they keep moving even
/// if something has paused the game underneath.
/// </summary>
public class UIBubbles : MonoBehaviour
{
    private struct Bubble
    {
        public RectTransform rect;
        public float speed;      // fraction of panel height per second
        public float drift;      // horizontal sway amplitude, in fractions of panel width
        public float phase;
        public float size;
    }

    private Bubble[] _bubbles;
    private RectTransform _self;

    /// <summary>Fill this object with <paramref name="count"/> bubbles.</summary>
    public void Spawn(int count, Color color)
    {
        _self = GetComponent<RectTransform>();
        if (_self == null) _self = gameObject.AddComponent<RectTransform>();
        UITheme.Stretch(gameObject, Vector2.zero, Vector2.one);

        _bubbles = new Bubble[count];
        for (int i = 0; i < count; i++)
        {
            var go = new GameObject("Bubble" + i);
            go.transform.SetParent(transform, false);
            var img = go.AddComponent<Image>();
            img.sprite = UITheme.Circle;
            img.raycastTarget = false;

            float size = Random.Range(10f, 34f);
            // Bigger bubbles read as nearer, so make them a touch more visible.
            img.color = new Color(color.r, color.g, color.b, color.a * Mathf.Lerp(0.35f, 0.85f, size / 34f));

            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(Random.value, 0f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(size, size);

            _bubbles[i] = new Bubble
            {
                rect = rt,
                speed = Random.Range(0.06f, 0.20f),
                drift = Random.Range(0.004f, 0.020f),
                phase = Random.Range(0f, Mathf.PI * 2f),
                size = size,
            };
            // Stagger the starting heights so they are not all released at once.
            var anchor = rt.anchorMin;
            anchor.y = Random.value;
            rt.anchorMin = rt.anchorMax = anchor;
        }
    }

    private void Update()
    {
        if (_bubbles == null) return;
        float dt = Time.unscaledDeltaTime;

        for (int i = 0; i < _bubbles.Length; i++)
        {
            Bubble b = _bubbles[i];
            if (b.rect == null) continue;

            Vector2 anchor = b.rect.anchorMin;
            anchor.y += b.speed * dt;
            if (anchor.y > 1.08f)
            {
                anchor.y = -0.08f;                 // recycle from the bottom
                anchor.x = Random.value;
            }
            // Gentle sway, so they wobble upward rather than tracking straight lines.
            float sway = Mathf.Sin(Time.unscaledTime * 1.3f + b.phase) * b.drift;
            b.rect.anchorMin = b.rect.anchorMax = new Vector2(Mathf.Clamp01(anchor.x + sway), anchor.y);
            b.rect.anchoredPosition = Vector2.zero;
        }
    }
}
