using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

/// <summary>
/// Simple runtime UI for score, game over, and victory. Creates Canvas and panels if not assigned.
/// </summary>
[RequireComponent(typeof(GameManager))]
public class GameUI : MonoBehaviour
{
    [Header("Optional - leave empty to create at runtime")]
    [SerializeField] private Text scoreText;
    [SerializeField] private GameObject gameOverPanel;
    [SerializeField] private GameObject victoryPanel;
    [SerializeField] private Button restartButton;
    [SerializeField] private Button quitButton;

    private GameManager gameManager;
    private Canvas canvas;

    public void RebuildUI()
    {
        gameOverPanel = null;
        victoryPanel = null;
        scoreText = null;
        BuildDefaultUI();
    }

    public void ShowLevelFade()
    {
        if (canvas == null) canvas = FindFirstObjectByType<Canvas>();
        if (canvas != null && gameManager != null)
            StartCoroutine(LevelFadeCoroutine());
    }

    /// <summary>
    /// Level title card: a banner punches in with an overshoot, holds, then fades while drifting upward.
    /// Purely decorative, so it never blocks raycasts or input.
    /// </summary>
    private IEnumerator LevelFadeCoroutine()
    {
        const float fadeIn = 0.45f, hold = 1.15f, fadeOut = 0.55f;
        int level = gameManager.CurrentLevel;

        GameObject root = new GameObject("LevelIntro");
        root.transform.SetParent(canvas.transform, false);
        UITheme.Stretch(root, Vector2.zero, Vector2.one);
        CanvasGroup group = root.AddComponent<CanvasGroup>();
        group.interactable = false;
        group.blocksRaycasts = false;
        group.alpha = 0f;

        // Banner sits on its own object so it can be scaled and drifted independently of the fade.
        GameObject banner = new GameObject("Banner");
        banner.transform.SetParent(root.transform, false);
        RectTransform bannerRt = banner.AddComponent<RectTransform>();
        bannerRt.anchorMin = new Vector2(0.5f, 0.5f);
        bannerRt.anchorMax = new Vector2(0.5f, 0.5f);
        bannerRt.sizeDelta = new Vector2(820f, 300f);
        bannerRt.anchoredPosition = Vector2.zero;

        UITheme.CreateImage(banner.transform, "Plate", UITheme.RoundedRect,
            new Color(UITheme.DeepWater.r, UITheme.DeepWater.g, UITheme.DeepWater.b, 0.86f),
            Vector2.zero, Vector2.one);
        // Rules top and bottom frame the number and give the card some structure.
        UITheme.CreateImage(banner.transform, "RuleTop", null, UITheme.VictoryAccent,
            new Vector2(0.10f, 0.735f), new Vector2(0.90f, 0.750f));
        UITheme.CreateImage(banner.transform, "RuleBottom", null, UITheme.VictoryAccent,
            new Vector2(0.10f, 0.115f), new Vector2(0.90f, 0.130f));

        // Spaced out by hand - Unity's legacy Text has no letter-spacing.
        UITheme.CreateText(banner.transform, "Kicker", "L E V E L", 40, UITheme.Foam,
            new Vector2(0.05f, 0.76f), new Vector2(0.95f, 0.98f), FontStyle.Bold);
        UITheme.CreateText(banner.transform, "Number", level.ToString(), 150, UITheme.VictoryAccent,
            new Vector2(0.05f, 0.16f), new Vector2(0.95f, 0.74f), FontStyle.Bold);

        // Punch in: alpha up while the banner overshoots slightly past full size and settles back.
        float t = 0f;
        while (t < fadeIn)
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01(t / fadeIn);
            group.alpha = k;
            const float overshoot = 1.7f;
            float back = 1f + (overshoot + 1f) * Mathf.Pow(k - 1f, 3f) + overshoot * Mathf.Pow(k - 1f, 2f);
            banner.transform.localScale = Vector3.one * Mathf.Lerp(0.72f, 1f, back);
            yield return null;
        }
        group.alpha = 1f;
        banner.transform.localScale = Vector3.one;

        yield return new WaitForSeconds(hold);

        t = 0f;
        while (t < fadeOut)
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01(t / fadeOut);
            group.alpha = 1f - k;
            bannerRt.anchoredPosition = new Vector2(0f, Mathf.Lerp(0f, 70f, k));
            banner.transform.localScale = Vector3.one * Mathf.Lerp(1f, 1.06f, k);
            yield return null;
        }
        Destroy(root);
    }

    private void Awake()
    {
        gameManager = GetComponent<GameManager>();
        if (gameOverPanel == null || victoryPanel == null)
            BuildDefaultUI();
        // Optional inspector-assigned button: a full reset to level 1. Dying uses RetryLevel instead,
        // wired on the Game Over panel below.
        if (restartButton != null) restartButton.onClick.AddListener(() => gameManager.Restart());
        if (quitButton != null) quitButton.onClick.AddListener(() => gameManager.Quit());
    }

    private void Update()
    {
        if (scoreText != null && gameManager != null && !gameManager.IsGameOver)
            scoreText.text = "Score: " + gameManager.Score + "  Level: " + gameManager.CurrentLevel;
    }

    private void BuildDefaultUI()
    {
        if (FindFirstObjectByType<EventSystem>() == null)
        {
            GameObject es = new GameObject("EventSystem");
            es.AddComponent<EventSystem>();
            es.AddComponent<StandaloneInputModule>();
        }

        canvas = FindFirstObjectByType<Canvas>();
        if (canvas == null)
        {
            GameObject go = new GameObject("GameCanvas");
            canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            CanvasScaler scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            go.AddComponent<GraphicRaycaster>();
        }

        if (gameOverPanel == null)
            gameOverPanel = CreatePanel("GameOver", UITheme.DefeatTint, UITheme.DefeatAccent,
                "EATEN", "Something bigger got there first.", "Retry Level", () => gameManager.RetryLevel());
        if (victoryPanel == null)
            victoryPanel = CreatePanel("Victory", UITheme.VictoryTint, UITheme.VictoryAccent,
                "LEVEL CLEAR", "You ate the biggest fish in the sea.", "Next Level", () => gameManager.NextLevel());
        if (scoreText == null)
            scoreText = CreateScoreText();

        gameManager.SetUIPanels(gameOverPanel, victoryPanel);
        gameOverPanel.SetActive(false);
        victoryPanel.SetActive(false);
    }

    /// <summary>
    /// Full-screen end-of-level overlay: dimmed underwater backdrop, drifting bubbles, and a rounded card
    /// carrying the headline, a line of flavour text and the action button. Styling lives in UITheme so the
    /// overworld screen matches.
    /// </summary>
    private GameObject CreatePanel(string name, Color tint, Color accent, string headline, string message,
        string buttonText, System.Action buttonAction)
    {
        GameObject panel = new GameObject(name + "Panel");
        panel.transform.SetParent(canvas.transform, false);
        UITheme.Stretch(panel, Vector2.zero, Vector2.one);
        // The panel itself catches clicks so the game underneath cannot be interacted with.
        Image blocker = panel.AddComponent<Image>();
        blocker.color = Color.clear;

        RectTransform card = UITheme.CreateCard(panel.transform, tint, accent);

        // Bubbles sit above the backdrop but behind the card, so they drift past rather than over the text.
        GameObject bubbles = new GameObject("Bubbles");
        bubbles.transform.SetParent(panel.transform, false);
        // Card children are Backdrop, Vignette, Card; slot the bubbles above the vignette so they are not
        // dimmed by it, but below the card so they never drift over the text.
        bubbles.transform.SetSiblingIndex(2);
        bubbles.AddComponent<UIBubbles>().Spawn(22, new Color(0.7f, 0.92f, 1f, 0.5f));

        UITheme.CreateText(card, "Headline", headline, 84, accent,
            new Vector2(0.05f, 0.62f), new Vector2(0.95f, 0.92f), FontStyle.Bold);
        UITheme.CreateText(card, "Message", message, 30, new Color(0.85f, 0.94f, 1f, 0.92f),
            new Vector2(0.10f, 0.40f), new Vector2(0.90f, 0.58f));
        UITheme.CreateButton(card, buttonText, accent,
            new Vector2(0.28f, 0.10f), new Vector2(0.72f, 0.28f), buttonAction);

        return panel;
    }

    private Text CreateScoreText()
    {
        GameObject pill = new GameObject("ScorePill");
        pill.transform.SetParent(canvas.transform, false);
        Image bg = pill.AddComponent<Image>();
        bg.sprite = UITheme.RoundedRect;
        bg.type = Image.Type.Sliced;
        bg.color = new Color(UITheme.DeepWater.r, UITheme.DeepWater.g, UITheme.DeepWater.b, 0.62f);
        bg.raycastTarget = false;

        RectTransform rt = pill.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0, 1);
        rt.anchorMax = new Vector2(0, 1);
        rt.pivot = new Vector2(0, 1);
        rt.anchoredPosition = new Vector2(24, -24);
        // Wide enough for the full "Score: nn  Level: n" string at this size; the old 200x40 clipped it.
        rt.sizeDelta = new Vector2(440, 68);

        Text t = UITheme.CreateText(pill.transform, "Label", "Score: 0", 38, UITheme.Foam,
            new Vector2(0.06f, 0f), new Vector2(0.98f, 1f), FontStyle.Bold);
        t.alignment = TextAnchor.MiddleLeft;
        return t;
    }
}
