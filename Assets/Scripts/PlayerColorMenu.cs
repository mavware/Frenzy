using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// Enter opens a small overlay for picking the player fish's main colour; Enter or Escape closes it again.
///
/// Self-bootstrapping and DontDestroyOnLoad, for the same reason SoundManager is: the scene exists in two
/// parallel forms (authored in "FrenzyWorld.unity" and rebuilt in code by GlobeSceneBuilder), so anything that
/// needs wiring into a scene has to be done twice and is easy to miss. Starting itself from a
/// RuntimeInitializeOnLoadMethod means both forms get the menu with nothing wired at all.
///
/// The choice is stored in PlayerPrefs, so it survives the scene reload that every level change does.
///
/// CURRENTLY DISABLED - see the commented-out Bootstrap below. The class is left intact because five
/// other scripts guard on PlayerColorMenu.IsOpen, which still compiles and now always returns false.
/// </summary>
public class PlayerColorMenu : MonoBehaviour
{
    private const string PrefsKey = "FrenzyWorld.PlayerColor";

    /// <summary>A pickable colour: the tint multiplied onto the fish's own material colours.</summary>
    private readonly struct Choice
    {
        public readonly string Name;
        public readonly Color Tint;
        public Choice(string name, Color tint) { Name = name; Tint = tint; }
    }

    /// <summary>
    /// "Natural" is white - a tint of white multiplies out to the model's own texture, so it is the
    /// no-change option rather than a special case in the apply path.
    /// </summary>
    private static readonly Choice[] Palette =
    {
        new Choice("Natural",  Color.white),
        new Choice("Coral",    new Color(1.00f, 0.42f, 0.28f)),
        new Choice("Crimson",  new Color(0.85f, 0.16f, 0.24f)),
        new Choice("Tangerine",new Color(1.00f, 0.60f, 0.12f)),
        new Choice("Gold",     new Color(1.00f, 0.84f, 0.24f)),
        new Choice("Lime",     new Color(0.66f, 0.92f, 0.30f)),
        new Choice("Emerald",  new Color(0.16f, 0.76f, 0.48f)),
        new Choice("Aqua",     new Color(0.30f, 0.90f, 0.88f)),
        new Choice("Sky",      new Color(0.36f, 0.66f, 1.00f)),
        new Choice("Indigo",   new Color(0.36f, 0.36f, 0.92f)),
        new Choice("Violet",   new Color(0.68f, 0.40f, 0.95f)),
        new Choice("Rose",     new Color(1.00f, 0.48f, 0.76f)),
    };

    /// <summary>One material of the player's visual, with the colour it had before we tinted it.</summary>
    private struct Target
    {
        public Material Material;
        public Color Original;
    }

    private static PlayerColorMenu _instance;

    /// <summary>True while the menu is up. Gameplay reads this to hold still - see PlayerFish.Update.</summary>
    public static bool IsOpen => _instance != null && _instance._open;

    private bool _open;
    private float _timeScaleBeforeOpen = 1f;
    private GameObject _panel;
    private Canvas _canvas;
    private readonly List<GameObject> _rings = new List<GameObject>();
    private readonly List<Target> _targets = new List<Target>();
    private PlayerFish _player;
    private Transform _visual;
    private int _selected;

    /// <summary>
    /// Exiting play mode leaves the static instance pointing at a destroyed object when domain reload is
    /// off; clear it so the next session bootstraps a fresh one. Same guard SoundManager uses.
    /// </summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        _instance = null;
    }

    // DISABLED. This is the only thing that ever creates the colour menu - nothing references the class
    // except through IsOpen, and it is not in the saved scene - so commenting this out is the whole
    // switch. IsOpen keeps compiling and simply always answers false, which is exactly what the guards in
    // PlayerFish, PauseMenu, LevelStartIntro, SubmitKey and GoalTracker want to hear.
    //
    // Uncomment to bring it back; the Enter binding also needs restoring in UITheme.Controls.
    //
    // [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    // private static void Bootstrap()
    // {
    //     if (_instance != null) return;
    //     _instance = FindFirstObjectByType<PlayerColorMenu>();
    //     if (_instance == null)
    //         _instance = new GameObject("PlayerColorMenu").AddComponent<PlayerColorMenu>();
    // }

    private void Awake()
    {
        if (_instance != null && _instance != this)
        {
            Destroy(gameObject);
            return;
        }
        _instance = this;
        DontDestroyOnLoad(gameObject);
        _selected = LoadSelectedIndex();
    }

    private void Update()
    {
        // GlobeSceneBuilder rebuilds the visual whenever a scene load finds a placeholder there, and each
        // rebuild brings fresh materials - so watch for the swap rather than applying once at startup.
        RefreshTargets();

        // Enter and Escape belong to whichever screen is up: the pause menu owns both while it is open,
        // and on the level-start screen Enter means "dive in" rather than "pick a colour".
        if (PauseMenu.IsOpen || LevelStartIntro.IsRunning) return;

        if (EnterPressed()) Toggle();
        else if (_open && CancelPressed()) Close();
    }

    private static bool EnterPressed()
    {
        if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)) return true;
#if ENABLE_INPUT_SYSTEM
        Keyboard kb = Keyboard.current;
        if (kb != null && (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame)) return true;
#endif
        return false;
    }

    private static bool CancelPressed()
    {
        if (Input.GetKeyDown(KeyCode.Escape)) return true;
#if ENABLE_INPUT_SYSTEM
        Keyboard kb = Keyboard.current;
        if (kb != null && kb.escapeKey.wasPressedThisFrame) return true;
#endif
        return false;
    }

    private void Toggle()
    {
        if (_open) Close();
        else Open();
    }

    private void Open()
    {
        if (_open) return;
        EnsurePanel();
        _open = true;
        _panel.SetActive(true);
        RefreshRings();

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

    // ----- applying the colour ---------------------------------------------------------------------

    /// <summary>
    /// Re-read the player's visual if it has been replaced, taking material *instances* (Renderer.materials,
    /// not sharedMaterials) so tinting the fish never writes through to the shared material asset.
    /// </summary>
    private void RefreshTargets()
    {
        // Cached: this runs every frame, and PlayerFish.Update already spends a FindObjectsByType per frame
        // on the eat/death checks. The player only changes when a scene loads.
        if (_player == null) _player = FindFirstObjectByType<PlayerFish>();
        Transform visual = _player != null ? _player.transform.Find("Visual") : null;
        if (visual == _visual) return;

        _visual = visual;
        _targets.Clear();
        if (visual == null) return;

        foreach (Renderer r in visual.GetComponentsInChildren<Renderer>(true))
        {
            Material[] materials = r.materials;
            foreach (Material m in materials)
            {
                if (m == null) continue;
                _targets.Add(new Target { Material = m, Original = ReadBaseColor(m) });
            }
        }
        ApplyColor();
    }

    private static Color ReadBaseColor(Material m)
    {
        if (m.HasProperty("_BaseColor")) return m.GetColor("_BaseColor");
        if (m.HasProperty("_Color")) return m.GetColor("_Color");
        return Color.white;
    }

    /// <summary>
    /// Multiply the pick onto each material's own colour rather than replacing it, so a fish whose material
    /// is not plain white keeps its shading and "Natural" (white) comes out as no change at all.
    /// </summary>
    private void ApplyColor()
    {
        Color tint = Palette[Mathf.Clamp(_selected, 0, Palette.Length - 1)].Tint;
        foreach (Target t in _targets)
        {
            if (t.Material == null) continue;
            Color c = t.Original * tint;
            c.a = t.Original.a;
            if (t.Material.HasProperty("_BaseColor")) t.Material.SetColor("_BaseColor", c);
            if (t.Material.HasProperty("_Color")) t.Material.SetColor("_Color", c);
        }
    }

    private void Select(int index)
    {
        _selected = Mathf.Clamp(index, 0, Palette.Length - 1);
        PlayerPrefs.SetInt(PrefsKey, _selected);
        PlayerPrefs.Save();
        ApplyColor();
        RefreshRings();
    }

    private static int LoadSelectedIndex()
    {
        return Mathf.Clamp(PlayerPrefs.GetInt(PrefsKey, 0), 0, Palette.Length - 1);
    }

    // ----- the panel -------------------------------------------------------------------------------

    /// <summary>Build the overlay once, on its own canvas so it draws over the game's HUD and end-of-level cards.</summary>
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

        var canvasGo = new GameObject("PlayerColorCanvas");
        canvasGo.transform.SetParent(transform, false);
        _canvas = canvasGo.AddComponent<Canvas>();
        _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        _canvas.sortingOrder = 200;   // above the score pill and the victory/defeat cards
        var scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        canvasGo.AddComponent<GraphicRaycaster>();
        canvasGo.AddComponent<PersistentOverlayCanvas>();   // level UI must never adopt this one

        _panel = new GameObject("PlayerColorPanel");
        _panel.transform.SetParent(_canvas.transform, false);
        UITheme.Stretch(_panel, Vector2.zero, Vector2.one);
        // Catches clicks so nothing behind the menu can be interacted with.
        _panel.AddComponent<Image>().color = Color.clear;

        RectTransform card = UITheme.CreateCard(_panel.transform, UITheme.MidWater, UITheme.VictoryAccent);
        card.sizeDelta = new Vector2(940f, 640f);

        UITheme.CreateText(card, "Headline", "FISH COLOR", 62, UITheme.VictoryAccent,
            new Vector2(0.05f, 0.845f), new Vector2(0.95f, 0.965f), FontStyle.Bold);

        BuildSwatches(card);

        UITheme.CreateText(card, "Hint", "Enter or Esc to close", 26,
            new Color(0.85f, 0.94f, 1f, 0.85f), new Vector2(0.1f, 0.155f), new Vector2(0.9f, 0.225f));
        UITheme.CreateButton(card, "Done", UITheme.VictoryAccent,
            new Vector2(0.36f, 0.045f), new Vector2(0.64f, 0.145f), Close);

        _panel.SetActive(false);
    }

    /// <summary>A 4x3 grid of swatches. Each cell is a selection ring, the colour chip, and its name.</summary>
    private void BuildSwatches(RectTransform card)
    {
        const int cols = 4;
        const float left = 0.055f, right = 0.945f, bottom = 0.255f, top = 0.815f;
        int rows = Mathf.CeilToInt(Palette.Length / (float)cols);
        float cellW = (right - left) / cols;
        float cellH = (top - bottom) / rows;
        float padX = cellW * 0.08f, padY = cellH * 0.09f;

        _rings.Clear();
        for (int i = 0; i < Palette.Length; i++)
        {
            int col = i % cols, row = i / cols;
            float x0 = left + col * cellW + padX;
            float x1 = left + (col + 1) * cellW - padX;
            float y1 = top - row * cellH - padY;
            float y0 = top - (row + 1) * cellH + padY;

            var cell = new GameObject("Swatch" + i);
            cell.transform.SetParent(card, false);
            UITheme.Stretch(cell, new Vector2(x0, y0), new Vector2(x1, y1));

            // Ring sits behind the chip and only shows where the chip is inset from it.
            GameObject ring = UITheme.CreateImage(cell.transform, "Ring", UITheme.RoundedRect,
                UITheme.Foam, new Vector2(0f, 0.3f), new Vector2(1f, 1f));
            _rings.Add(ring);

            var chip = new GameObject("Chip");
            chip.transform.SetParent(cell.transform, false);
            var chipImage = chip.AddComponent<Image>();
            chipImage.sprite = UITheme.RoundedRect;
            chipImage.type = Image.Type.Sliced;
            chipImage.color = Palette[i].Tint;
            UITheme.Stretch(chip, new Vector2(0.055f, 0.345f), new Vector2(0.945f, 0.955f));

            var button = chip.AddComponent<Button>();
            button.targetGraphic = chipImage;
            var colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.2f, 1.2f, 1.2f, 1f);
            colors.pressedColor = new Color(0.8f, 0.8f, 0.8f, 1f);
            colors.fadeDuration = 0.08f;
            button.colors = colors;
            int index = i;   // captured per iteration, not the shared loop variable
            button.onClick.AddListener(() => Select(index));

            UITheme.CreateText(cell.transform, "Label", Palette[i].Name, 24,
                new Color(0.85f, 0.94f, 1f, 0.92f), new Vector2(0f, 0f), new Vector2(1f, 0.28f));
        }
    }

    /// <summary>Show the ring on the picked swatch only.</summary>
    private void RefreshRings()
    {
        for (int i = 0; i < _rings.Count; i++)
            if (_rings[i] != null) _rings[i].SetActive(i == _selected);
    }
}
