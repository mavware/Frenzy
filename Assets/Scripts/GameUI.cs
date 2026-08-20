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

    private IEnumerator LevelFadeCoroutine()
    {
        float fadeIn = 0.5f;
        float hold = 0.8f;
        float fadeOut = 0.5f;
        int level = gameManager.CurrentLevel;

        GameObject go = new GameObject("LevelFadeText");
        go.transform.SetParent(canvas.transform, false);
        Text text = go.AddComponent<Text>();
        text.text = "Level " + level;
        text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        text.fontSize = 72;
        text.alignment = TextAnchor.MiddleCenter;
        text.color = new Color(1f, 1f, 1f, 0f);
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.25f, 0.4f);
        rt.anchorMax = new Vector2(0.75f, 0.6f);
        rt.offsetMin = rt.offsetMax = Vector2.zero;

        float t = 0f;
        while (t < fadeIn)
        {
            t += Time.deltaTime;
            text.color = new Color(1f, 1f, 1f, Mathf.Clamp01(t / fadeIn));
            yield return null;
        }
        text.color = new Color(1f, 1f, 1f, 1f);
        yield return new WaitForSeconds(hold);
        t = 0f;
        while (t < fadeOut)
        {
            t += Time.deltaTime;
            text.color = new Color(1f, 1f, 1f, 1f - Mathf.Clamp01(t / fadeOut));
            yield return null;
        }
        Destroy(go);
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
            gameOverPanel = CreatePanel("Game Over", new Color(0.2f, 0.1f, 0.1f, 0.9f), "You were eaten!", "Retry Level", () => gameManager.RetryLevel());
        if (victoryPanel == null)
            victoryPanel = CreatePanel("Victory", new Color(0.1f, 0.2f, 0.1f, 0.9f), "Level complete! You ate the biggest fish!", "Next Level", () => gameManager.NextLevel());
        if (scoreText == null)
            scoreText = CreateScoreText();

        gameManager.SetUIPanels(gameOverPanel, victoryPanel);
        gameOverPanel.SetActive(false);
        victoryPanel.SetActive(false);
    }

    private GameObject CreatePanel(string name, Color color, string message, string buttonText, System.Action buttonAction)
    {
        GameObject panel = new GameObject(name + "Panel");
        panel.transform.SetParent(canvas.transform, false);

        Image img = panel.AddComponent<Image>();
        img.color = color;
        RectTransform rt = panel.GetComponent<RectTransform>();
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;

        GameObject textObj = new GameObject("Text");
        textObj.transform.SetParent(panel.transform, false);
        Text text = textObj.AddComponent<Text>();
        text.text = message;
        text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        text.fontSize = 36;
        text.alignment = TextAnchor.MiddleCenter;
        text.color = Color.white;
        RectTransform textRt = textObj.GetComponent<RectTransform>();
        textRt.anchorMin = new Vector2(0.25f, 0.5f);
        textRt.anchorMax = new Vector2(0.75f, 0.7f);
        textRt.offsetMin = textRt.offsetMax = Vector2.zero;

        GameObject btnObj = new GameObject("Button");
        btnObj.transform.SetParent(panel.transform, false);
        Image btnImg = btnObj.AddComponent<Image>();
        btnImg.color = new Color(0.2f, 0.5f, 0.2f);
        Button btn = btnObj.AddComponent<Button>();
        RectTransform btnRt = btnObj.GetComponent<RectTransform>();
        btnRt.anchorMin = new Vector2(0.35f, 0.25f);
        btnRt.anchorMax = new Vector2(0.65f, 0.4f);
        btnRt.offsetMin = btnRt.offsetMax = Vector2.zero;
        Text btnText = new GameObject("ButtonText").AddComponent<Text>();
        btnText.transform.SetParent(btnObj.transform, false);
        btnText.text = buttonText;
        btnText.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        btnText.fontSize = 24;
        btnText.color = Color.white;
        btnText.alignment = TextAnchor.MiddleCenter;
        RectTransform btnTextRt = btnText.GetComponent<RectTransform>();
        btnTextRt.anchorMin = Vector2.zero;
        btnTextRt.anchorMax = Vector2.one;
        btnTextRt.offsetMin = btnTextRt.offsetMax = Vector2.zero;
        btn.onClick.AddListener(() => buttonAction());

        return panel;
    }

    private Text CreateScoreText()
    {
        GameObject go = new GameObject("ScoreText");
        go.transform.SetParent(canvas.transform, false);
        Text t = go.AddComponent<Text>();
        t.text = "Score: 0";
        t.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        t.fontSize = 24;
        t.color = Color.white;
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0, 1);
        rt.anchorMax = new Vector2(0, 1);
        rt.pivot = new Vector2(0, 1);
        rt.anchoredPosition = new Vector2(20, -20);
        rt.sizeDelta = new Vector2(200, 40);
        return t;
    }
}
