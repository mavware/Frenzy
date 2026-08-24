using UnityEngine;

/// <summary>
/// The assets and object-lifetime operations a scene build needs, supplied differently depending on who
/// is building.
///
/// The two callers cannot share these: at runtime a prefab comes from <c>Resources</c>, is created with
/// <c>Instantiate</c>, is destroyed at the end of the frame, and gets a per-instance material; in the
/// editor it comes from the <c>AssetDatabase</c>, is created as a prefab link, is destroyed immediately,
/// and must reference a shared material asset or nothing is saved into the scene. Everything *else* about
/// the scene - which objects exist, how they nest, what they are wired to - is the same either way, and
/// lives in <see cref="GlobeSceneBuilder"/>.
/// </summary>
public interface IGlobeSceneAssets
{
    GameObject PlayerVisualPrefab { get; }
    RuntimeAnimatorController PlayerAnimator { get; }
    GameObject AIFishPrefab { get; }
    GameObject AIBirdPrefab { get; }

    GameObject InstantiateVisual(GameObject prefab);
    void DestroyObject(Object obj);

    /// <summary>
    /// Put water on the globe surface, wearing <paramref name="theme"/>. <paramref name="isNew"/> is true
    /// when the renderer was created by this build, so an existing authored material is never overwritten
    /// by a fallback.
    /// </summary>
    void ApplyWaterMaterial(Renderer renderer, bool isNew, WorldTheme theme);

    /// <summary>Put the seafloor material on the ocean floor sphere. Called on every build, not just a new one.</summary>
    void ApplyFloorMaterial(Renderer renderer, WorldTheme theme);

    /// <summary>Put the atmosphere glow on the shell that sits just outside the globe.</summary>
    void ApplyAtmosphereMaterial(Renderer renderer, WorldTheme theme);

    /// <summary>
    /// Put this level's sky in RenderSettings, with the ambient that follows from it. The two callers
    /// differ sharply: runtime tints a Material it owns for the whole session, because writing to the
    /// scene's skybox asset in play mode would dirty it permanently; the editor tints the saved asset,
    /// because a runtime material cannot be referenced from a saved scene.
    /// </summary>
    void ApplySkybox(WorldTheme theme);

    /// <summary>Swap a globe sphere onto the even-UV mesh.</summary>
    void ApplyGlobeMesh(GameObject target);
}

/// <summary>
/// The one definition of what a Frenzy World level contains: globe, player, spawners, camera.
///
/// Both setup paths run this - <c>GameManager</c> on every scene load, and <c>Tools > Frenzy World >
/// Setup Scene</c> when authoring - so a change to the hierarchy is made once instead of once per path
/// plus once in the saved scene.
///
/// Every step is find-or-create, which is what lets one method serve both "build the whole level from
/// nothing" and "patch the authored scene". Values that a designer may reasonably have tuned (globe
/// radius, spawner references) are written only when the object is created; values the game derives
/// (visual scale, camera height, player start) are rewritten every build.
/// </summary>
public static class GlobeSceneBuilder
{
    public const string GlobeName = "Globe";
    public const string WaterVisualName = "GlobeVisual";
    public const string FloorVisualName = "OceanFloorVisual";
    /// <summary>The glow shell just outside the water. Visual only - nothing in gameplay looks for it.</summary>
    public const string AtmosphereVisualName = "GlobeAtmosphere";
    public const string PlayerName = "Player";
    public const string VisualName = "Visual";
    public const string GameManagerName = "GameManager";
    public const string FishSpawnerName = "FishSpawner";
    public const string BirdSpawnerName = "BirdSpawner";

    /// <summary>Scale for a player visual prefab with no <see cref="PlayerVisualSettings"/> of its own.</summary>
    public const float DefaultPlayerMeshScale = 50f;

    /// <summary>
    /// The capsule placeholder's long axis is +Y, so it needs a pitch to lie along the swim direction.
    /// The fish FBXs already import nose = +Z / dorsal = +Y and take the rotation from
    /// <see cref="Options.playerVisualRotation"/> instead.
    /// </summary>
    public static readonly Vector3 CapsuleVisualRotation = new Vector3(-90f, 0f, 0f);

    public class Options
    {
        /// <summary>Local rotation for the player's Visual mesh. Zero suits the fish FBXs.</summary>
        public Vector3 playerVisualRotation = Vector3.zero;

        /// <summary>Radius for a globe this build creates. An existing globe keeps its own radius.</summary>
        public float globeRadius = GlobeArena.DefaultRadius;

        /// <summary>The world this level wears. Never null in practice; the environment step skips if it is.</summary>
        public WorldTheme theme = WorldThemes.Authored;
    }

    /// <summary>Build (or complete) the level in the active scene. Safe to run repeatedly.</summary>
    public static void Build(IGlobeSceneAssets assets, Options options)
    {
        if (assets == null) return;
        options ??= new Options();

        WorldThemes.SetCurrent(options.theme);

        EnsureGameManager();
        GlobeArena arena = BuildGlobe(assets, options);
        Transform player = BuildPlayer(assets, options, arena);
        BuildSpawners(assets, arena);
        BuildCamera(arena, player);
        BuildEnvironment(assets, options);
    }

    /// <summary>
    /// The persistent game object. At runtime this always finds the GameManager that is driving the build;
    /// in the editor it is what puts one in a scene that has none.
    /// </summary>
    public static GameManager EnsureGameManager()
    {
        var manager = Object.FindFirstObjectByType<GameManager>();
        if (manager == null)
            manager = new GameObject(GameManagerName).AddComponent<GameManager>();
        if (manager.GetComponent<GameUI>() == null)
            manager.gameObject.AddComponent<GameUI>();
        return manager;
    }

    private static GlobeArena BuildGlobe(IGlobeSceneAssets assets, Options options)
    {
        var arena = Object.FindFirstObjectByType<GlobeArena>();
        if (arena == null)
        {
            arena = new GameObject(GlobeName).AddComponent<GlobeArena>();
            arena.SetRadius(options.globeRadius);
        }
        Transform globe = arena.transform;

        // Ocean floor: a slightly smaller sphere inside the water surface, so the seabed shows through.
        Transform floor = globe.Find(FloorVisualName);
        if (floor == null)
            floor = CreateGlobeSphere(assets, FloorVisualName, globe).transform;
        // Deliberately outside the create branch, unlike the rule above: the seabed colour is now a
        // derived value like camera height, not something a designer tunes and keeps.
        assets.ApplyFloorMaterial(floor.GetComponent<Renderer>(), options.theme);

        Transform water = globe.Find(WaterVisualName);
        bool waterIsNew = water == null;
        if (waterIsNew)
            water = CreateGlobeSphere(assets, WaterVisualName, globe).transform;
        assets.ApplyWaterMaterial(water.GetComponent<Renderer>(), waterIsNew, options.theme);

        // RIM SCATTER - DISABLED. This block is the only thing that creates the glow shell, so commenting
        // it out is the whole switch: nothing else calls ApplyAtmosphereMaterial, GlobeArena's scaling
        // step simply finds nothing, and the shader is left in place unused.
        //
        // The tidy-up below is part of the disable, not part of the effect: a shell created by an earlier
        // build would otherwise linger in the scene and keep glowing with no code left to own it. Delete
        // it when re-enabling.
        Transform stale = globe.Find(AtmosphereVisualName);
        if (stale != null) assets.DestroyObject(stale.gameObject);

        // Transform air = globe.Find(AtmosphereVisualName);
        // if (air == null)
        //     air = CreateGlobeSphere(assets, AtmosphereVisualName, globe).transform;
        // assets.ApplyAtmosphereMaterial(air.GetComponent<Renderer>(), options.theme);
        // assets.ApplyGlobeMesh(air.gameObject);

        // Both spheres get the even-UV globe mesh. The water samples its UVs from the mesh, and Unity's
        // primitive Sphere pinches those to a point at each pole.
        assets.ApplyGlobeMesh(water.gameObject);
        assets.ApplyGlobeMesh(floor.gameObject);

        arena.UpdateVisualScale();
        return arena;
    }

    /// <summary>
    /// The level's sky and sun. Like BuildCamera this finds rather than creates the light: it is authored
    /// in the scene, and a scene with none should stay that way rather than growing one on load.
    /// </summary>
    private static void BuildEnvironment(IGlobeSceneAssets assets, Options options)
    {
        if (options.theme == null) return;

        assets.ApplySkybox(options.theme);

        Light sun = FindSun();
        if (sun == null) return;
        sun.color = options.theme.lightColor;
        sun.intensity = options.theme.lightIntensity;
    }

    /// <summary>
    /// The scene's directional light. RenderSettings.sun is unassigned in FrenzyWorld.unity, so it is
    /// only a hint - fall back to scanning.
    /// </summary>
    private static Light FindSun()
    {
        if (RenderSettings.sun != null) return RenderSettings.sun;
        foreach (Light light in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
            if (light != null && light.type == LightType.Directional) return light;
        return null;
    }

    private static GameObject CreateGlobeSphere(IGlobeSceneAssets assets, string name, Transform parent)
    {
        GameObject sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        sphere.name = name;
        sphere.transform.SetParent(parent);
        sphere.transform.localPosition = Vector3.zero;
        sphere.transform.localScale = Vector3.one; // GlobeArena.UpdateVisualScale sets scale from radius
        assets.DestroyObject(sphere.GetComponent<Collider>()); // visual only; gameplay is distance checks
        return sphere;
    }

    private static Transform BuildPlayer(IGlobeSceneAssets assets, Options options, GlobeArena arena)
    {
        var existing = Object.FindFirstObjectByType<PlayerFish>();
        GameObject player;
        if (existing != null)
        {
            player = existing.gameObject;
        }
        else
        {
            player = new GameObject(PlayerName);
            player.AddComponent<SphericalMovement>();
            player.AddComponent<Fish>();
            player.AddComponent<PlayerFish>();
        }

        // A bubble trail behind the player. Added every build rather than only on creation, so an
        // authored scene that predates the effect picks it up too.
        if (player.GetComponent<SwimTrail>() == null)
            player.AddComponent<SwimTrail>();

        // The wake on the surface, which is a separate thing from the bubbles in the water above it.
        if (player.GetComponent<RippleWake>() == null)
            player.AddComponent<RippleWake>();

        var fish = player.GetComponent<Fish>();
        if (fish != null && fish.SizeTier < 1)
            fish.SetSizeTier(1);

        PlaceOnEquator(player.transform, arena);
        BuildPlayerVisual(assets, options, player.transform, fish);
        return player.transform;
    }

    private static void PlaceOnEquator(Transform player, GlobeArena arena)
    {
        Vector3 equator = Vector3.right;

        // SphericalMovement only picks up its internal position in Awake, which has not run in the editor.
        // Awake reads the transform, so out of play mode the transform is what to write; in play mode the
        // component is live and owns the position.
        player.position = arena.GetCenter() + equator * arena.Radius;
        if (Application.isPlaying)
        {
            var movement = player.GetComponent<SphericalMovement>();
            if (movement != null)
                movement.SetPositionOnSphere(equator);
        }
    }

    private static void BuildPlayerVisual(IGlobeSceneAssets assets, Options options, Transform player, Fish fish)
    {
        Transform current = player.Find(VisualName);
        GameObject prefab = assets.PlayerVisualPrefab;

        // PlayerVisualSettings rides on the visual prefab and not on the capsule placeholder, so it is the
        // test for "this is already the real fish" - without it every scene load would rebuild a visual
        // that is already correct.
        bool alreadyBuilt = current != null && current.GetComponent<PlayerVisualSettings>() != null;
        if (alreadyBuilt || (current != null && prefab == null))
            return;

        if (current != null)
        {
            // Destroy is deferred to the end of the frame at runtime, so detach and rename first: otherwise
            // transform.Find("Visual") (Fish.OrientCapsuleVisual, PlayerFish.UpdateJumpTilt) would still
            // resolve to the old one for the rest of this frame.
            current.name = VisualName + "Old";
            current.SetParent(null);
            assets.DestroyObject(current.gameObject);
        }

        GameObject visual;
        Vector3 rotation;
        float scale;
        if (prefab != null)
        {
            visual = assets.InstantiateVisual(prefab);
            foreach (Transform child in visual.GetComponentsInChildren<Transform>(true))
                child.gameObject.SetActive(true);
            foreach (Renderer renderer in visual.GetComponentsInChildren<Renderer>(true))
                renderer.enabled = true;
            foreach (Collider collider in visual.GetComponentsInChildren<Collider>(true))
                assets.DestroyObject(collider);

            var settings = visual.GetComponent<PlayerVisualSettings>();
            scale = settings != null ? settings.MeshScale : DefaultPlayerMeshScale;
            rotation = options.playerVisualRotation;
        }
        else
        {
            visual = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            assets.DestroyObject(visual.GetComponent<Collider>());
            scale = 1f;
            rotation = CapsuleVisualRotation;
        }

        visual.name = VisualName;
        visual.SetActive(true);
        visual.transform.SetParent(player, false);
        visual.transform.localPosition = Vector3.zero;
        visual.transform.localRotation = Quaternion.Euler(rotation);
        visual.transform.localScale = Vector3.one * scale;

        if (assets.PlayerAnimator != null)
        {
            var animator = visual.GetComponent<Animator>();
            if (animator == null)
                animator = visual.AddComponent<Animator>();
            animator.runtimeAnimatorController = assets.PlayerAnimator;
        }

        if (fish != null)
        {
            fish.SetVisualRotationEuler(rotation);
            fish.RefreshBodyMeasurement(); // contact radius is measured from the mesh, which just changed
        }
    }

    private static void BuildSpawners(IGlobeSceneAssets assets, GlobeArena arena)
    {
        // References are wired on creation only: an authored spawner may point at a different prefab on
        // purpose, and this runs on every scene load.
        if (Object.FindFirstObjectByType<FishSpawner>() == null)
        {
            var spawner = new GameObject(FishSpawnerName).AddComponent<FishSpawner>();
            spawner.SetReferences(arena, assets.AIFishPrefab);
        }

        if (assets.AIBirdPrefab != null && Object.FindFirstObjectByType<BirdSpawner>() == null)
        {
            var spawner = new GameObject(BirdSpawnerName).AddComponent<BirdSpawner>();
            spawner.SetReferences(arena, assets.AIBirdPrefab);
        }
    }

    private static void BuildCamera(GlobeArena arena, Transform player)
    {
        Camera camera = Object.FindFirstObjectByType<Camera>();
        if (camera == null) return;

        float height = GlobeCamera.HeightForRadius(arena.Radius);
        var globeCamera = camera.GetComponent<GlobeCamera>();
        if (globeCamera == null)
        {
            globeCamera = camera.gameObject.AddComponent<GlobeCamera>();
            globeCamera.SetTargets(player, arena.transform, height);
        }
        else
        {
            // Height is derived from the globe, so it is re-applied rather than trusted.
            globeCamera.SetHeight(height);
        }
    }
}
