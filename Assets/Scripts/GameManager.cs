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
        {
            EnsureGlobeOceanSetup();
            EnsurePlayerVisual();
            EnsurePlayerOnEquator();
            EnsureBirdSpawner();
        }
        var gameUIComponent = GetComponent<GameUI>();
        if (gameUIComponent != null)
            gameUIComponent.ShowLevelFade();

        ApplyStylizedSkybox();
    }

    /// <summary>Assign the stylized cosmic skybox (purple/blue/pink gradient + colored stars) so it wraps the scene.</summary>
    private void ApplyStylizedSkybox()
    {
        Shader skyShader = Shader.Find("Skybox/Stylized Cosmic");
        if (skyShader == null) return;
        if (RenderSettings.skybox != null && RenderSettings.skybox.shader != null && RenderSettings.skybox.shader.name == "Skybox/Stylized Cosmic")
            return;
        var mat = new Material(skyShader);
        mat.SetColor("_TintTop", new Color(0.08f, 0.05f, 0.18f, 1f));
        mat.SetColor("_TintMid", new Color(0.35f, 0.15f, 0.45f, 1f));
        mat.SetColor("_TintHorizon", new Color(0.7f, 0.25f, 0.6f, 1f));
        mat.SetFloat("_StarDensity", 0.5f);
        mat.SetFloat("_StarBrightness", 1.4f);
        mat.SetFloat("_StarSize", 4f);
        mat.SetFloat("_GradientSharpness", 1.5f);
        RenderSettings.skybox = mat;
    }

    /// <summary>When the scene has an existing Globe, ensure it has the ocean surface and ocean floor visuals.</summary>
    private void EnsureGlobeOceanSetup()
    {
        var arena = FindFirstObjectByType<GlobeArena>();
        if (arena == null) return;
        Transform globe = arena.transform;

        if (globe.Find("OceanFloorVisual") == null)
        {
            GameObject floorSphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            floorSphere.name = "OceanFloorVisual";
            floorSphere.transform.SetParent(globe);
            floorSphere.transform.localPosition = Vector3.zero;
            floorSphere.transform.localScale = Vector3.one;
            var floorMat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            floorMat.color = new Color(0.45f, 0.38f, 0.28f);
            floorSphere.GetComponent<Renderer>().material = floorMat;
            Destroy(floorSphere.GetComponent<Collider>());
        }

        Transform waterVisual = globe.Find("GlobeVisual");
        if (waterVisual != null)
        {
            var rend = waterVisual.GetComponent<Renderer>();
            if (rend != null)
            {
                if (waterMaterial != null)
                    rend.material = Instantiate(waterMaterial);
                else if (rend.material.shader == null || !rend.material.shader.name.Contains("Ocean Water"))
                {
                    Shader waterShader = Shader.Find("Universal Render Pipeline/Ocean Water");
                    if (waterShader != null)
                    {
                        var mat = new Material(waterShader);
                        mat.SetColor("_BaseColor", new Color(0.25f, 0.72f, 0.88f, 0.58f));
                        mat.SetColor("_CausticColor", new Color(1f, 0.2f, 0.55f, 1f));
                        mat.SetFloat("_CausticScale", 1.2f);
                        mat.SetFloat("_CausticSpeed", 0.5f);
                        mat.SetFloat("_CausticStrength", 0.45f);
                        mat.SetFloat("_CausticContrast", 2.2f);
                        rend.material = mat;
                    }
                    else
                        Debug.LogWarning("Ocean Water shader not found. Assign a water material (e.g. AureDevGames) on GameManager or add OceanWater.shader.");
                }
            }
        }

        arena.UpdateVisualScale();

        // Camera height proportional to globe size
        var cam = FindFirstObjectByType<Camera>();
        if (cam != null)
        {
            var gc = cam.GetComponent<GlobeCamera>();
            if (gc != null)
                gc.SetHeight(GlobeCamera.HeightForRadius(arena.Radius));
        }
    }

    private const float DefaultPlayerMeshScale = 50f;

    private static float GetPlayerVisualScale(GameObject visual)
    {
        var settings = visual.GetComponent<PlayerVisualSettings>();
        return settings != null ? settings.MeshScale : DefaultPlayerMeshScale;
    }

    /// <summary>When the scene has an existing Player, replace its Visual child with PlayerVisual prefab (AngelFish_04) if present in Resources.</summary>
    private void EnsurePlayerVisual()
    {
        var player = FindFirstObjectByType<PlayerFish>();
        if (player == null) return;
        GameObject visualPrefab = Resources.Load<GameObject>("PlayerVisual");
        if (visualPrefab == null) return;

        // Destroy() is deferred to the end of the frame: detach and rename first so transform.Find("Visual")
        // (in Fish.OrientCapsuleVisual / PlayerFish.UpdateJumpTilt) resolves to the new visual, not the old one.
        Transform oldVisual = player.transform.Find("Visual");
        if (oldVisual != null)
        {
            oldVisual.name = "VisualOld";
            oldVisual.SetParent(null);
            Destroy(oldVisual.gameObject);
        }

        GameObject pVisual = Instantiate(visualPrefab);
        pVisual.name = "Visual";
        pVisual.SetActive(true);
        foreach (Transform c in pVisual.GetComponentsInChildren<Transform>(true))
            c.gameObject.SetActive(true);
        foreach (var r in pVisual.GetComponentsInChildren<Renderer>(true))
            r.enabled = true;
        pVisual.transform.SetParent(player.transform, false);
        pVisual.transform.localPosition = Vector3.zero;
        pVisual.transform.localRotation = Quaternion.Euler(playerVisualRotation);
        float scale = GetPlayerVisualScale(pVisual);
        pVisual.transform.localScale = Vector3.one * scale;
        foreach (var c in pVisual.GetComponentsInChildren<Collider>(true))
            Destroy(c);

        // Ensure swim animation plays: add Animator and assign controller from Resources if present.
        var animator = pVisual.GetComponent<Animator>();
        if (animator == null)
            animator = pVisual.AddComponent<Animator>();
        var controller = Resources.Load<RuntimeAnimatorController>("PlayerFishAnimator");
        if (controller != null)
            animator.runtimeAnimatorController = controller;

        var playerFish = player.GetComponent<Fish>();
        if (playerFish != null)
        {
            playerFish.SetVisualRotationEuler(playerVisualRotation);
            playerFish.RefreshBodyMeasurement(); // contact radius comes from the mesh, which just changed
        }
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

    private void EnsureBirdSpawner()
    {
        if (aiBirdPrefabForSetup == null) return;
        if (FindFirstObjectByType<BirdSpawner>() != null) return;
        var arena = FindFirstObjectByType<GlobeArena>();
        if (arena == null) return;
        GameObject birdSpawnerObj = new GameObject("BirdSpawner");
        var birdSpawner = birdSpawnerObj.AddComponent<BirdSpawner>();
        birdSpawner.SetReferences(arena, aiBirdPrefabForSetup);
    }

    private void HidePanels()
    {
        if (gameOverPanel != null) gameOverPanel.SetActive(false);
        if (victoryPanel != null) victoryPanel.SetActive(false);
    }

    public void OnPlayerAteFish(Fish eaten)
    {
        score++;
        bool isBoss = eaten.SizeTier >= BossTier;
        SoundManager.Play(isBoss ? GameSound.EatBoss : GameSound.EatFish);
        if (isBoss)
            Victory();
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

    private void CreateRuntimeSetup()
    {
        // Globe
        GameObject globeObj = new GameObject("Globe");
        var arena = globeObj.AddComponent<GlobeArena>();
        arena.SetRadius(10f);

        // Ocean floor (smaller sphere inside, so it sits just under the water surface)
        GameObject floorSphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        floorSphere.name = "OceanFloorVisual";
        floorSphere.transform.SetParent(globeObj.transform);
        floorSphere.transform.localPosition = Vector3.zero;
        floorSphere.transform.localScale = Vector3.one; // GlobeArena.UpdateVisualScale() sets scale from radius & floor depth
        var floorMat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        floorMat.color = new Color(0.45f, 0.38f, 0.28f); // sand/seafloor
        floorSphere.GetComponent<Renderer>().material = floorMat;
        Object.Destroy(floorSphere.GetComponent<Collider>()); // visual only; gameplay uses water surface

        // Water surface (globe)
        GameObject sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        sphere.name = "GlobeVisual";
        sphere.transform.SetParent(globeObj.transform);
        sphere.transform.localPosition = Vector3.zero;
        sphere.transform.localScale = Vector3.one * (arena.Radius * 2f);
        Material globeMat;
        if (waterMaterial != null)
            globeMat = Instantiate(waterMaterial);
        else
        {
            Shader waterShader = Shader.Find("Universal Render Pipeline/Ocean Water");
            globeMat = waterShader != null ? new Material(waterShader) : new Material(Shader.Find("Universal Render Pipeline/Lit"));
            if (waterShader != null)
            {
                globeMat.SetColor("_BaseColor", new Color(0.25f, 0.72f, 0.88f, 0.58f));
                globeMat.SetColor("_CausticColor", new Color(1f, 0.2f, 0.55f, 1f));
                globeMat.SetFloat("_CausticScale", 1.2f);
                globeMat.SetFloat("_CausticSpeed", 0.5f);
                globeMat.SetFloat("_CausticStrength", 0.45f);
                globeMat.SetFloat("_CausticContrast", 2.2f);
            }
            else
                globeMat.color = new Color(0.15f, 0.25f, 0.45f);
        }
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
        GameObject pVisual;
        GameObject visualPrefab = Resources.Load<GameObject>("PlayerVisual");
        if (visualPrefab != null)
        {
            pVisual = Instantiate(visualPrefab);
            pVisual.name = "Visual";
            pVisual.SetActive(true);
            foreach (Transform c in pVisual.GetComponentsInChildren<Transform>(true))
                c.gameObject.SetActive(true);
            foreach (var r in pVisual.GetComponentsInChildren<Renderer>(true))
                r.enabled = true;
            foreach (var c in pVisual.GetComponentsInChildren<Collider>(true))
                Destroy(c);
        }
        else
        {
            pVisual = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            pVisual.name = "Visual";
            Destroy(pVisual.GetComponent<Collider>());
        }
        // The fish models already import nose = +Z; the capsule fallback's long axis is +Y, so only it
        // needs the -90 pitch to lie along the swim direction.
        Vector3 visualRotation = visualPrefab != null ? playerVisualRotation : new Vector3(-90f, 0f, 0f);
        pVisual.transform.SetParent(player.transform, false);
        pVisual.transform.localPosition = Vector3.zero;
        pVisual.transform.localRotation = Quaternion.Euler(visualRotation);
        float scale = visualPrefab != null ? GetPlayerVisualScale(pVisual) : 1f;
        pVisual.transform.localScale = Vector3.one * scale;
        playerFishComp.SetVisualRotationEuler(visualRotation);
        playerFishComp.RefreshBodyMeasurement();

        // FishSpawner
        GameObject spawner = new GameObject("FishSpawner");
        var fs = spawner.AddComponent<FishSpawner>();
        fs.SetReferences(arena, aiFishPrefabForSetup);

        // BirdSpawner (if prefab assigned)
        if (aiBirdPrefabForSetup != null)
        {
            GameObject birdSpawnerObj = new GameObject("BirdSpawner");
            var birdSpawner = birdSpawnerObj.AddComponent<BirdSpawner>();
            birdSpawner.SetReferences(arena, aiBirdPrefabForSetup);
        }

        // Camera
        Camera cam = FindFirstObjectByType<Camera>();
        if (cam != null && cam.GetComponent<GlobeCamera>() == null)
        {
            var gc = cam.gameObject.AddComponent<GlobeCamera>();
            gc.SetTargets(player.transform, globeObj.transform, GlobeCamera.HeightForRadius(arena.Radius));
        }
    }
}
