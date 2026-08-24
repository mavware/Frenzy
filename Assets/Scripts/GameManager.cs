using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Manages game state: win (ate largest fish), lose (eaten), score, and UI.
/// </summary>
public class GameManager : MonoBehaviour
{
    public static GameManager Instance { get; private set; }

    [Header("Game Rules")]
    [SerializeField] private int maxSizeTier = 5;
    [Tooltip("Boss tier = min(3 + level, maxSizeTier). One boss per level.")]
    [SerializeField] private int bossTierBase = 3;
    [Tooltip("Show the globe overworld between levels instead of the plain victory panel.")]
    [SerializeField] private bool showOverworldBetweenLevels = true;
    [Tooltip("Open each level zoomed out on the globe with a Dive In button, then fly down to the player. " +
        "Turn off to drop straight into play with the old fade-in level title.")]
    [SerializeField] private bool showLevelStartIntro = true;
    [Tooltip("Tint AI creatures by what they mean to you: warm red for anything big enough to eat you, " +
        "cool green for anything you can eat. Off leaves every model its own colours.")]
    [SerializeField] private bool threatTinting = true;
    [Tooltip("Play the boss death cinematic - camera pan to the boss's face, shudder, explode - before " +
        "the level ends. Off ends the level the instant the boss is eaten.")]
    [SerializeField] private bool bossDeathSequence = true;

    [Header("Testing")]
    [Tooltip("Level to begin on when you press Play. 1 is the normal start; anything higher drops you " +
        "straight into that level, so a later world or boss can be checked without clearing everything " +
        "first. Editor only - a built player always starts at level 1 whatever this says.")]
    [SerializeField] private int startLevel = 1;

    [Header("UI (optional)")]
    [SerializeField] private GameObject gameOverPanel;
    [SerializeField] private GameObject victoryPanel;
    [Tooltip("Assign AI Fish prefab so Restart can recreate the scene if it loads empty.")]
    [SerializeField] private GameObject aiFishPrefabForSetup;
    [Tooltip("Optional: assign AI Bird prefab to spawn birds flying over the globe.")]
    [SerializeField] private GameObject aiBirdPrefabForSetup;
    [Tooltip("Optional: assign a water material (e.g. AureDevGames M_StylizedOceanWater) to use instead of the built-in ocean shader. Leave empty for default.")]
    [SerializeField] private Material waterMaterial;
    [Tooltip("Player fish mesh rotation (Euler). Zero suits the fish FBXs (nose = +Z, dorsal = +Y). " +
        "Adjust if a model faces the wrong way (e.g. (0, 180, 0) to flip nose/tail).")]
    [SerializeField] private Vector3 playerVisualRotation = Vector3.zero;

    private bool gameEnded;
    private int score;
    private static int _currentLevel = 1;
    /// <summary>
    /// The furthest level ever reached, which is a different thing from the level being played. The
    /// overworld lets you go back and replay anything you have cleared, and without this a replay of
    /// level 3 would drag the frontier back to 4 and lock away everything past it.
    /// </summary>
    private static int _highestLevel = 1;

    /// <summary>
    /// Whether this session has already shown its opening map. The overworld opens a session so a player
    /// starting at level 4 can see where they are and pick something else; after that a scene load means
    /// a retry or a level the map already chose, and dropping back to the map would be in the way.
    /// </summary>
    private static bool _shownOpeningMap;

    /// <summary>Statics survive a skipped domain reload, so clear this at the start of every session.</summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        _shownOpeningMap = false;
    }

    public int MaxSizeTier => maxSizeTier;
    /// <summary>Whether AI creatures are tinted by threat. Read by the spawners as they build each one.</summary>
    public bool ThreatTinting => threatTinting;
    /// <summary>Local rotation for the player's Visual mesh. Read by the editor's Setup Scene so the
    /// authored scene and the runtime build orient the player the same way.</summary>
    public Vector3 PlayerVisualRotation => playerVisualRotation;
    private GoalTracker _goals;

    /// <summary>This level's objectives and how far along they are. Never null once a level has loaded.</summary>
    public GoalTracker Goals => _goals;

    public int CurrentLevel => _currentLevel;
    /// <summary>Furthest level reached. Levels above this are locked on the overworld.</summary>
    public int HighestLevel => _highestLevel;
    /// <summary>The world this level wears - its water, sky, seabed, sun and threat tints.</summary>
    public WorldTheme CurrentTheme => WorldThemes.ForLevel(_currentLevel);
    public int BossTier => Mathf.Min(bossTierBase + _currentLevel, maxSizeTier);

    /// <summary>
    /// Whether this level has a boss at all. Driven by the goals: no goal names the boss, no boss spawns.
    /// </summary>
    public bool LevelHasBoss => LevelGoals.RequiresBoss(_currentLevel);
    public int Score => score;
    public bool IsGameOver => gameEnded;

    public void SetUIPanels(GameObject gameOver, GameObject victory)
    {
        gameOverPanel = gameOver;
        victoryPanel = victory;
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        DontDestroyOnLoad(gameObject);

        // After the singleton guard above, so the scene's own GameManager - destroyed on every reload -
        // cannot knock the level back to the start each time a level changes. Application.isEditor rather
        // than #if UNITY_EDITOR so the field is still read in a build and does not warn as unused, while
        // a stray value can never affect a shipped game.
        if (Application.isEditor && startLevel > 1)
        {
            _currentLevel = startLevel;
            // Otherwise starting at level 8 would show every level behind it locked on the overworld.
            _highestLevel = Mathf.Max(_highestLevel, startLevel);
        }

        SceneManager.sceneLoaded += OnSceneLoaded;
        HidePanels();
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        gameEnded = false;
        score = 0;
        gameOverPanel = null;
        victoryPanel = null;
        // Level persists across reloads; FishSpawner will read it in Start
        var gameUI = GetComponent<GameUI>();
        if (gameUI != null)
            gameUI.RebuildUI();
        else
            gameObject.AddComponent<GameUI>();
        HidePanels();

        // Arm this level's objectives before anything can report against them. Meeting them is what ends
        // the level now - "eat the boss" is simply the default goal rather than a rule of its own.
        if (_goals == null) _goals = gameObject.AddComponent<GoalTracker>();
        _goals.Begin(LevelGoals.ForLevel(_currentLevel));
        _goals.Completed += Victory;

        // The one definition of what a level contains, shared with Tools > Frenzy World > Setup Scene.
        // Every step is find-or-create, so this both builds a scene that loads empty and completes the
        // authored one.
        GlobeSceneBuilder.Build(
            new RuntimeGlobeSceneAssets(waterMaterial, aiFishPrefabForSetup, aiBirdPrefabForSetup),
            new GlobeSceneBuilder.Options
            {
                playerVisualRotation = playerVisualRotation,
                theme = CurrentTheme,
            });

        var gameUIComponent = GetComponent<GameUI>();

        // Open on the map, once per session. Not after a retry, and not when the map itself picked this
        // level - LevelTransition.FromOverworld says the player has already chosen and is on their way in.
        if (showOverworldBetweenLevels && !_shownOpeningMap && !LevelTransition.FromOverworld)
        {
            _shownOpeningMap = true;
            var map = new GameObject("Overworld").AddComponent<OverworldView>();
            map.Browse(_currentLevel, GoToLevel);
            return;
        }

        if (showLevelStartIntro)
        {
            // Opens on the whole globe and waits for the player; the banner is part of that shot, so the
            // plain fade-in title is skipped here.
            var intro = new GameObject("LevelStartIntro").AddComponent<LevelStartIntro>();
            intro.Begin(_currentLevel, null);
        }
        else if (gameUIComponent != null)
        {
            gameUIComponent.ShowLevelFade();
        }
    }

    private void HidePanels()
    {
        if (gameOverPanel != null) gameOverPanel.SetActive(false);
        if (victoryPanel != null) victoryPanel.SetActive(false);
    }

    /// <summary>True when this fish is the level's boss - eating it is what ends the level.</summary>
    public bool IsBoss(Fish fish)
    {
        // On a level with no boss nothing is one, whatever tier it happens to be - otherwise a large
        // ordinary fish would trigger the cinematic and the win.
        return LevelHasBoss && fish != null && fish.SizeTier >= BossTier;
    }

    public void OnPlayerAteFish(Fish eaten)
    {
        score++;
        if (!IsBoss(eaten))
        {
            SoundManager.PlayEat(GameSound.EatFish);
            _goals?.Report(GoalVerb.Eat, GoalTarget.Fish);
            return;
        }

        // Only stage the cinematic when the boss really is the finale. On a level whose goal is something
        // else the boss is just the biggest thing in the water, and a full camera pan and explosion
        // mid-level would read as the level ending when it has not.
        bool bossEndsLevel = _goals == null || _goals.WouldComplete(GoalVerb.Eat, GoalTarget.Boss);

        if (!bossEndsLevel)
        {
            SoundManager.PlayEat(GameSound.EatFish);
            Destroy(eaten.gameObject);
            _goals?.Report(GoalVerb.Eat, GoalTarget.Boss);
            return;
        }

        // No chomp on the bite for the boss - BossDeathSequence plays it, louder, at the moment the boss
        // actually pops. Victory waits for the same cue: camera pans to its face, it shudders, it goes,
        // and only then does the level wrap up. PlayerFish leaves the boss alive for exactly this reason.
        if (bossDeathSequence)
        {
            var sequence = new GameObject("BossDeathSequence").AddComponent<BossDeathSequence>();
            sequence.Play(eaten, () => _goals?.Report(GoalVerb.Eat, GoalTarget.Boss));
        }
        else
        {
            BossDeathSequence.PlayBossChomp(BossDeathSequence.DefaultChompVolumeScale);
            Destroy(eaten.gameObject);
            _goals?.Report(GoalVerb.Eat, GoalTarget.Boss);
        }
    }

    public void OnPlayerAteBird(Bird eaten)
    {
        score++;
        _goals?.Report(GoalVerb.Eat, GoalTarget.Bird);
    }

    /// <summary>The player grew a size tier. Reported by PlayerFish, which is where growth happens.</summary>
    public void OnPlayerGrew()
    {
        _goals?.Report(GoalVerb.Grow, GoalTarget.Self);
    }

    /// <summary>The player landed on something bigger and bounced instead of dying.</summary>
    public void OnPlayerBounced(Fish larger)
    {
        _goals?.Report(GoalVerb.BounceOn, IsBoss(larger) ? GoalTarget.Boss : GoalTarget.Fish);
    }

    public void OnPlayerDied()
    {
        if (gameEnded) return;
        gameEnded = true;
        _goals?.Stop();   // no survive ticks once the level is over

        // Dying lands on the same overworld that clearing a level does. It used to be a card whose only
        // way out was "retry this level", which made death the one outcome you could not choose your way
        // out of - and left two different screens doing the same job.
        if (showOverworldBetweenLevels)
        {
            var map = new GameObject("Overworld").AddComponent<OverworldView>();
            map.Browse(_currentLevel, GoToLevel, "Eaten", "Something bigger got there first.");
            return;
        }

        if (gameOverPanel == null)
            GetComponent<GameUI>()?.RebuildUI();
        if (gameOverPanel != null)
            gameOverPanel.SetActive(true);
    }

    private void Victory()
    {
        if (gameEnded) return;
        gameEnded = true;
        _goals?.Stop();
        SoundManager.Play(GameSound.LevelComplete);

        int clearedLevel = _currentLevel;
        _currentLevel++;
        _highestLevel = Mathf.Max(_highestLevel, _currentLevel);

        if (showOverworldBetweenLevels)
        {
            // The overworld carries the level-complete beat itself, including its own Continue button.
            var overworld = new GameObject("Overworld").AddComponent<OverworldView>();
            // The overworld hands back which level to play, not just "go on" - you can pick an earlier one.
            overworld.Play(clearedLevel, _currentLevel, GoToLevel);
            return;
        }

        if (victoryPanel == null)
            GetComponent<GameUI>()?.RebuildUI();
        if (victoryPanel != null)
            victoryPanel.SetActive(true);
    }

    /// <summary>
    /// Replay the level the player just died on. The level counter is static so it survives the reload -
    /// being eaten costs you your progress through this level, not the whole run.
    /// </summary>
    public void RetryLevel()
    {
        Time.timeScale = 1f;
        SceneManager.LoadScene(SceneManager.GetActiveScene().name);
    }

    /// <summary>Start the whole game over from level 1. Not what dying does - see RetryLevel.</summary>
    public void Restart()
    {
        Time.timeScale = 1f;
        _currentLevel = 1;
        _highestLevel = 1;
        _shownOpeningMap = false;   // a fresh run gets the opening map again
        SceneManager.LoadScene(SceneManager.GetActiveScene().name);
    }

    /// <summary>
    /// Play a specific level, as chosen on the overworld. Clamped to what has actually been reached, so
    /// this can never be used to skip ahead - and it leaves <see cref="HighestLevel"/> alone, so going
    /// back to replay an early level costs nothing.
    /// </summary>
    public void GoToLevel(int level)
    {
        Time.timeScale = 1f;
        _currentLevel = Mathf.Clamp(level, 1, _highestLevel);
        SceneManager.LoadScene(SceneManager.GetActiveScene().name);
    }

    public void NextLevel()
    {
        Time.timeScale = 1f;
        SceneManager.LoadScene(SceneManager.GetActiveScene().name);
    }

    public void Quit()
    {
        Application.Quit();
#if UNITY_EDITOR
        if (Application.isEditor)
            UnityEditor.EditorApplication.isPlaying = false;
#endif
    }

    private void OnDestroy()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        if (Instance == this)
            Instance = null;
    }
}
