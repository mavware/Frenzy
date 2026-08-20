using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Shared look for the game's runtime UI: an underwater palette, procedurally generated sprites, and
/// factory methods for the pieces the panels are built from.
///
/// Every sprite here is generated in code rather than imported, for the same reason the rest of the
/// hierarchy is built in code - the scene exists in two parallel forms (authored and rebuilt at runtime),
/// so anything that needs an asset reference wired in the inspector works in one and silently not the other.
/// </summary>
public static class UITheme
{
    // Deep water at the bottom of the screen, lighter towards the surface.
    public static readonly Color DeepWater = new Color(0.02f, 0.09f, 0.18f, 1f);
    public static readonly Color MidWater = new Color(0.05f, 0.20f, 0.34f, 1f);
    public static readonly Color Foam = new Color(0.86f, 0.96f, 1f, 1f);

    public static readonly Color VictoryTint = new Color(0.10f, 0.42f, 0.45f, 1f);
    public static readonly Color VictoryAccent = new Color(1f, 0.82f, 0.28f, 1f);   // gold, matches cleared markers
    // Defeat stays in the water palette rather than going purple/red: a colder, deeper blue than the
    // victory card, with pale ice for the type. Reads as "you sank" instead of as an error dialog.
    public static readonly Color DefeatTint = new Color(0.07f, 0.17f, 0.26f, 1f);
    public static readonly Color DefeatAccent = new Color(0.62f, 0.86f, 0.97f, 1f);

    private static Font _font;
    public static Font Font => _font != null
        ? _font
        : (_font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"));

    private static Sprite _roundedSprite;
    private static Sprite _circleSprite;
    private static Sprite _vignetteSprite;

    /// <summary>Rounded rectangle, sliced so it can stretch to any size without distorting the corners.</summary>
    public static Sprite RoundedRect => _roundedSprite != null ? _roundedSprite : (_roundedSprite = BuildRoundedRect(64, 18));

    /// <summary>Soft-edged circle, used for bubbles and the button glow.</summary>
    public static Sprite Circle => _circleSprite != null ? _circleSprite : (_circleSprite = BuildCircle(64));

    /// <summary>Radial darkening used behind a panel so the card reads against a busy scene.</summary>
    public static Sprite Vignette => _vignetteSprite != null ? _vignetteSprite : (_vignetteSprite = BuildVignette(128));

    private static Sprite BuildRoundedRect(int size, int radius)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            // Distance outside the rounded rect, anti-aliased over one pixel.
            float dx = Mathf.Max(radius - x, x - (size - 1 - radius), 0f);
            float dy = Mathf.Max(radius - y, y - (size - 1 - radius), 0f);
            float dist = Mathf.Sqrt(dx * dx + dy * dy);
            float a = Mathf.Clamp01(radius - dist + 0.5f);
            tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
        }
        tex.Apply();
        // Border wide enough that the 9-slice keeps the corner curvature at any panel size.
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0,
            SpriteMeshType.FullRect, new Vector4(radius + 2, radius + 2, radius + 2, radius + 2));
    }

    private static Sprite BuildCircle(int size)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
        float r = size * 0.5f;
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(r, r));
            tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(r - d)));
        }
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
    }

    private static Sprite BuildVignette(int size)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
        float r = size * 0.5f;
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(r, r)) / r;
            // Clear-ish in the middle, dark at the edges - like light falling off underwater.
            float a = Mathf.SmoothStep(0.35f, 0.98f, d);
            tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
        }
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
    }

    public static RectTransform Stretch(GameObject go, Vector2 anchorMin, Vector2 anchorMax)
    {
        RectTransform rt = go.GetComponent<RectTransform>();
        if (rt == null) rt = go.AddComponent<RectTransform>();
        rt.anchorMin = anchorMin;
        rt.anchorMax = anchorMax;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
        return rt;
    }

    public static GameObject CreateImage(Transform parent, string name, Sprite sprite, Color color,
        Vector2 anchorMin, Vector2 anchorMax)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var img = go.AddComponent<Image>();
        img.sprite = sprite;
        img.color = color;
        if (sprite != null && sprite.border != Vector4.zero) img.type = Image.Type.Sliced;
        img.raycastTarget = false;
        Stretch(go, anchorMin, anchorMax);
        return go;
    }

    public static Text CreateText(Transform parent, string name, string message, int size, Color color,
        Vector2 anchorMin, Vector2 anchorMax, FontStyle style = FontStyle.Normal, bool shadow = true)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var text = go.AddComponent<Text>();
        text.text = message;
        text.font = Font;
        text.fontSize = size;
        text.fontStyle = style;
        text.color = color;
        text.alignment = TextAnchor.MiddleCenter;
        text.horizontalOverflow = HorizontalWrapMode.Wrap;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        text.raycastTarget = false;
        Stretch(go, anchorMin, anchorMax);

        if (shadow)
        {
            var sh = go.AddComponent<Shadow>();
            sh.effectColor = new Color(0f, 0.05f, 0.1f, 0.75f);
            sh.effectDistance = new Vector2(2f, -3f);
        }
        return text;
    }

    /// <summary>Rounded, accented button with hover and press states and a drop shadow.</summary>
    public static Button CreateButton(Transform parent, string label, Color accent,
        Vector2 anchorMin, Vector2 anchorMax, System.Action onClick)
    {
        var go = new GameObject("Button");
        go.transform.SetParent(parent, false);
        var img = go.AddComponent<Image>();
        img.sprite = RoundedRect;
        img.type = Image.Type.Sliced;
        img.color = accent;
        Stretch(go, anchorMin, anchorMax);

        var shadow = go.AddComponent<Shadow>();
        shadow.effectColor = new Color(0f, 0.05f, 0.1f, 0.55f);
        shadow.effectDistance = new Vector2(0f, -5f);

        var btn = go.AddComponent<Button>();
        btn.targetGraphic = img;
        var colors = btn.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(1.15f, 1.15f, 1.15f, 1f);
        colors.pressedColor = new Color(0.8f, 0.8f, 0.8f, 1f);
        colors.selectedColor = Color.white;
        colors.fadeDuration = 0.08f;
        btn.colors = colors;

        // Dark text on a bright accent reads better than white-on-yellow.
        CreateText(go.transform, "Label", label, 30, new Color(0.05f, 0.12f, 0.18f),
            Vector2.zero, Vector2.one, FontStyle.Bold, shadow: false);

        btn.onClick.AddListener(() => onClick());
        return btn;
    }

    /// <summary>
    /// Full-screen backdrop plus a centred card. Returns the card, which callers fill with content.
    /// </summary>
    public static RectTransform CreateCard(Transform parent, Color tint, Color accent)
    {
        // Backdrop: flat wash, then a vignette on top so the middle stays readable.
        CreateImage(parent, "Backdrop", null, new Color(DeepWater.r, DeepWater.g, DeepWater.b, 0.72f),
            Vector2.zero, Vector2.one);
        CreateImage(parent, "Vignette", Vignette, new Color(0f, 0.02f, 0.05f, 0.85f),
            Vector2.zero, Vector2.one);

        var card = new GameObject("Card");
        card.transform.SetParent(parent, false);
        var cardImg = card.AddComponent<Image>();
        cardImg.sprite = RoundedRect;
        cardImg.type = Image.Type.Sliced;
        cardImg.color = tint;
        var rt = card.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(900f, 520f);
        rt.anchoredPosition = Vector2.zero;

        var cardShadow = card.AddComponent<Shadow>();
        cardShadow.effectColor = new Color(0f, 0.03f, 0.06f, 0.6f);
        cardShadow.effectDistance = new Vector2(0f, -10f);

        // Accent rule under the title, and a lighter inner panel to give the card some depth.
        CreateImage(card.transform, "InnerGlow", RoundedRect, new Color(1f, 1f, 1f, 0.06f),
            new Vector2(0.03f, 0.04f), new Vector2(0.97f, 0.96f));
        CreateImage(card.transform, "AccentRule", null, accent,
            new Vector2(0.18f, 0.605f), new Vector2(0.82f, 0.615f));

        return rt;
    }
}
