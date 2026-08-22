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

    public int MaxSizeTier => maxSizeTier;
    /// <summary>Whether AI creatures are tinted by threat. Read by the spawners as they build each one.</summary>
    public bool ThreatTinting => threatTinting;
    /// <summary>Local rotation for the player's Visual mesh. Read by the editor's Setup Scene so the
    /// authored scene and the runtime build orient the player the same way.</summary>
    public Vector3 PlayerVisualRotation => playerVisualRotation;
    public int CurrentLevel => _currentLevel;
    public int BossTier => Mathf.Min(bossTierBase + _currentLevel, maxSizeTier);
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

        // The one definition of what a level contains, shared with Tools > Frenzy World > Setup Scene.
        // Every step is find-or-create, so this both builds a scene that loads empty and completes the
        // authored one.
        GlobeSceneBuilder.Build(
            new RuntimeGlobeSceneAssets(waterMaterial, aiFishPrefabForSetup, aiBirdPrefabForSetup),
            new GlobeSceneBuilder.Options { playerVisualRotation = playerVisualRotation });

        var gameUIComponent = GetComponent<GameUI>();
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

        ApplyStylizedSkybox();
    }

    /// <summary>Assign the stylized cosmic skybox (purple/blue/pink gradient + colored stars) so it wraps the scene.</summary>
    private void ApplyStylizedSkybox()
    {
        Shader skyShader = Shader.Find(GlobeSkybox.ShaderName);
        if (skyShader == null) return;
        if (RenderSettings.skybox != null && RenderSettings.skybox.shader != null && RenderSettings.skybox.shader.name == GlobeSkybox.ShaderName)
            return;
        var mat = new Material(skyShader);
        GlobeSkybox.Configure(mat);
        RenderSettings.skybox = mat;
    }

    private void HidePanels()
    {
        if (gameOverPanel != null) gameOverPanel.SetActive(false);
        if (victoryPanel != null) victoryPanel.SetActive(false);
    }

    /// <summary>True when this fish is the level's boss - eating it is what ends the level.</summary>
    public bool IsBoss(Fish fish)
    {
        return fish != null && fish.SizeTier >= BossTier;
    }

    public void OnPlayerAteFish(Fish eaten)
    {
        score++;
        if (!IsBoss(eaten))
        {
            SoundManager.PlayEat(GameSound.EatFish);
            return;
        }

        // No chomp on the bite for the boss - BossDeathSequence plays it, louder, at the moment the boss
        // actually pops. Victory waits for the same cue: camera pans to its face, it shudders, it goes,
        // and only then does the level wrap up. PlayerFish leaves the boss alive for exactly this reason.
        if (bossDeathSequence)
        {
            var sequence = new GameObject("BossDeathSequence").AddComponent<BossDeathSequence>();
            sequence.Play(eaten, Victory);
        }
        else
        {
            BossDeathSequence.PlayBossChomp(BossDeathSequence.DefaultChompVolumeScale);
            Destroy(eaten.gameObject);
            Victory();
        }
    }

    public void OnPlayerAteBird(Bird eaten)
    {
        score++;
    }

    public void OnPlayerDied()
    {
        if (gameEnded) return;
        gameEnded = true;
        if (gameOverPanel == null)
            GetComponent<GameUI>()?.RebuildUI();
        if (gameOverPanel != null)
            gameOverPanel.SetActive(true);
    }

    private void Victory()
    {
        if (gameEnded) return;
        gameEnded = true;
        SoundManager.Play(GameSound.LevelComplete);

        int clearedLevel = _currentLevel;
        _currentLevel++;

        if (showOverworldBetweenLevels)
        {
            // The overworld carries the level-complete beat itself, including its own Continue button.
            var overworld = new GameObject("Overworld").AddComponent<OverworldView>();
            overworld.Play(clearedLevel, _currentLevel, NextLevel);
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
