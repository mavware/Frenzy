using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The between-levels overworld: the camera pulls back to show the whole globe, level markers sit at fixed
/// points around it, and the player's own fish swims the great-circle arc from the level just cleared to the
/// next one. A Continue button then loads the level.
///
/// It reuses the live scene rather than loading a separate one - the globe, the water, the lighting and the
/// player's fish are all already there, and GlobeArena owns the radius everything is placed against. Nothing
/// needs wiring in the inspector; GameManager creates this on victory the same way it builds the rest of the
/// hierarchy in code.
/// </summary>
public class OverworldView : MonoBehaviour
{
    [Header("Layout")]
    [Tooltip("How many level markers to lay out around the globe.")]
    [SerializeField] private int levelsToShow = 6;
    [Tooltip("Latitude span the marker chain covers, in degrees. Kept away from the poles so no marker " +
        "lands somewhere the camera cannot frame.")]
    [SerializeField] private float latitudeSpread = 50f;
    [Tooltip("Degrees of longitude between consecutive levels. Sets how long each journey arc looks.")]
    [SerializeField] private float longitudePerLevel = 52f;
    [Tooltip("Marker size relative to the globe radius.")]
    [SerializeField] private float markerScale = 0.07f;
    [Tooltip("How far markers and the travel path float above the surface, relative to globe radius.")]
    [SerializeField] private float surfaceLift = 0.06f;

    [Header("Timing")]
    [SerializeField] private float cameraPullBackSeconds = 1.2f;
    [SerializeField] private float travelSeconds = 2.2f;
    [Tooltip("Beat between arriving at the new marker and the Continue button appearing.")]
    [SerializeField] private float arriveHoldSeconds = 0.4f;

    [Header("Colours")]
    [SerializeField] private Color clearedColor = new Color(1f, 0.82f, 0.25f);
    [SerializeField] private Color currentColor = new Color(0.35f, 1f, 0.55f);
    [SerializeField] private Color upcomingColor = new Color(0.45f, 0.5f, 0.6f);
    [SerializeField] private Color pathColor = new Color(1f, 1f, 1f, 0.5f);

    private GlobeArena _arena;
    private Transform _traveller;
    private Canvas _canvas;
    private GameObject _uiRoot;
    private Text _headline;
    private Action _onContinue;
    private readonly List<GameObject> _spawned = new List<GameObject>();

    /// <summary>
    /// Play the journey from <paramref name="fromLevel"/> to <paramref name="toLevel"/> (both 1-based),
    /// then call <paramref name="onContinue"/> when the player presses Continue.
    /// </summary>
    public void Play(int fromLevel, int toLevel, Action onContinue)
    {
        _onContinue = onContinue;
        _arena = FindFirstObjectByType<GlobeArena>();
        if (_arena == null)
        {
            // No globe to travel over - hand straight back so the game never stalls on a missing overworld.
            onContinue?.Invoke();
            return;
        }

        levelsToShow = Mathf.Max(levelsToShow, toLevel + 1);
        StartCoroutine(Sequence(fromLevel, toLevel));
    }

    private IEnumerator Sequence(int fromLevel, int toLevel)
    {
        SuspendGameplay();
        BuildMarkers(toLevel);
        BuildUI(fromLevel, toLevel);

        Camera cam = Camera.main;
        yield return StartCoroutine(PullCameraBack(cam));

        SetHeadline($"Level {fromLevel} complete");
        yield return StartCoroutine(TravelArc(fromLevel, toLevel, cam));

        SetHeadline($"Level {toLevel}");
        yield return new WaitForSeconds(arriveHoldSeconds);
        ShowContinueButton();
    }

    /// <summary>Stop the level running underneath: no input, no AI, no spawning, no eating.</summary>
    private void SuspendGameplay()
    {
        var player = FindFirstObjectByType<PlayerFish>();
        if (player != null)
        {
            player.enabled = false;
            _traveller = player.transform;
        }
        foreach (var ai in FindObjectsByType<AIFish>(FindObjectsSortMode.None)) ai.enabled = false;
        foreach (var bird in FindObjectsByType<AIBird>(FindObjectsSortMode.None)) bird.enabled = false;
        foreach (var spawner in FindObjectsByType<FishSpawner>(FindObjectsSortMode.None)) spawner.enabled = false;
        foreach (var spawner in FindObjectsByType<BirdSpawner>(FindObjectsSortMode.None)) spawner.enabled = false;

        var globeCam = FindFirstObjectByType<GlobeCamera>();
        if (globeCam != null) globeCam.enabled = false;   // we drive the camera for the flyover
    }

    /// <summary>
    /// Marker direction for a level, as a unit vector from the globe centre. Levels march steadily around
    /// the globe in longitude while drifting across latitude, so consecutive levels are neighbours and the
    /// whole chain reads as one path rather than scattered dots.
    /// </summary>
    private Vector3 DirectionForLevel(int level)
    {
        int index = Mathf.Max(0, level - 1);
        float t = levelsToShow > 1 ? (float)index / (levelsToShow - 1) : 0.5f;
        float latitude = Mathf.Lerp(-latitudeSpread, latitudeSpread, t) * Mathf.Deg2Rad;
        float longitude = index * longitudePerLevel * Mathf.Deg2Rad;

        float cosLat = Mathf.Cos(latitude);
        return new Vector3(cosLat * Mathf.Cos(longitude), Mathf.Sin(latitude), cosLat * Mathf.Sin(longitude)).normalized;
    }

    private Vector3 PointForLevel(int level, float extraLift = 0f)
    {
        float r = _arena.Radius * (1f + surfaceLift + extraLift);
        return _arena.GetCenter() + DirectionForLevel(level) * r;
    }

    private void BuildMarkers(int currentLevel)
    {
        float size = _arena.Radius * markerScale;

        for (int level = 1; level <= levelsToShow; level++)
        {
            GameObject marker = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            marker.name = "OverworldMarker" + level;
            Destroy(marker.GetComponent<Collider>());
            marker.transform.position = PointForLevel(level);
            marker.transform.localScale = Vector3.one * size * (level == currentLevel ? 1.45f : 1f);

            Color c = level < currentLevel ? clearedColor : level == currentLevel ? currentColor : upcomingColor;
            SetUnlitColor(marker.GetComponent<Renderer>(), c);
            _spawned.Add(marker);
        }

        // Dotted-looking path: short line segments along each great-circle arc, with gaps between them.
        for (int level = 1; level < levelsToShow; level++)
            BuildDottedArc(DirectionForLevel(level), DirectionForLevel(level + 1), size * 0.22f);
    }

    private void BuildDottedArc(Vector3 fromDir, Vector3 toDir, float dotSize)
    {
        const int dots = 14;
        for (int i = 1; i < dots; i++)
        {
            if (i % 2 == 0) continue;   // skip every other one to read as dashes
            float t = (float)i / dots;
            Vector3 dir = Vector3.Slerp(fromDir, toDir, t).normalized;

            GameObject dot = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            dot.name = "OverworldPathDot";
            Destroy(dot.GetComponent<Collider>());
            dot.transform.position = _arena.GetCenter() + dir * (_arena.Radius * (1f + surfaceLift));
            dot.transform.localScale = Vector3.one * dotSize;
            SetUnlitColor(dot.GetComponent<Renderer>(), pathColor);
            _spawned.Add(dot);
        }
    }

    /// <summary>Markers should read clearly against the water regardless of where the light is.</summary>
    private static void SetUnlitColor(Renderer renderer, Color color)
    {
        if (renderer == null) return;
        Shader shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");
        var mat = new Material(shader);
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
        renderer.sharedMaterial = mat;
    }

    /// <summary>Frame the whole globe, looking at it from outside the marker chain.</summary>
    private IEnumerator PullCameraBack(Camera cam)
    {
        if (cam == null) yield break;

        Vector3 center = _arena.GetCenter();
        // Sit off to one side of the chain's mid-point so the path is seen across the face of the globe.
        Vector3 midDir = Vector3.Slerp(DirectionForLevel(1), DirectionForLevel(levelsToShow), 0.5f).normalized;
        float distance = _arena.Radius * 3.2f;
        Vector3 targetPos = center + midDir * distance;
        Quaternion targetRot = Quaternion.LookRotation((center - targetPos).normalized, Vector3.up);

        Vector3 startPos = cam.transform.position;
        Quaternion startRot = cam.transform.rotation;
        float elapsed = 0f;
        while (elapsed < cameraPullBackSeconds)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / cameraPullBackSeconds));
            cam.transform.position = Vector3.Slerp(startPos - center, targetPos - center, t) + center;
            cam.transform.rotation = Quaternion.Slerp(startRot, targetRot, t);
            yield return null;
        }
        cam.transform.SetPositionAndRotation(targetPos, targetRot);
    }

    /// <summary>Swim the player's own fish along the great circle between the two markers.</summary>
    private IEnumerator TravelArc(int fromLevel, int toLevel, Camera cam)
    {
        Vector3 fromDir = DirectionForLevel(fromLevel);
        Vector3 toDir = DirectionForLevel(toLevel);

        var movement = _traveller != null ? _traveller.GetComponent<SphericalMovement>() : null;
        float elapsed = 0f;
        Vector3 previous = fromDir;

        while (elapsed < travelSeconds)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / travelSeconds));
            Vector3 dir = Vector3.Slerp(fromDir, toDir, t).normalized;

            if (movement != null)
            {
                movement.SetPositionOnSphere(dir);
                Vector3 heading = dir - previous;
                if (heading.sqrMagnitude > 1e-8f)
                    movement.SetForwardTangent(heading.normalized);
            }
            else if (_traveller != null)
            {
                _traveller.position = _arena.GetCenter() + dir * (_arena.Radius * (1f + surfaceLift));
            }

            previous = dir;
            yield return null;
        }

        if (movement != null) movement.SetPositionOnSphere(toDir);
    }

    private void BuildUI(int fromLevel, int toLevel)
    {
        _canvas = FindFirstObjectByType<Canvas>();
        if (_canvas == null)
        {
            var go = new GameObject("OverworldCanvas");
            _canvas = go.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            go.AddComponent<GraphicRaycaster>();
            _spawned.Add(go);
        }

        _uiRoot = new GameObject("OverworldUI");
        _uiRoot.transform.SetParent(_canvas.transform, false);
        var rootRt = _uiRoot.AddComponent<RectTransform>();
        rootRt.anchorMin = Vector2.zero;
        rootRt.anchorMax = Vector2.one;
        rootRt.offsetMin = rootRt.offsetMax = Vector2.zero;

        _headline = CreateText(_uiRoot.transform, $"Level {fromLevel} complete", 52,
            new Vector2(0.15f, 0.80f), new Vector2(0.85f, 0.93f));
    }

    private void SetHeadline(string message)
    {
        if (_headline != null) _headline.text = message;
    }

    private void ShowContinueButton()
    {
        if (_uiRoot == null) { _onContinue?.Invoke(); return; }

        GameObject btnObj = new GameObject("ContinueButton");
        btnObj.transform.SetParent(_uiRoot.transform, false);
        Image btnImg = btnObj.AddComponent<Image>();
        btnImg.color = new Color(0.2f, 0.5f, 0.2f);
        Button btn = btnObj.AddComponent<Button>();
        RectTransform rt = btnObj.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.4f, 0.08f);
        rt.anchorMax = new Vector2(0.6f, 0.17f);
        rt.offsetMin = rt.offsetMax = Vector2.zero;

        CreateText(btnObj.transform, "Continue", 28, Vector2.zero, Vector2.one);
        btn.onClick.AddListener(() =>
        {
            btn.interactable = false;
            _onContinue?.Invoke();
        });
    }

    private static Text CreateText(Transform parent, string message, int size, Vector2 anchorMin, Vector2 anchorMax)
    {
        GameObject go = new GameObject("Text");
        go.transform.SetParent(parent, false);
        Text text = go.AddComponent<Text>();
        text.text = message;
        text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        text.fontSize = size;
        text.alignment = TextAnchor.MiddleCenter;
        text.color = Color.white;
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = anchorMin;
        rt.anchorMax = anchorMax;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
        return text;
    }

    private void OnDestroy()
    {
        foreach (GameObject go in _spawned)
            if (go != null) Destroy(go);
        if (_uiRoot != null) Destroy(_uiRoot);
    }
}
