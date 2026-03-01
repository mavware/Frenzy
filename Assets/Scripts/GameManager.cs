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

    [Header("UI (optional)")]
    [SerializeField] private GameObject gameOverPanel;
    [SerializeField] private GameObject victoryPanel;
    [Tooltip("Assign AI Fish prefab so Restart can recreate the scene if it loads empty.")]
    [SerializeField] private GameObject aiFishPrefabForSetup;

    private bool gameEnded;
    private int score;
    private static int _currentLevel = 1;

    public int MaxSizeTier => maxSizeTier;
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
        if (FindFirstObjectByType<GlobeArena>() == null)
            CreateRuntimeSetup();
        else
            EnsurePlayerOnEquator();
        var gameUIComponent = GetComponent<GameUI>();
        if (gameUIComponent != null)
            gameUIComponent.ShowLevelFade();
    }

    /// <summary>When loading a scene that already has a Globe + Player, put the player on the equator and enable pole restriction.</summary>
    private void EnsurePlayerOnEquator()
    {
        var arena = FindFirstObjectByType<GlobeArena>();
        var player = FindFirstObjectByType<PlayerFish>();
        if (arena == null || player == null) return;
        var movement = player.GetComponent<SphericalMovement>();
        if (movement == null) return;
        movement.SetPositionOnSphere(new Vector3(1f, 0f, 0f)); // equator
        var playerFishComponent = player.GetComponent<Fish>();
        if (playerFishComponent != null && playerFishComponent.SizeTier < 1)
            playerFishComponent.SetSizeTier(1);
    }

    private void HidePanels()
    {
        if (gameOverPanel != null) gameOverPanel.SetActive(false);
        if (victoryPanel != null) victoryPanel.SetActive(false);
    }

    public void OnPlayerAteFish(Fish eaten)
    {
        score++;
        if (eaten.SizeTier >= BossTier)
            Victory();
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
        if (victoryPanel == null)
            GetComponent<GameUI>()?.RebuildUI();
        if (victoryPanel != null)
            victoryPanel.SetActive(true);
        _currentLevel++;
    }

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

    private void CreateRuntimeSetup()
    {
        // Globe
        GameObject globeObj = new GameObject("Globe");
        var arena = globeObj.AddComponent<GlobeArena>();
        arena.SetRadius(10f);

        GameObject sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        sphere.name = "GlobeVisual";
        sphere.transform.SetParent(globeObj.transform);
        sphere.transform.localPosition = Vector3.zero;
        sphere.transform.localScale = Vector3.one * (arena.Radius * 2f);
        var globeMat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        globeMat.color = new Color(0.15f, 0.25f, 0.45f);
        sphere.GetComponent<Renderer>().material = globeMat;

        if (globeObj.GetComponent<GlobeLandmarks>() == null)
            globeObj.AddComponent<GlobeLandmarks>();

        // Player (spawn on equator)
        GameObject player = new GameObject("Player");
        float radius = arena.Radius;
        player.transform.position = new Vector3(radius, 0f, 0f);
        player.AddComponent<SphericalMovement>();
        var playerFishComp = player.AddComponent<Fish>();
        playerFishComp.SetSizeTier(1);
        player.AddComponent<PlayerFish>();
        GameObject pVisual = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        pVisual.name = "Visual";
        pVisual.transform.SetParent(player.transform);
        pVisual.transform.localPosition = Vector3.zero;
        pVisual.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f); // long axis = front/back
        pVisual.transform.localScale = Vector3.one;
        Object.Destroy(pVisual.GetComponent<Collider>());

        // FishSpawner
        GameObject spawner = new GameObject("FishSpawner");
        var fs = spawner.AddComponent<FishSpawner>();
        fs.SetReferences(arena, aiFishPrefabForSetup);

        // Camera
        Camera cam = FindFirstObjectByType<Camera>();
        if (cam != null && cam.GetComponent<GlobeCamera>() == null)
        {
            var gc = cam.gameObject.AddComponent<GlobeCamera>();
            gc.SetTargets(player.transform, globeObj.transform, 25f);
        }
    }
}
