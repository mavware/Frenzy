using System.Collections;
using System.Collections.Generic;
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

    // HUD pieces built alongside the score line.
    private Text tierText;
    private Text bossText;
    private Text mutedText;
    private readonly List<Text> goalLines = new List<Text>();
    private GameObject goalStrip;
    private RectTransform pipsRow;
    private readonly List<Image> pips = new List<Image>();
    private PlayerFish player;
    private GameObject uiRoot;

    /// <summary>Everything this component builds hangs off one object under the canvas, by this name.</summary>
    private const string UIRootName = "GameUIRoot";

    public void RebuildUI()
    {
        // GameManager calls this on every scene load, the first one included - where our own Awake built
        // the UI a moment earlier. Rebuilding then means discarding a whole canvas of objects to make an
        // identical one, so only do the work when something is actually missing: a level change destroys
        // the scene canvas and takes the UI with it, and OnPlayerDied calls in here to repair a panel that
        // has gone. Destroyed objects report as null, so this reads the real state, not the last one.
        if (uiRoot != null && gameOverPanel != null && victoryPanel != null && scoreText != null)
        {
            // GameManager clears its own panel references just before calling in here and expects the
            // rebuild to hand them back, so re-wire them even when there is nothing to rebuild - otherwise
            // it would have no panel to show when the player dies.
            gameManager.SetUIPanels(gameOverPanel, victoryPanel);
            return;
        }

        gameOverPanel = null;
        victoryPanel = null;
        scoreText = null;
        tierText = null;
        bossText = null;
        mutedText = null;
        goalStrip = null;
        goalLines.Clear();
        pipsRow = null;
        pips.Clear();
        player = null;
        uiRoot = null;
        BuildDefaultUI();
    }

    public void ShowLevelFade()
    {
        if (canvas == null) canvas = UITheme.FindSceneCanvas();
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
        if (gameManager == null || gameManager.IsGameOver) return;

        if (mutedText != null)
            mutedText.enabled = SoundManager.IsMuted;

        if (scoreText != null)
            scoreText.text = "Level " + gameManager.CurrentLevel + "   Score " + gameManager.Score;

        if (player == null) player = PlayerFish.Current;
        UpdateTierReadout();
        UpdateGrowthPips();
        UpdateGoals();
    }

    /// <summary>
    /// What this level actually asks of you, and how far along you are. The tier readout above says what
    /// can eat you; this says what ends the level - they are different questions and both need answering.
    /// </summary>
    private void UpdateGoals()
    {
        if (goalStrip == null) return;

        GoalTracker tracker = gameManager.Goals;
        if (tracker == null) { goalStrip.SetActive(false); return; }

        LevelGoal[] goals = tracker.Goals;
        if (goalLines.Count != goals.Length)
            BuildGoalLines(goals.Length);

        goalStrip.SetActive(true);
        for (int i = 0; i < goalLines.Count && i < goals.Length; i++)
        {
            int done = tracker.ProgressAt(i);
            bool met = done >= goals[i].count;
            goalLines[i].text = goals[i].ShortLabel() + "   " + done + " / " + goals[i].count + (met ? "   \u2713" : "");
            goalLines[i].color = met
                ? UITheme.VictoryAccent
                : new Color(UITheme.Foam.r, UITheme.Foam.g, UITheme.Foam.b, 0.9f);
        }
    }

    private void BuildGoalLines(int count)
    {
        foreach (Text line in goalLines)
            if (line != null) Destroy(line.gameObject);
        goalLines.Clear();

        const float lineHeight = 30f;
        var stripRt = goalStrip.GetComponent<RectTransform>();
        stripRt.sizeDelta = new Vector2(stripRt.sizeDelta.x, 14f + lineHeight * count);

        for (int i = 0; i < count; i++)
        {
            Text line = UITheme.CreateText(goalStrip.transform, "Goal" + i, "", 24, UITheme.Foam,
                Vector2.zero, Vector2.zero, FontStyle.Bold);
            var rt = line.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.sizeDelta = new Vector2(stripRt.sizeDelta.x - 28f, lineHeight);
            rt.anchoredPosition = new Vector2(16f, -7f - i * lineHeight);
            line.alignment = TextAnchor.MiddleLeft;
            goalLines.Add(line);
        }

        // The strip grows with the number of goals, so anything under it has to move with it rather than
        // sit at a hardcoded offset that only happens to clear a one-goal level.
        if (mutedText != null)
        {
            var mutedRt = mutedText.GetComponent<RectTransform>();
            mutedRt.anchoredPosition = new Vector2(28f, stripRt.anchoredPosition.y - stripRt.sizeDelta.y - 10f);
        }
    }

    /// <summary>
    /// Your tier against the boss's. That comparison is the whole game - it says whether the fish in front
    /// of you is food or death, and how far you have to grow to end the level - so it takes the HUD's
    /// biggest line. Score and level are trivia by comparison and sit under it.
    /// </summary>
    private void UpdateTierReadout()
    {
        if (tierText == null || bossText == null) return;

        int bossTier = gameManager.BossTier;
        int playerTier = PlayerFish.CurrentTier;

        tierText.text = playerTier >= 0 ? "Tier " + playerTier : "Tier -";

        // Nothing to count down to on a level with no boss - the goal strip below says what to do
        // instead, and a "Boss 5" that refers to no fish in the water is a lie.
        if (!gameManager.LevelHasBoss)
        {
            bossText.text = "";
            return;
        }

        if (playerTier >= bossTier)
        {
            // Ties go to the player, so reaching the boss's tier is enough to eat it.
            bossText.text = "BOSS READY";
            float pulse = 0.75f + 0.25f * Mathf.Sin(Time.unscaledTime * 5f);
            bossText.color = Color.Lerp(UITheme.Foam, UITheme.VictoryAccent, pulse);
        }
        else
        {
            bossText.text = "Boss " + bossTier;
            bossText.color = UITheme.VictoryAccent;
        }
    }

    /// <summary>
    /// One pip per meal still needed to grow. Growth is a hidden counter otherwise - you gain a tier with
    /// no warning, and the warning is exactly what you want when a fish one tier up is closing on you.
    /// </summary>
    private void UpdateGrowthPips()
    {
        if (pipsRow == null) return;

        int required = player != null ? player.FishRequiredToGrow : 3;
        if (pips.Count != required)
            BuildPips(required);

        int filled = player != null ? player.GrowthProgress : 0;
        for (int i = 0; i < pips.Count; i++)
        {
            if (pips[i] == null) continue;
            pips[i].color = i < filled
                ? UITheme.VictoryAccent
                : new Color(UITheme.Foam.r, UITheme.Foam.g, UITheme.Foam.b, 0.22f);
        }
    }

    private void BuildPips(int count)
    {
        foreach (Image pip in pips)
            if (pip != null) Destroy(pip.gameObject);
        pips.Clear();

        const float diameter = 20f, spacing = 26f;
        for (int i = 0; i < count; i++)
        {
            var go = new GameObject("Pip" + i);
            go.transform.SetParent(pipsRow, false);
            var img = go.AddComponent<Image>();
            img.sprite = UITheme.Circle;
            img.raycastTarget = false;

            // Explicit size rather than stretched anchors, so the pips stay round whatever the pill's
            // aspect works out to.
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 0.5f);
            rt.pivot = new Vector2(0f, 0.5f);
            rt.sizeDelta = new Vector2(diameter, diameter);
            rt.anchoredPosition = new Vector2(i * spacing, 0f);

            pips.Add(img);
        }
    }

    private void BuildDefaultUI()
    {
        if (FindFirstObjectByType<EventSystem>() == null)
        {
            GameObject es = new GameObject("EventSystem");
            es.AddComponent<EventSystem>();
            es.AddComponent<StandaloneInputModule>();
        }

        canvas = UITheme.FindSceneCanvas();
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

        // This runs twice on the first frame of a session - once from our own Awake, once from
        // GameManager.OnSceneLoaded calling RebuildUI - so clear out anything a previous run left on the
        // canvas rather than stacking a second HUD behind the live one. Renamed before Destroy, which only
        // takes effect at the end of the frame and would otherwise still answer to Find below.
        Transform stale = canvas.transform.Find(UIRootName);
        if (stale != null)
        {
            stale.name = UIRootName + "Old";
            Destroy(stale.gameObject);
        }

        uiRoot = new GameObject(UIRootName);
        uiRoot.transform.SetParent(canvas.transform, false);
        UITheme.Stretch(uiRoot, Vector2.zero, Vector2.one);

        if (gameOverPanel == null)
            gameOverPanel = CreatePanel("GameOver", UITheme.DefeatTint, UITheme.DefeatAccent,
                "EATEN", "Something bigger got there first.", "Retry Level", () => gameManager.RetryLevel());
        if (victoryPanel == null)
            victoryPanel = CreatePanel("Victory", UITheme.VictoryTint, UITheme.VictoryAccent,
                "LEVEL CLEAR", "You ate the biggest fish in the sea.", "Next Level", () => gameManager.NextLevel());
        if (scoreText == null)
            scoreText = CreateHud();
        BossArrow.Attach(canvas, uiRoot.transform);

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
        panel.transform.SetParent(uiRoot.transform, false);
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
        Button action = UITheme.CreateButton(card, buttonText, accent,
            new Vector2(0.28f, 0.10f), new Vector2(0.72f, 0.28f), buttonAction);
        SubmitKey.Attach(action, buttonAction);
        UITheme.CreateText(card, "KeyHint", "Space or Enter", 20,
            new Color(0.85f, 0.94f, 1f, 0.55f),
            new Vector2(0.20f, 0.025f), new Vector2(0.80f, 0.085f));

        return panel;
    }

    /// <summary>
    /// The corner pill: your tier against the boss's on the top line, the pips towards your next tier and
    /// the level/score on the bottom one. Returns the score line, which Update writes to.
    /// </summary>
    private Text CreateHud()
    {
        GameObject pill = new GameObject("ScorePill");
        pill.transform.SetParent(uiRoot.transform, false);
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
        rt.sizeDelta = new Vector2(460, 104);

        tierText = UITheme.CreateText(pill.transform, "Tier", "Tier 0", 34, UITheme.Foam,
            new Vector2(0.045f, 0.50f), new Vector2(0.50f, 0.95f), FontStyle.Bold);
        tierText.alignment = TextAnchor.MiddleLeft;

        bossText = UITheme.CreateText(pill.transform, "Boss", "Boss 4", 34, UITheme.VictoryAccent,
            new Vector2(0.50f, 0.50f), new Vector2(0.955f, 0.95f), FontStyle.Bold);
        bossText.alignment = TextAnchor.MiddleRight;

        var pipsGo = new GameObject("GrowthPips");
        pipsGo.transform.SetParent(pill.transform, false);
        pipsRow = UITheme.Stretch(pipsGo, new Vector2(0.045f, 0.10f), new Vector2(0.55f, 0.45f));

        Text score = UITheme.CreateText(pill.transform, "Score", "Level 1   Score 0", 24,
            new Color(UITheme.Foam.r, UITheme.Foam.g, UITheme.Foam.b, 0.8f),
            new Vector2(0.50f, 0.08f), new Vector2(0.955f, 0.46f));
        score.alignment = TextAnchor.MiddleRight;

        // The level's objectives, directly under the pill.
        goalStrip = new GameObject("GoalStrip");
        goalStrip.transform.SetParent(uiRoot.transform, false);
        var stripBg = goalStrip.AddComponent<Image>();
        stripBg.sprite = UITheme.RoundedRect;
        stripBg.type = Image.Type.Sliced;
        stripBg.color = new Color(UITheme.DeepWater.r, UITheme.DeepWater.g, UITheme.DeepWater.b, 0.55f);
        stripBg.raycastTarget = false;
        var stripRt = goalStrip.GetComponent<RectTransform>();
        stripRt.anchorMin = stripRt.anchorMax = new Vector2(0, 1);
        stripRt.pivot = new Vector2(0, 1);
        stripRt.sizeDelta = new Vector2(300, 44);
        stripRt.anchoredPosition = new Vector2(24, -136);

        // Sits under the goal strip and only appears while muted, so the M key is never a silent mystery.
        mutedText = UITheme.CreateText(uiRoot.transform, "MutedNotice", "Sound off  (M)", 24,
            new Color(UITheme.Foam.r, UITheme.Foam.g, UITheme.Foam.b, 0.7f),
            Vector2.zero, Vector2.zero);
        RectTransform mutedRt = mutedText.GetComponent<RectTransform>();
        mutedRt.anchorMin = mutedRt.anchorMax = new Vector2(0, 1);
        mutedRt.pivot = new Vector2(0, 1);
        mutedRt.sizeDelta = new Vector2(260, 34);
        mutedRt.anchoredPosition = new Vector2(28, -214);
        mutedText.alignment = TextAnchor.MiddleLeft;
        mutedText.enabled = SoundManager.IsMuted;

        return score;
    }
}
