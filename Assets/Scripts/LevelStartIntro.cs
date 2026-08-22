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

    /// <summary>
    /// Frame the globe and wait for the player. <paramref name="onStarted"/> fires once the camera has
    /// arrived and gameplay is live.
    /// </summary>
    public void Begin(int level, System.Action onStarted)
    {
        _onStarted = onStarted;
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
            // The player already chose to dive in on the overworld; do not ask twice.
            StartCoroutine(ZoomIn());
            return;
        }

        BuildUI(level);
    }

    private void BuildUI(int level)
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

        _uiRoot = new GameObject("LevelStartIntro");
        _uiRoot.transform.SetParent(canvas.transform, false);
        UITheme.Stretch(_uiRoot, Vector2.zero, Vector2.one);

        // Banner only - no full-screen dim, because the point is to show off the globe behind it.
        var banner = new GameObject("Banner");
        banner.transform.SetParent(_uiRoot.transform, false);
        var brt = banner.AddComponent<RectTransform>();
        brt.anchorMin = brt.anchorMax = new Vector2(0.5f, 0.5f);
        brt.sizeDelta = new Vector2(820f, 300f);
        brt.anchoredPosition = new Vector2(0f, 220f);

        UITheme.CreateImage(banner.transform, "Plate", UITheme.RoundedRect,
            new Color(UITheme.DeepWater.r, UITheme.DeepWater.g, UITheme.DeepWater.b, 0.86f),
            Vector2.zero, Vector2.one);
        UITheme.CreateImage(banner.transform, "RuleTop", null, UITheme.VictoryAccent,
            new Vector2(0.10f, 0.735f), new Vector2(0.90f, 0.750f));
        UITheme.CreateImage(banner.transform, "RuleBottom", null, UITheme.VictoryAccent,
            new Vector2(0.10f, 0.115f), new Vector2(0.90f, 0.130f));
        UITheme.CreateText(banner.transform, "Kicker", "L E V E L", 40, UITheme.Foam,
            new Vector2(0.05f, 0.76f), new Vector2(0.95f, 0.98f), FontStyle.Bold);

        // The boss you have to eat to clear the level, named. Without one the number keeps the whole
        // plate to itself, so a level with no boss entry does not open on an empty gap.
        string bossName = FishTierConfig.BossNameForLevel(level);
        if (string.IsNullOrEmpty(bossName))
        {
            UITheme.CreateText(banner.transform, "Number", level.ToString(), 150, UITheme.VictoryAccent,
                new Vector2(0.05f, 0.16f), new Vector2(0.95f, 0.74f), FontStyle.Bold);
        }
        else
        {
            UITheme.CreateText(banner.transform, "Number", level.ToString(), 112, UITheme.VictoryAccent,
                new Vector2(0.05f, 0.38f), new Vector2(0.95f, 0.74f), FontStyle.Bold);
            UITheme.CreateText(banner.transform, "BossName", bossName, 54, UITheme.Foam,
                new Vector2(0.05f, 0.15f), new Vector2(0.95f, 0.38f), FontStyle.Bold);
        }

        // This screen already waits as long as you like, with nothing but empty water under the banner -
        // so the controls go here rather than staying buried in the README.
        UITheme.CreateControlsLegend(_uiRoot.transform, new Vector2(820f, 300f), new Vector2(0f, -90f));

        UITheme.CreateButton(_uiRoot.transform, "Dive In", UITheme.VictoryAccent,
            new Vector2(0.40f, 0.13f), new Vector2(0.60f, 0.22f), OnDiveIn);
    }

    private void OnDiveIn()
    {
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
            float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / zoomSeconds));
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
