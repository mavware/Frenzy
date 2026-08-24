using System.Collections;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Opening shot for a level: the camera starts pulled back on the whole globe - the same framing the
/// overworld ends on - with the level banner and a Dive In button. Pressing it flies the camera down to
/// the normal follow position above the player and hands control over.
///
/// The world keeps running underneath. Only the player and the follow camera are suspended, so the level
/// is visibly alive while you decide to start rather than a frozen diorama.
/// </summary>
public class LevelStartIntro : MonoBehaviour
{
    [Tooltip("Camera distance from the globe centre during the intro, as a multiple of globe radius. " +
        "Matches the overworld so the two shots cut together.")]
    [SerializeField] private float pullBackRadii = 3.2f;
    [Tooltip("Seconds for the fly-down. Arriving from the overworld the camera may also have to travel " +
        "around the globe to reach the new spawn point, so this is paced for the longer move.")]
    [SerializeField] private float zoomSeconds = 2f;

    private GlobeCamera _globeCamera;
    private PlayerFish _player;
    private Camera _camera;
    private GameObject _uiRoot;
    private System.Action _onStarted;
    private bool _acceptingInput;
    private CanvasGroup _titleGroup;

    private static LevelStartIntro _current;

    /// <summary>
    /// True from the moment the opening shot begins until control is handed to the player. The colour
    /// picker reads this so Enter cannot open it here: on this screen Enter means "dive in".
    /// </summary>
    public static bool IsRunning => _current != null;

    /// <summary>Same guard the other statics in this project use - see PlayerColorMenu.ResetStatics.</summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        _current = null;
    }

    private void OnDestroy()
    {
        if (_current == this) _current = null;
    }

    /// <summary>
    /// Frame the globe and wait for the player. <paramref name="onStarted"/> fires once the camera has
    /// arrived and gameplay is live.
    /// </summary>
    public void Begin(int level, System.Action onStarted)
    {
        _onStarted = onStarted;
        _current = this;
        _camera = Camera.main;
        var arena = FindFirstObjectByType<GlobeArena>();
        _player = FindFirstObjectByType<PlayerFish>();
        _globeCamera = FindFirstObjectByType<GlobeCamera>();

        if (_camera == null || arena == null)
        {
            // Nothing to frame - start immediately rather than stranding the player on a broken intro.
            Finish();
            return;
        }

        if (_player != null) _player.enabled = false;
        if (_globeCamera != null) _globeCamera.enabled = false;   // we own the camera until Dive In

        Vector3 centre = arena.GetCenter();
        bool continuingFromOverworld = LevelTransition.FromOverworld;

        Vector3 dir;
        float distance;
        if (continuingFromOverworld)
        {
            // Resume the overworld's exact framing so the scene load is invisible.
            dir = LevelTransition.CameraDirection;
            distance = LevelTransition.CameraDistance;
        }
        else
        {
            // Fresh start: look down the player's own radial line, so the fly-down lands exactly where
            // they will be playing.
            dir = _player != null ? (_player.transform.position - centre).normalized : Vector3.up;
            distance = arena.Radius * pullBackRadii;
        }

        Vector3 pos = centre + dir * distance;
        _camera.transform.SetPositionAndRotation(pos, Quaternion.LookRotation((centre - pos).normalized, Vector3.up));

        LevelTransition.Clear();

        if (continuingFromOverworld)
        {
            // The player already chose to dive in on the overworld, so there is no button - but they
            // still get told where they have landed.
            BuildTitleCard(level);
            StartCoroutine(ZoomIn());
            return;
        }

        BuildUI(level);
    }

    /// <summary>The overlay root, on the level's canvas. Creates a canvas only if the scene has none.</summary>
    private void EnsureUIRoot(string name)
    {
        Canvas canvas = UITheme.FindSceneCanvas();
        if (canvas == null)
        {
            var go = new GameObject("IntroCanvas");
            canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            go.AddComponent<GraphicRaycaster>();
        }

        _uiRoot = new GameObject(name);
        _uiRoot.transform.SetParent(canvas.transform, false);
        UITheme.Stretch(_uiRoot, Vector2.zero, Vector2.one);
    }

    /// <summary>
    /// Which level this is, which world it wears, and which boss ends it. Shared by both ways in: the
    /// Dive In screen builds it with a button under it, the fly-down from the overworld builds it alone.
    /// </summary>
    private void BuildBanner(int level)
    {
        // Banner only - no full-screen dim, because the point is to show off the globe behind it.
        var banner = new GameObject("Banner");
        banner.transform.SetParent(_uiRoot.transform, false);
        var brt = banner.AddComponent<RectTransform>();
        brt.anchorMin = brt.anchorMax = new Vector2(0.5f, 0.5f);
        // A little taller than it was: the plate now carries four rows, not three.
        brt.sizeDelta = new Vector2(820f, 320f);
        brt.anchoredPosition = new Vector2(0f, 230f);

        UITheme.CreateImage(banner.transform, "Plate", UITheme.RoundedRect,
            new Color(UITheme.DeepWater.r, UITheme.DeepWater.g, UITheme.DeepWater.b, 0.86f),
            Vector2.zero, Vector2.one);
        UITheme.CreateImage(banner.transform, "RuleTop", null, UITheme.VictoryAccent,
            new Vector2(0.10f, 0.735f), new Vector2(0.90f, 0.750f));
        UITheme.CreateImage(banner.transform, "RuleBottom", null, UITheme.VictoryAccent,
            new Vector2(0.10f, 0.115f), new Vector2(0.90f, 0.130f));
        UITheme.CreateText(banner.transform, "Kicker", "L E V E L", 34, UITheme.Foam,
            new Vector2(0.05f, 0.79f), new Vector2(0.95f, 0.97f), FontStyle.Bold);

        // The world you are diving into and the boss you have to eat to leave it. Either can be absent -
        // levels past the last boss entry have no name for theirs - so the number takes back whatever
        // room is going rather than leaving the plate with a gap in it.
        string worldName = WorldThemes.ForLevel(level)?.name ?? "";
        // Only name a boss the level actually spawns - see LevelGoals.RequiresBoss.
        string bossName = LevelGoals.RequiresBoss(level) ? FishTierConfig.BossNameForLevel(level) : "";
        bool hasWorld = !string.IsNullOrEmpty(worldName);
        bool hasBoss = !string.IsNullOrEmpty(bossName);

        float numberTop = 0.77f;
        float numberBottom = hasWorld || hasBoss ? 0.42f : 0.12f;
        int numberSize = hasWorld || hasBoss ? 106 : 150;
        UITheme.CreateText(banner.transform, "Number", level.ToString(), numberSize, UITheme.VictoryAccent,
            new Vector2(0.05f, numberBottom), new Vector2(0.95f, numberTop), FontStyle.Bold);

        if (hasWorld && hasBoss)
        {
            UITheme.CreateText(banner.transform, "WorldName", worldName, 40, UITheme.Foam,
                new Vector2(0.05f, 0.24f), new Vector2(0.95f, 0.42f), FontStyle.Bold);
            UITheme.CreateText(banner.transform, "BossName", bossName, 44,
                new Color(UITheme.Foam.r, UITheme.Foam.g, UITheme.Foam.b, 0.75f),
                new Vector2(0.05f, 0.05f), new Vector2(0.95f, 0.24f));
        }
        else if (hasWorld)
        {
            UITheme.CreateText(banner.transform, "WorldName", worldName, 48, UITheme.Foam,
                new Vector2(0.05f, 0.12f), new Vector2(0.95f, 0.42f), FontStyle.Bold);
        }
        else if (hasBoss)
        {
            UITheme.CreateText(banner.transform, "BossName", bossName, 48, UITheme.Foam,
                new Vector2(0.05f, 0.12f), new Vector2(0.95f, 0.42f), FontStyle.Bold);
        }

    }

    /// <summary>The full opening screen: the banner, the controls, and a button that waits for you.</summary>
    private void BuildUI(int level)
    {
        EnsureUIRoot("LevelStartIntro");
        BuildBanner(level);

        // What this level actually asks for. Sits between the banner and the controls, because it is the
        // one thing you need before diving in that the banner does not already say.
        LevelGoal[] goals = LevelGoals.ForLevel(level);
        string objective = goals.Length == 1
            ? goals[0].Describe()
            : string.Join("   +   ", System.Array.ConvertAll(goals, g => g.Describe()));
        UITheme.CreateText(_uiRoot.transform, "Objective", objective, 34, UITheme.VictoryAccent,
            new Vector2(0.15f, 0.545f), new Vector2(0.85f, 0.605f), FontStyle.Bold);

        // This screen already waits as long as you like, with nothing but empty water under the banner -
        // so the controls go here rather than staying buried in the README.
        UITheme.CreateControlsLegend(_uiRoot.transform, new Vector2(820f, 300f), new Vector2(0f, -90f));

        UITheme.CreateButton(_uiRoot.transform, "Dive In", UITheme.VictoryAccent,
            new Vector2(0.40f, 0.13f), new Vector2(0.60f, 0.22f), OnDiveIn);
        UITheme.CreateText(_uiRoot.transform, "DiveInHint", "Space or Enter", 22,
            new Color(UITheme.Foam.r, UITheme.Foam.g, UITheme.Foam.b, 0.7f),
            new Vector2(0.30f, 0.085f), new Vector2(0.70f, 0.125f));

        _acceptingInput = true;
    }

    /// <summary>
    /// The banner alone, with nothing to press, for the fly-down that follows the overworld's Dive In.
    ///
    /// That path used to show nothing at all - it skipped straight to the zoom on the grounds that the
    /// player had already chosen to dive in, which is right about the *button* and wrong about the
    /// *information*. Arriving somewhere new is exactly when you want to know which world you are in and
    /// which boss ends it, and it was the only way into a level that never said.
    /// </summary>
    private void BuildTitleCard(int level)
    {
        EnsureUIRoot("LevelStartTitle");

        // Nothing here is interactive, and the fly-down is already under way - so it must never eat a
        // click, and it fades itself out as the camera arrives.
        _titleGroup = _uiRoot.AddComponent<CanvasGroup>();
        _titleGroup.interactable = false;
        _titleGroup.blocksRaycasts = false;

        BuildBanner(level);
    }

    /// <summary>
    /// Space or Enter is the same as clicking Dive In. Reaching for the mouse to start a game you are
    /// about to play entirely on the keyboard is a small thing that grates every single level.
    /// </summary>
    private void Update()
    {
        if (!_acceptingInput) return;
        // An overlay on top of us owns the keyboard while it is up.
        if (PauseMenu.IsOpen || PlayerColorMenu.IsOpen) return;
        if (SubmitKey.PressedThisFrame()) OnDiveIn();
    }

    private void OnDiveIn()
    {
        // Stop listening before the UI goes, so a held key or a second event this frame cannot start the
        // zoom twice. IsRunning deliberately stays true until this object is destroyed, so the colour
        // picker keeps its hands off the keyboard for the whole fly-down whatever order Updates run in.
        _acceptingInput = false;
        if (_uiRoot != null) Destroy(_uiRoot);
        StartCoroutine(ZoomIn());
    }

    private IEnumerator ZoomIn()
    {
        Vector3 startPos = _camera.transform.position;
        Quaternion startRot = _camera.transform.rotation;

        // Ask GlobeCamera where it wants to be by letting it snap there (a large delta drives its
        // smoothing lerp to 1), read the pose off, then put the camera back for the blend.
        Vector3 endPos = startPos;
        Quaternion endRot = startRot;
        if (_globeCamera != null)
        {
            _globeCamera.UpdatePose(1000f);
            endPos = _camera.transform.position;
            endRot = _camera.transform.rotation;
            _camera.transform.SetPositionAndRotation(startPos, startRot);
        }

        var arena = FindFirstObjectByType<GlobeArena>();
        Vector3 centre = arena != null ? arena.GetCenter() : Vector3.zero;

        float elapsed = 0f;
        while (elapsed < zoomSeconds)
        {
            elapsed += Time.deltaTime;
            float k = Mathf.Clamp01(elapsed / zoomSeconds);
            float t = Mathf.SmoothStep(0f, 1f, k);

            // Hold the title card while the camera is still high, then fade it as the water comes up.
            if (_titleGroup != null)
                _titleGroup.alpha = 1f - Mathf.Clamp01((k - 0.45f) / 0.45f);
            // Slerp about the globe centre so the camera arcs down rather than cutting through the planet.
            _camera.transform.position = Vector3.Slerp(startPos - centre, endPos - centre, t) + centre;
            _camera.transform.rotation = Quaternion.Slerp(startRot, endRot, t);
            yield return null;
        }

        Finish();
    }

    private void Finish()
    {
        if (_uiRoot != null) Destroy(_uiRoot);
        if (_globeCamera != null) _globeCamera.enabled = true;
        if (_player != null)
        {
            _player.enabled = true;
            // Count the spawn grace from now, not from when the scene loaded.
            _player.ResetSpawnInvincibility();
        }
        _onStarted?.Invoke();
        Destroy(gameObject);   // the whole holder, not just the component
    }
}
