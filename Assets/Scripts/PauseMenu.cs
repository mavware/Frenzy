using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// Escape pauses the game and puts up a card with Resume / Retry Level / Sound / Quit; Escape or Resume
/// puts it away again. M toggles the sound from anywhere, paused or not.
///
/// Self-bootstrapping and DontDestroyOnLoad for the same reason PlayerColorMenu and SoundManager are: the
/// scene exists in two parallel forms (authored in FrenzyWorld.unity and rebuilt in code by
/// GlobeSceneBuilder), so anything that has to be wired into a scene has to be wired twice. Starting from
/// a RuntimeInitializeOnLoadMethod means both forms get the pause menu with nothing wired at all.
/// </summary>
public class PauseMenu : MonoBehaviour
{
    private static PauseMenu _instance;

    /// <summary>True while the game is paused. Gameplay reads this to hold still - see PlayerFish.Update.</summary>
    public static bool IsOpen => _instance != null && _instance._open;

    private bool _open;
    private float _timeScaleBeforeOpen = 1f;
    private Canvas _canvas;
    private GameObject _panel;
    private Text _soundLabel;

    /// <summary>Same guard the other bootstrapped singletons use - see PlayerColorMenu.ResetStatics.</summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        _instance = null;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (_instance != null) return;
        _instance = FindFirstObjectByType<PauseMenu>();
        if (_instance == null)
            _instance = new GameObject("PauseMenu").AddComponent<PauseMenu>();
    }

    private void Awake()
    {
        if (_instance != null && _instance != this)
        {
            Destroy(gameObject);
            return;
        }
        _instance = this;
        DontDestroyOnLoad(gameObject);
    }

    private void Update()
    {
        if (MutePressed()) ToggleSound();

        if (!PausePressed()) return;

        if (_open)
        {
            Close();
            return;
        }

        // The colour menu takes Escape as "close me", so it gets this press rather than us. Once a level
        // has ended there is already a card on screen with its own buttons - pausing behind it would only
        // stack two overlays.
        if (PlayerColorMenu.IsOpen) return;
        if (GameManager.Instance != null && GameManager.Instance.IsGameOver) return;

        Open();
    }

    private static bool PausePressed()
    {
        if (Input.GetKeyDown(KeyCode.Escape)) return true;
#if ENABLE_INPUT_SYSTEM
        Keyboard kb = Keyboard.current;
        if (kb != null && kb.escapeKey.wasPressedThisFrame) return true;
#endif
        return false;
    }

    private static bool MutePressed()
    {
        if (Input.GetKeyDown(KeyCode.M)) return true;
#if ENABLE_INPUT_SYSTEM
        Keyboard kb = Keyboard.current;
        if (kb != null && kb.mKey.wasPressedThisFrame) return true;
#endif
        return false;
    }

    private void Open()
    {
        EnsurePanel();
        _open = true;
        _panel.SetActive(true);
        RefreshSoundLabel();

        // Freeze the game underneath. uGUI runs on unscaled time, so the buttons still work.
        _timeScaleBeforeOpen = Time.timeScale;
        Time.timeScale = 0f;
        // PlayerFish stops updating while we are open, so it cannot silence its own swim loop.
        SoundManager.SetLoop(GameSound.Swimming, false);
    }

    private void Close()
    {
        if (!_open) return;
        _open = false;
        if (_panel != null) _panel.SetActive(false);
        // Restore rather than assume 1: whatever paused the game before us gets to keep its pause.
        Time.timeScale = _timeScaleBeforeOpen > 0f ? _timeScaleBeforeOpen : 1f;
    }

    /// <summary>
    /// Both of these reload the scene. Unpause first: the panel lives on our own DontDestroyOnLoad canvas,
    /// so it would otherwise still be up - and still be swallowing clicks - in the fresh level.
    /// </summary>
    private void RetryLevel()
    {
        Close();
        if (GameManager.Instance != null) GameManager.Instance.RetryLevel();
    }

    private void QuitGame()
    {
        Close();
        if (GameManager.Instance != null) GameManager.Instance.Quit();
        else Application.Quit();
    }

    private void ToggleSound()
    {
        SoundManager.ToggleMute();
        RefreshSoundLabel();
    }

    private void RefreshSoundLabel()
    {
        if (_soundLabel != null)
            _soundLabel.text = SoundManager.IsMuted ? "Sound: Off" : "Sound: On";
    }

    /// <summary>Built once, on its own canvas so it draws over the HUD and the end-of-level cards.</summary>
    private void EnsurePanel()
    {
        if (_panel != null) return;

        if (FindFirstObjectByType<EventSystem>() == null)
        {
            var es = new GameObject("EventSystem");
            es.AddComponent<EventSystem>();
            es.AddComponent<StandaloneInputModule>();
            DontDestroyOnLoad(es);
        }

        var canvasGo = new GameObject("PauseCanvas");
        canvasGo.transform.SetParent(transform, false);
        _canvas = canvasGo.AddComponent<Canvas>();
        _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        _canvas.sortingOrder = 210;   // above the colour menu, which is 200
        var scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        canvasGo.AddComponent<GraphicRaycaster>();
        canvasGo.AddComponent<PersistentOverlayCanvas>();   // level UI must never adopt this one

        _panel = new GameObject("PausePanel");
        _panel.transform.SetParent(_canvas.transform, false);
        UITheme.Stretch(_panel, Vector2.zero, Vector2.one);
        // Catches clicks so nothing behind the menu can be interacted with.
        var blocker = _panel.AddComponent<Image>();
        blocker.color = Color.clear;

        RectTransform card = UITheme.CreateCard(_panel.transform, UITheme.MidWater, UITheme.DefeatAccent);
        card.sizeDelta = new Vector2(760f, 560f);
        card.anchoredPosition = new Vector2(0f, 140f);

        UITheme.CreateText(card, "Headline", "PAUSED", 78, UITheme.DefeatAccent,
            new Vector2(0.05f, 0.63f), new Vector2(0.95f, 0.92f), FontStyle.Bold);

        UITheme.CreateButton(card, "Resume", UITheme.DefeatAccent,
            new Vector2(0.20f, 0.475f), new Vector2(0.80f, 0.590f), Close);
        UITheme.CreateButton(card, "Retry Level", UITheme.Foam,
            new Vector2(0.20f, 0.327f), new Vector2(0.80f, 0.442f), RetryLevel);
        Button sound = UITheme.CreateButton(card, "Sound: On", UITheme.Foam,
            new Vector2(0.20f, 0.179f), new Vector2(0.80f, 0.294f), ToggleSound);
        _soundLabel = sound.GetComponentInChildren<Text>();
        UITheme.CreateButton(card, "Quit", new Color(0.55f, 0.70f, 0.80f),
            new Vector2(0.20f, 0.031f), new Vector2(0.80f, 0.146f), QuitGame);

        // The controls again, for anyone who dived in before reading them.
        UITheme.CreateControlsLegend(_panel.transform, new Vector2(760f, 250f), new Vector2(0f, -320f), 24, 22);
    }
}
