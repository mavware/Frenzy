using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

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
    [Tooltip("Distance to the next region's globe when the journey leaves this one, in globe radii.")]
    [SerializeField] private float farGlobeDistanceRadii = 5.5f;
    [Tooltip("Camera distance while both globes are on screen, in globe radii.")]
    [SerializeField] private float journeyCameraRadii = 6.5f;
    [Tooltip("Seconds for the crossing between two globes. Longer than a within-globe hop because it is " +
        "the bigger moment - leaving a region - and the camera has to pull wide and close again inside it.")]
    [SerializeField] private float worldHopSeconds = 2.3f;

    [Header("Browsing")]
    [Tooltip("How fast the fish swims to a newly selected level, in degrees of arc per second. Markers " +
        "sit roughly 45-55 degrees apart, so this is a little over half a second per hop - quick enough " +
        "to scan several levels without waiting on it.")]
    [SerializeField] private float swimDegreesPerSecond = 85f;
    [Tooltip("How fast the fish crosses open space to a level on the other globe, in globe radii per second.")]
    [SerializeField] private float swimRadiiPerSecond = 4f;
    [Tooltip("Size tier the fish is drawn at on the map, whatever the player's actual size is. The map is " +
        "a diagram, not the level - a tier-0 player should not be a speck on it, and a grown one should " +
        "not dwarf the markers.")]
    [SerializeField] private int mapSizeTier = 5;
    [Tooltip("Latitude span the marker chain covers, in degrees. Kept away from the poles so no marker " +
        "lands somewhere the camera cannot frame.")]
    [SerializeField] private float latitudeSpread = 50f;
    [Tooltip("Degrees of longitude between consecutive levels. Sets how long each journey arc looks. " +
        "Treated as a maximum - see Total Longitude Span.")]
    [SerializeField] private float longitudePerLevel = 52f;
    [Tooltip("Total longitude the whole chain may cover. Once there are enough levels that the per-level " +
        "step would wrap past this, the step shrinks to fit - otherwise a long run laps the globe and " +
        "later markers land on top of early ones.")]
    [SerializeField] private float totalLongitudeSpan = 300f;
    [Tooltip("Camera distance from the globe centre, as a multiple of globe radius.")]
    [SerializeField] private float cameraDistanceRadii = 3.2f;
    [Tooltip("How quickly the camera settles on a newly selected level. Kept ahead of the swim speed, so " +
        "the shot is already framed when the fish arrives rather than chasing it into position.")]
    [SerializeField] private float focusLerpSpeed = 6f;
    [Tooltip("Marker size relative to the globe radius.")]
    [SerializeField] private float markerScale = 0.07f;
    [Tooltip("How far markers and the travel path float above the surface, relative to globe radius.")]
    [SerializeField] private float surfaceLift = 0.06f;

    [Header("Timing")]
    [SerializeField] private float cameraPullBackSeconds = 1.2f;
    [Tooltip("The one-time swim from the level just cleared to the next. A deliberate beat rather than a " +
        "browse, so still statelier than the arrow-key swim - just not a wait.")]
    [SerializeField] private float travelSeconds = 1.4f;
    [Tooltip("Beat between arriving at the new marker and the Continue button appearing.")]
    [SerializeField] private float arriveHoldSeconds = 0.4f;

    [Header("Colours")]
    [SerializeField] private Color clearedColor = new Color(1f, 0.82f, 0.25f);
    [SerializeField] private Color currentColor = new Color(0.35f, 1f, 0.55f);
    [SerializeField] private Color upcomingColor = new Color(0.45f, 0.5f, 0.6f);
    [Tooltip("Levels past the furthest you have reached. Deliberately dimmer than upcoming, so 'not yet' " +
        "and 'not allowed' read differently.")]
    [SerializeField] private Color lockedColor = new Color(0.22f, 0.24f, 0.30f);
    [SerializeField] private Color pathColor = new Color(1f, 1f, 1f, 0.5f);

    private GlobeArena _arena;
    private Transform _traveller;
    private Canvas _canvas;
    private GameObject _uiRoot;
    private Text _headline;
    private Text _subhead;
    private Action<int> _onContinue;
    private readonly List<GameObject> _spawned = new List<GameObject>();

    /// <summary>Markers by level, so selection can restyle them without rebuilding.</summary>
    private readonly Dictionary<int, GameObject> _markers = new Dictionary<int, GameObject>();

    /// <summary>
    /// Which globe each laid-out level sits on. Two globes are on screen during a journey between
    /// regions, so a level's position is a centre plus a direction, not a direction alone.
    /// </summary>
    private readonly Dictionary<int, Vector3> _levelCentre = new Dictionary<int, Vector3>();

    /// <summary>The next region's globe, built only for the journey that leaves this one.</summary>
    private GameObject _farGlobe;
    private Vector3 _farCentre;
    private Material _farMaterial;

    /// <summary>
    /// The globe the fish is currently swimming on. Tracked separately from the selection because the
    /// fish lags behind it - that is the point - and because a selection on the other globe means it has
    /// to cross open space before it belongs to that one.
    /// </summary>
    private Vector3 _fishCentre;
    private int _selectedLevel = 1;
    private int _highestLevel = 1;
    private Camera _camera;
    /// <summary>True once the journey is over and the player is free to look around and choose.</summary>
    private bool _interactive;

    /// <summary>
    /// Open the map with no journey to play - used when a session starts rather than when a level is
    /// cleared. Same map, same arrow keys, same Dive In; it simply begins where you already are instead
    /// of swimming there from somewhere.
    /// </summary>
    public void Browse(int atLevel, Action<int> onContinue, string headline = null, string subhead = null)
    {
        if (!Begin(atLevel, onContinue)) return;
        StartCoroutine(Sequence(atLevel, atLevel, false, headline ?? $"Level {atLevel}", subhead));
    }

    /// <summary>Shared setup for both ways in. False when there is no globe and the caller was handed back.</summary>
    private bool Begin(int atLevel, Action<int> onContinue)
    {
        _onContinue = onContinue;
        _arena = FindFirstObjectByType<GlobeArena>();
        if (_arena == null)
        {
            // No globe to show - hand straight back so the game never stalls on a missing overworld.
            onContinue?.Invoke(atLevel);
            return false;
        }

        _highestLevel = GameManager.Instance != null ? GameManager.Instance.HighestLevel : atLevel;
        _selectedLevel = atLevel;
        return true;
    }

    /// <summary>
    /// Play the journey from <paramref name="fromLevel"/> to <paramref name="toLevel"/> (both 1-based),
    /// then call <paramref name="onContinue"/> when the player presses Continue.
    /// </summary>
    public void Play(int fromLevel, int toLevel, Action<int> onContinue)
    {
        if (!Begin(toLevel, onContinue)) return;

        StartCoroutine(Sequence(fromLevel, toLevel, true, $"Level {fromLevel} complete", null));
    }

    /// <summary>
    /// The overworld, however you got here. <paramref name="journey"/> is the only difference between
    /// arriving from a cleared level and simply opening the map: whether there is a swim to watch first.
    /// Everything after it - the markers, the camera, the arrows, Dive In - is identical, which is the
    /// point. There is one overworld, not one per outcome.
    /// </summary>
    private IEnumerator Sequence(int fromLevel, int toLevel, bool journey, string openingHeadline, string openingSubhead)
    {
        SuspendGameplay();

        // Is this a step across the current globe, or the end of a region?
        bool leavingWorld = journey
            && WorldThemes.WorldIndexForLevel(fromLevel) != WorldThemes.WorldIndexForLevel(toLevel);

        BuildMarkersForWorld(journey ? fromLevel : toLevel, _arena.GetCenter(), toLevel);
        if (leavingWorld) BuildFarGlobe(toLevel, toLevel);

        BuildUI(openingHeadline);
        if (_subhead != null && !string.IsNullOrEmpty(openingSubhead)) _subhead.text = openingSubhead;

        Camera cam = Camera.main;
        _camera = cam;

        if (journey)
        {
            // Open centred on the level just cleared, then ride along with the fish so the shot finishes
            // framed on the destination rather than on the middle of the whole chain.
            yield return StartCoroutine(PullCameraBack(cam, fromLevel));

            if (leavingWorld)
            {
                SetHeadline(WorldThemes.ForLevel(fromLevel).name + " complete");
                yield return StartCoroutine(TravelBetweenWorlds(fromLevel, toLevel, cam));
            }
            else
            {
                yield return StartCoroutine(TravelArc(fromLevel, toLevel, cam));
            }
        }
        else
        {
            // Nowhere to swim from: put the fish on its marker and pull back to it. The pull-back is the
            // beat - after a death it carries the camera up and away from wherever you were eaten.
            PlaceTravellerAt(toLevel);
            yield return StartCoroutine(PullCameraBack(cam, toLevel));
        }

        SetSelectionText();
        yield return new WaitForSeconds(arriveHoldSeconds);
        ShowContinueButton();

        // From here the fish follows the cursor, so take it off SphericalMovement: that component pins it
        // to the live globe's surface, and while browsing it may need to be on the other globe entirely.
        var movement = _traveller != null ? _traveller.GetComponent<SphericalMovement>() : null;
        if (movement != null) movement.enabled = false;
        _fishCentre = CentreOf(toLevel);

        _interactive = true;
    }

    /// <summary>Stop the level running underneath: no input, no AI, no spawning, no eating.</summary>
    private void SuspendGameplay()
    {
        var player = FindFirstObjectByType<PlayerFish>();
        if (player != null)
        {
            player.enabled = false;

            // The trail is a gameplay cue, and the map is not gameplay: left running it would trail
            // bubbles across the overworld and, during a region crossing, out into open space where
            // there is no surface for them to rise from.
            var trail = player.GetComponent<SwimTrail>();
            if (trail != null) trail.enabled = false;

            // Same for the wake: during a region crossing the fish is in open space between two globes,
            // with no surface under it to leave rings on.
            var wake = player.GetComponent<RippleWake>();
            if (wake != null) wake.enabled = false;

            _traveller = player.transform;

            // Draw it at a fixed size so the map looks the same however far into a run you are. Fish
            // applies scale only on Awake and on tier changes, so setting it here is not fought over -
            // and the scene reloads on Dive In, which puts the real size back.
            var fish = player.GetComponent<Fish>();
            if (fish != null) _traveller.localScale = Vector3.one * fish.GetScaleForTier(mapSizeTier);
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
        // Laid out by position on its own globe, not by absolute level number: a globe holds a handful of
        // levels and the chain is the path across that globe, so level 9 on a five-level world sits where
        // level 4 does on any other.
        int count = Mathf.Max(1, WorldThemes.LevelsOnWorldOf(level));
        int index = Mathf.Max(0, WorldThemes.LevelWithinWorld(level) - 1);

        float t = count > 1 ? (float)index / (count - 1) : 0.5f;
        float latitude = Mathf.Lerp(-latitudeSpread, latitudeSpread, t) * Mathf.Deg2Rad;
        float perLevel = count > 1
            ? Mathf.Min(longitudePerLevel, totalLongitudeSpan / (count - 1))
            : longitudePerLevel;
        float longitude = index * perLevel * Mathf.Deg2Rad;

        float cosLat = Mathf.Cos(latitude);
        return new Vector3(cosLat * Mathf.Cos(longitude), Mathf.Sin(latitude), cosLat * Mathf.Sin(longitude)).normalized;
    }

    private Vector3 PointForLevel(int level, float extraLift = 0f)
    {
        return CentreOf(level) + DirectionForLevel(level) * (_arena.Radius * (1f + surfaceLift + extraLift));
    }

    /// <summary>The centre of the globe a laid-out level belongs to; the live globe unless told otherwise.</summary>
    private Vector3 CentreOf(int level) =>
        _levelCentre.TryGetValue(level, out Vector3 c) ? c : _arena.GetCenter();

    /// <summary>
    /// Lay out the chain of levels on one globe. Called once per globe on screen - twice when the journey
    /// is leaving one region for the next.
    /// </summary>
    private void BuildMarkersForWorld(int anyLevelOnThatWorld, Vector3 centre, int currentLevel)
    {
        float size = _arena.Radius * markerScale;
        int first = WorldThemes.FirstLevelOfWorldOf(anyLevelOnThatWorld);
        int count = WorldThemes.LevelsOnWorldOf(anyLevelOnThatWorld);

        for (int i = 0; i < count; i++)
        {
            int level = first + i;
            _levelCentre[level] = centre;      // before PointForLevel, which reads it

            GameObject marker = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            marker.name = "OverworldMarker" + level;
            Destroy(marker.GetComponent<Collider>());
            marker.transform.position = PointForLevel(level);
            SetUnlitColor(marker.GetComponent<Renderer>(), ColorForLevel(level, currentLevel));
            _spawned.Add(marker);
            _markers[level] = marker;
        }

        RefreshMarkerSizes(currentLevel, size);

        // Dotted-looking path: short line segments along each great-circle arc, with gaps between them.
        for (int i = 0; i < count - 1; i++)
            BuildDottedArc(centre, DirectionForLevel(first + i), DirectionForLevel(first + i + 1), size * 0.22f);
    }

    /// <summary>
    /// A stand-in for the region the journey is heading to: the same globe mesh, dressed in that world's
    /// water, parked out in space beside this one. Purely scenery - the level itself is still played on
    /// the one real globe, re-themed when the scene reloads.
    /// </summary>
    private void BuildFarGlobe(int levelOnFarWorld, int currentLevel)
    {
        Vector3 centre = _arena.GetCenter();
        // Off to the side of the chain's end, so the path visibly continues rather than doubling back.
        Vector3 away = Vector3.Cross(DirectionForLevel(levelOnFarWorld), Vector3.up).normalized;
        if (away.sqrMagnitude < 0.01f) away = Vector3.right;
        _farCentre = centre + away * (_arena.Radius * farGlobeDistanceRadii);

        _farGlobe = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        _farGlobe.name = "OverworldFarGlobe";
        Destroy(_farGlobe.GetComponent<Collider>());
        _farGlobe.transform.position = _farCentre;
        _farGlobe.transform.localScale = Vector3.one * (_arena.Radius * 2f);
        GlobeSphereMesh.Apply(_farGlobe);
        _spawned.Add(_farGlobe);

        // Wear the destination's colours, so arriving somewhere new is visible before you get there.
        Renderer here = _arena.transform.Find("GlobeVisual") != null
            ? _arena.transform.Find("GlobeVisual").GetComponent<Renderer>()
            : null;
        if (here != null && here.sharedMaterial != null)
        {
            // A copy, so dressing it in the destination's colours cannot write through to the live globe's
            // material. Tracked for destruction with everything else this view creates.
            _farMaterial = Instantiate(here.sharedMaterial);
            WorldThemes.ApplyToStylizedWater(_farMaterial, WorldThemes.ForLevel(levelOnFarWorld));
            _farGlobe.GetComponent<Renderer>().sharedMaterial = _farMaterial;
        }

        BuildMarkersForWorld(levelOnFarWorld, _farCentre, currentLevel);
    }

    private void BuildDottedArc(Vector3 centre, Vector3 fromDir, Vector3 toDir, float dotSize)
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
            dot.transform.position = centre + dir * (_arena.Radius * (1f + surfaceLift));
            dot.transform.localScale = Vector3.one * dotSize;
            SetUnlitColor(dot.GetComponent<Renderer>(), pathColor);
            _spawned.Add(dot);
        }
    }

    private Color ColorForLevel(int level, int currentLevel)
    {
        if (level > _highestLevel) return lockedColor;      // not reached yet: cannot be chosen
        if (level < currentLevel) return clearedColor;
        if (level == currentLevel) return currentColor;
        return upcomingColor;
    }

    /// <summary>
    /// The selected marker is the big one. Kept separate from colour so selection reads even when the
    /// level you are hovering is also the one you just unlocked.
    /// </summary>
    private void RefreshMarkerSizes(int currentLevel, float size)
    {
        foreach (var pair in _markers)
        {
            if (pair.Value == null) continue;
            float scale = pair.Key == _selectedLevel ? 1.6f : pair.Key == currentLevel ? 1.25f : 1f;
            pair.Value.transform.localScale = Vector3.one * size * scale;
        }
    }

    /// <summary>Where the camera sits to hold a level in the middle of frame.</summary>
    private void CameraPoseForLevel(int level, out Vector3 position, out Quaternion rotation)
    {
        Vector3 centre = CentreOf(level);
        position = centre + DirectionForLevel(level) * (_arena.Radius * cameraDistanceRadii);
        rotation = Quaternion.LookRotation((centre - position).normalized, Vector3.up);
    }

    /// <summary>
    /// Left/right walks the chain, and the camera follows whatever is selected. Locked levels are simply
    /// not reachable by the cursor, so there is no way to select something Dive In would refuse.
    /// </summary>
    private void Update()
    {
        if (!_interactive || _arena == null) return;

        int step = ReadStep();
        if (step != 0)
        {
            int target = NextSelectable(_selectedLevel, step);
            if (target != _selectedLevel)
            {
                _selectedLevel = target;
                RefreshMarkerSizes(GameManager.Instance != null ? GameManager.Instance.CurrentLevel : _selectedLevel,
                    _arena.Radius * markerScale);
                SetSelectionText();
            }
        }

        SwimTowardSelection();

        // Eased every frame rather than run as a coroutine, so a second keypress mid-glide simply
        // retargets instead of fighting a coroutine that is still animating the old move.
        if (_camera != null)
        {
            CameraPoseForLevel(_selectedLevel, out Vector3 pos, out Quaternion rot);
            Vector3 centre = _arena.GetCenter();
            float k = 1f - Mathf.Exp(-focusLerpSpeed * Time.deltaTime);
            _camera.transform.position = Vector3.Slerp(_camera.transform.position - centre, pos - centre, k) + centre;
            _camera.transform.rotation = Quaternion.Slerp(_camera.transform.rotation, rot, k);
        }
    }

    /// <summary>
    /// Sit the fish belly-down on a globe: dorsal away from <paramref name="centre"/>, nose along
    /// <paramref name="heading"/>. Every path that moves the traveller goes through this, because three of
    /// them used to set no rotation at all and two used world up - so the fish arrived on the map still
    /// wearing whatever pose it died in, or lying on its side.
    /// </summary>
    private void FaceAlongSurface(Vector3 centre, Vector3 heading)
    {
        if (_traveller == null) return;

        Vector3 up = (_traveller.position - centre).normalized;
        if (up.sqrMagnitude < 0.5f) up = Vector3.up;

        Vector3 tangent = Vector3.ProjectOnPlane(heading, up);
        if (tangent.sqrMagnitude < 1e-6f) tangent = Vector3.ProjectOnPlane(_traveller.forward, up);
        if (tangent.sqrMagnitude < 1e-6f) tangent = Vector3.Cross(up, Vector3.right);
        if (tangent.sqrMagnitude < 1e-6f) tangent = Vector3.Cross(up, Vector3.forward);

        _traveller.rotation = Quaternion.LookRotation(tangent.normalized, up);
    }

    /// <summary>Put the fish on a level's marker, facing along the chain toward the next level.</summary>
    private void PlaceTravellerAt(int level)
    {
        if (_traveller == null) return;

        Vector3 centre = CentreOf(level);
        _traveller.position = PointForLevel(level);

        int first = WorldThemes.FirstLevelOfWorldOf(level);
        int last = first + WorldThemes.LevelsOnWorldOf(level) - 1;

        Vector3 heading;
        if (level < last) heading = DirectionForLevel(level + 1) - DirectionForLevel(level);
        else if (level > first) heading = DirectionForLevel(level) - DirectionForLevel(level - 1);
        else heading = Vector3.Cross(DirectionForLevel(level), Vector3.up);

        FaceAlongSurface(centre, heading);
    }

    /// <summary>
    /// Swim the fish to whatever is selected. Driven per-frame rather than as a coroutine per hop for the
    /// same reason the camera is: pressing the arrow again mid-swim should redirect the fish, not start a
    /// second animation arguing with the first over the same transform. Because it always steers from
    /// where the fish actually is, changing your mind halfway simply turns it around.
    /// </summary>
    private void SwimTowardSelection()
    {
        if (_traveller == null || _arena == null) return;

        float surfaceRadius = _arena.Radius * (1f + surfaceLift);
        Vector3 targetCentre = CentreOf(_selectedLevel);
        Vector3 targetPos = targetCentre + DirectionForLevel(_selectedLevel) * surfaceRadius;

        // Selected level is on the other globe: cross the gap first, then belong to that globe.
        if ((targetCentre - _fishCentre).sqrMagnitude > 0.01f)
        {
            Vector3 before = _traveller.position;
            _traveller.position = Vector3.MoveTowards(before, targetPos,
                swimRadiiPerSecond * _arena.Radius * Time.deltaTime);

            Vector3 travel = _traveller.position - before;
            if (travel.sqrMagnitude > 1e-8f)
            {
                // Belly-down relative to whichever globe is nearer, so it banks over as it arrives rather
                // than flying the whole way oriented to some world axis.
                Vector3 near = (_traveller.position - _fishCentre).sqrMagnitude
                             <= (_traveller.position - targetCentre).sqrMagnitude ? _fishCentre : targetCentre;
                FaceAlongSurface(near, travel);
            }

            if ((_traveller.position - targetPos).sqrMagnitude < 0.01f)
            {
                _fishCentre = targetCentre;
                FaceAlongSurface(targetCentre, travel);
            }
            return;
        }

        // Same globe: turn our radial direction toward the target's, which sweeps the fish along the
        // great circle between the two markers - the arc the dotted path is drawn on.
        Vector3 currentDir = (_traveller.position - _fishCentre).normalized;
        if (currentDir.sqrMagnitude < 0.01f) currentDir = DirectionForLevel(_selectedLevel);
        Vector3 wantDir = DirectionForLevel(_selectedLevel);

        float maxRadians = swimDegreesPerSecond * Mathf.Deg2Rad * Time.deltaTime;
        Vector3 newDir = Vector3.RotateTowards(currentDir, wantDir, maxRadians, 0f).normalized;

        _traveller.position = _fishCentre + newDir * surfaceRadius;

        // Face along the arc, banked to the surface, the way SphericalMovement would have it.
        Vector3 heading = newDir - currentDir;
        if (heading.sqrMagnitude > 1e-10f) FaceAlongSurface(_fishCentre, heading);
    }

    /// <summary>
    /// The next level the cursor may land on, walking in <paramref name="step"/>. Only levels actually
    /// laid out are reachable - which is this globe's chain, plus the next globe's once the journey has
    /// carried you there - and never one past the furthest reached.
    /// </summary>
    private int NextSelectable(int from, int step)
    {
        int candidate = from;
        for (int guard = 0; guard < 64; guard++)
        {
            candidate += step;
            if (!_markers.ContainsKey(candidate)) return from;   // walked off the end of what is drawn
            if (candidate <= _highestLevel) return candidate;
        }
        return from;
    }

    /// <summary>-1, 0 or +1 from the arrow keys. Both axes, so up/left and down/right both work.</summary>
    private static int ReadStep()
    {
        if (Input.GetKeyDown(KeyCode.RightArrow) || Input.GetKeyDown(KeyCode.DownArrow)) return 1;
        if (Input.GetKeyDown(KeyCode.LeftArrow) || Input.GetKeyDown(KeyCode.UpArrow)) return -1;
#if ENABLE_INPUT_SYSTEM
        Keyboard kb = Keyboard.current;
        if (kb != null)
        {
            if (kb.rightArrowKey.wasPressedThisFrame || kb.downArrowKey.wasPressedThisFrame) return 1;
            if (kb.leftArrowKey.wasPressedThisFrame || kb.upArrowKey.wasPressedThisFrame) return -1;
        }
#endif
        return 0;
    }

    /// <summary>What the selected level is called, so choosing is informed rather than picking a dot.</summary>
    private string HeadlineForSelection()
    {
        WorldTheme world = WorldThemes.ForLevel(_selectedLevel);
        string label = $"Level {_selectedLevel}";
        if (world != null && !string.IsNullOrEmpty(world.name)) label += "   ·   " + world.name;
        return label;
    }

    /// <summary>The objective, and the boss if this level has one. Kept off the headline so both fit.</summary>
    private string SubheadForSelection()
    {
        LevelGoal[] goals = LevelGoals.ForLevel(_selectedLevel);
        string text = "";
        foreach (LevelGoal g in goals) text += (text.Length > 0 ? "   +   " : "") + g.Describe();

        if (LevelGoals.RequiresBoss(_selectedLevel))
        {
            string boss = FishTierConfig.BossNameForLevel(_selectedLevel);
            if (!string.IsNullOrEmpty(boss)) text += "   ·   " + boss;
        }

        int pos = WorldThemes.LevelWithinWorld(_selectedLevel);
        int of = WorldThemes.LevelsOnWorldOf(_selectedLevel);
        return text + $"        {pos} of {of} on this globe";
    }

    private void SetSelectionText()
    {
        SetHeadline(HeadlineForSelection());
        if (_subhead != null) _subhead.text = SubheadForSelection();
    }

    /// <summary>Resolved once - this is called for every marker and every dot of every path.</summary>
    private static Shader _unlitShader;
    private static bool _unlitShaderResolved;

    private static Shader UnlitShader
    {
        get
        {
            if (_unlitShaderResolved) return _unlitShader;
            _unlitShaderResolved = true;
            // Written out rather than with ??, which cannot be trusted against UnityEngine.Object's
            // overloaded null.
            _unlitShader = Shader.Find("Universal Render Pipeline/Unlit");
            if (_unlitShader == null) _unlitShader = Shader.Find("Unlit/Color");
            if (_unlitShader == null)
                Debug.LogWarning("OverworldView: no unlit shader available; markers will keep their " +
                    "default material. Add one to Graphics > Always Included Shaders.");
            return _unlitShader;
        }
    }

    /// <summary>Markers should read clearly against the water regardless of where the light is.</summary>
    private static void SetUnlitColor(Renderer renderer, Color color)
    {
        if (renderer == null) return;

        Shader shader = UnlitShader;
        if (shader == null)
        {
            // A shader that is missing from a player build must not take the overworld down with it. This
            // used to construct a Material from null, which threw straight out of the coroutine drawing the
            // level chain - so in a build, eating the boss looked like nothing happening at all. Tint the
            // primitive's own material instead and carry on.
            Material existing = renderer.material;
            if (existing != null)
            {
                if (existing.HasProperty("_BaseColor")) existing.SetColor("_BaseColor", color);
                if (existing.HasProperty("_Color")) existing.SetColor("_Color", color);
            }
            return;
        }

        var mat = new Material(shader);
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
        renderer.sharedMaterial = mat;
    }

    /// <summary>Frame the whole globe, looking at it from outside the marker chain.</summary>
    /// <summary>
    /// The journey between regions: the fish leaves the last marker of one globe, arcs out through open
    /// space, and comes down on the first marker of the next. The camera pulls back far enough to hold
    /// both globes while it happens, so the hop reads as somewhere new rather than a cut.
    /// </summary>
    private IEnumerator TravelBetweenWorlds(int fromLevel, int toLevel, Camera cam)
    {
        Vector3 fromCentre = CentreOf(fromLevel);
        Vector3 toCentre = CentreOf(toLevel);
        Vector3 start = PointForLevel(fromLevel);
        Vector3 end = PointForLevel(toLevel);

        // Bow the path away from the line between the globes so it is a journey, not a tunnel.
        Vector3 mid = (start + end) * 0.5f;
        Vector3 lift = Vector3.Cross((toCentre - fromCentre).normalized, Vector3.up).normalized;
        if (lift.sqrMagnitude < 0.01f) lift = Vector3.up;
        Vector3 control = mid + lift * (_arena.Radius * 1.6f);

        // A shot that holds both globes for the whole crossing.
        Vector3 pairCentre = (fromCentre + toCentre) * 0.5f;
        Vector3 viewDir = Vector3.Cross((toCentre - fromCentre).normalized, Vector3.up).normalized;
        if (viewDir.sqrMagnitude < 0.01f) viewDir = Vector3.forward;
        Vector3 watchPos = pairCentre + viewDir * (_arena.Radius * journeyCameraRadii);
        Quaternion watchRot = Quaternion.LookRotation((pairCentre - watchPos).normalized, Vector3.up);

        var movement = _traveller != null ? _traveller.GetComponent<SphericalMovement>() : null;
        // The traveller is normally pinned to the live globe's surface by SphericalMovement; it has to be
        // let go to cross open space, and is handed back on arrival.
        if (movement != null) movement.enabled = false;

        Vector3 camStart = cam != null ? cam.transform.position : Vector3.zero;
        Quaternion camStartRot = cam != null ? cam.transform.rotation : Quaternion.identity;

        float elapsed = 0f;
        Vector3 previous = start;
        while (elapsed < worldHopSeconds)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / worldHopSeconds));

            // Quadratic bezier through the lifted control point.
            Vector3 a = Vector3.Lerp(start, control, t);
            Vector3 b = Vector3.Lerp(control, end, t);
            Vector3 pos = Vector3.Lerp(a, b, t);

            if (_traveller != null)
            {
                _traveller.position = pos;
                Vector3 heading = pos - previous;
                if (heading.sqrMagnitude > 1e-8f)
                {
                    Vector3 near = (pos - fromCentre).sqrMagnitude <= (pos - toCentre).sqrMagnitude
                        ? fromCentre : toCentre;
                    FaceAlongSurface(near, heading);
                }
            }

            if (cam != null)
            {
                // Out to the wide shot for the first third, hold it, then close on the new globe.
                float outT = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / 0.3f));
                Vector3 camPos = Vector3.Lerp(camStart, watchPos, outT);
                Quaternion camRot = Quaternion.Slerp(camStartRot, watchRot, outT);

                if (t > 0.7f)
                {
                    float inT = Mathf.SmoothStep(0f, 1f, (t - 0.7f) / 0.3f);
                    CameraPoseForLevel(toLevel, out Vector3 arrivePos, out Quaternion arriveRot);
                    camPos = Vector3.Lerp(camPos, arrivePos, inT);
                    camRot = Quaternion.Slerp(camRot, arriveRot, inT);
                }
                cam.transform.SetPositionAndRotation(camPos, camRot);
            }

            previous = pos;
            yield return null;
        }

        if (movement != null)
        {
            movement.enabled = true;
            movement.SetPositionOnSphere(DirectionForLevel(toLevel));
        }
        PlaceTravellerAt(toLevel);   // land it squarely on the marker, upright
    }

    /// <summary>
    /// Frame <paramref name="level"/> in the middle of the shot. This used to aim at the mid-point of the
    /// whole chain, which meant the level you actually cared about could sit anywhere - including off the
    /// edge once the chain grew past a handful of levels.
    /// </summary>
    private IEnumerator PullCameraBack(Camera cam, int level)
    {
        if (cam == null) yield break;

        Vector3 center = _arena.GetCenter();
        CameraPoseForLevel(level, out Vector3 targetPos, out Quaternion targetRot);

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
                Vector3 centre = CentreOf(fromLevel);
                _traveller.position = centre + dir * (_arena.Radius * (1f + surfaceLift));
                FaceAlongSurface(centre, dir - previous);
            }

            // Ride along, so the journey ends with the destination centred and the interactive phase
            // starts from exactly the pose the free-look camera wants to hold.
            if (cam != null)
            {
                Vector3 centre = CentreOf(fromLevel);
                Vector3 camPos = centre + dir * (_arena.Radius * cameraDistanceRadii);
                cam.transform.SetPositionAndRotation(camPos,
                    Quaternion.LookRotation((centre - camPos).normalized, Vector3.up));
            }

            previous = dir;
            yield return null;
        }

        if (movement != null) movement.SetPositionOnSphere(toDir);
    }

    private void BuildUI(string initialHeadline)
    {
        _canvas = UITheme.FindSceneCanvas();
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

        // A band behind the headline so it stays readable against bright water.
        UITheme.CreateImage(_uiRoot.transform, "HeadlineBand", UITheme.RoundedRect,
            new Color(UITheme.DeepWater.r, UITheme.DeepWater.g, UITheme.DeepWater.b, 0.55f),
            new Vector2(0.24f, 0.760f), new Vector2(0.76f, 0.940f));
        _headline = UITheme.CreateText(_uiRoot.transform, "Headline", initialHeadline, 58,
            UITheme.VictoryAccent, new Vector2(0.15f, 0.845f), new Vector2(0.85f, 0.935f), FontStyle.Bold);
        // What the selected level actually asks of you. On the opening map this is the only place the
        // objective appears, so it is not decoration.
        _subhead = UITheme.CreateText(_uiRoot.transform, "Subhead", "", 30,
            new Color(UITheme.Foam.r, UITheme.Foam.g, UITheme.Foam.b, 0.92f),
            new Vector2(0.12f, 0.765f), new Vector2(0.88f, 0.845f));
    }

    private void SetHeadline(string message)
    {
        if (_headline != null) _headline.text = message;
    }

    private void ShowContinueButton()
    {
        if (_uiRoot == null) { _onContinue?.Invoke(_selectedLevel); return; }

        Button btn = null;
        // Named so the key and the click run exactly the same thing - btn is captured, not copied, so it
        // is assigned by the time this can ever be invoked.
        Action dive = () =>
        {
            if (btn != null) btn.interactable = false;
            // Pass the camera framing to the next level so it opens on this exact shot and simply
            // flies down, instead of cutting to a fresh view and asking the player to start again.
            Camera cam = Camera.main;
            if (cam != null && _arena != null)
                LevelTransition.CaptureCamera(cam.transform.position, _arena.GetCenter());
            _interactive = false;   // stop the arrows steering a camera that is about to be handed over
            _onContinue?.Invoke(_selectedLevel);
        };

        btn = UITheme.CreateButton(_uiRoot.transform, "Dive In", UITheme.VictoryAccent,
            new Vector2(0.40f, 0.07f), new Vector2(0.60f, 0.16f), dive);
        SubmitKey.Attach(btn, dive);
        string hint = _highestLevel > 1 ? "\u2190 \u2192  choose level        Space or Enter  dive in" : "Space or Enter";
        UITheme.CreateText(_uiRoot.transform, "KeyHint", hint, 22,
            new Color(UITheme.Foam.r, UITheme.Foam.g, UITheme.Foam.b, 0.7f),
            new Vector2(0.22f, 0.028f), new Vector2(0.78f, 0.066f));
    }

    private void OnDestroy()
    {
        if (_farMaterial != null) Destroy(_farMaterial);
        foreach (GameObject go in _spawned)
            if (go != null) Destroy(go);
        if (_uiRoot != null) Destroy(_uiRoot);
    }
}
