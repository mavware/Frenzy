using UnityEngine;

/// <summary>
/// Spawns AI fish on the globe at various size tiers. Call from GameManager or keep running to maintain population.
/// </summary>
public class FishSpawner : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private GlobeArena globe;
    [SerializeField] private GameObject aiFishPrefab;
    [Tooltip("Assign a FishTierConfig asset to map tiers to visual models. Falls back to Resources/FishTierConfig.")]
    [SerializeField] private FishTierConfig fishTierConfig;

    [Header("Population")]
    [SerializeField] private float respawnDelay = 2f;
    [SerializeField] private bool maintainPopulation = true;

    [Header("Spawn Placement")]
    [Tooltip("Minimum arc distance (world units along the surface) between the player and a newly spawned fish.")]
    [SerializeField] private float minDistanceFromPlayer = 8f;
    [Tooltip("Extra arc distance required for fish big enough to eat the player.")]
    [SerializeField] private float extraDistanceForThreats = 4f;

    private PlayerFish player;
    private int[] tierCounts;
    private int[] currentCounts;
    private int bossTier;
    private bool hasBoss;
    private int currentLevel;
    private float nextRespawnTime;

    public void SetReferences(GlobeArena arena, GameObject prefab)
    {
        globe = arena;
        aiFishPrefab = prefab;
    }

    private void Awake()
    {
        if (globe == null) globe = FindFirstObjectByType<GlobeArena>();
        if (fishTierConfig == null) fishTierConfig = Resources.Load<FishTierConfig>("FishTierConfig");
    }

    private void Start()
    {
        ApplyLevelConfig();
        SpawnAll();
    }

    private void ApplyLevelConfig()
    {
        currentLevel = GameManager.Instance != null ? GameManager.Instance.CurrentLevel : 1;
        bossTier = GameManager.Instance != null ? GameManager.Instance.BossTier : Mathf.Min(3 + currentLevel, 5);
        hasBoss = GameManager.Instance == null || GameManager.Instance.LevelHasBoss;
        tierCounts = GetTierCountsForLevel(currentLevel);
        currentCounts = new int[tierCounts.Length];
    }

    /// <summary>
    /// One boss at top tier; lower tiers scale with level (harder = more fish). A level whose goals never
    /// mention the boss simply stops at the tier below - the water is still full of things that can eat
    /// you, there is just nothing pretending to be the objective.
    /// </summary>
    private int[] GetTierCountsForLevel(int level)
    {
        int[] counts = new int[hasBoss ? bossTier + 1 : bossTier];
        for (int i = 0; i < bossTier; i++)
            counts[i] = 12 + level * 3 - i * 2;
        if (hasBoss) counts[bossTier] = 1;
        return counts;
    }

    private void Update()
    {
        if (!maintainPopulation || aiFishPrefab == null || globe == null) return;
        if (Time.time < nextRespawnTime) return;

        nextRespawnTime = Time.time + respawnDelay;
        TryRespawnOne();
    }

    /// <summary>Spawn initial population for each tier.</summary>
    public void SpawnAll()
    {
        if (globe == null || aiFishPrefab == null || tierCounts == null) return;

        for (int tier = 0; tier < tierCounts.Length; tier++)
        {
            int target = tier < tierCounts.Length ? tierCounts[tier] : 0;
            for (int i = 0; i < target; i++)
                SpawnOne(tier);
        }
    }

    /// <summary>Spawn a single AI fish at the given tier at a random point on the globe.</summary>
    public GameObject SpawnOne(int tier)
    {
        if (globe == null || aiFishPrefab == null) return null;

        Vector3 pos = RandomPointAwayFromPlayer(tier);
        GameObject go = Instantiate(aiFishPrefab, pos, Quaternion.identity);

        Fish f = go.GetComponent<Fish>();
        SphericalMovement sm = go.GetComponent<SphericalMovement>();
        if (f != null)
        {
            f.SetSizeTier(tier);
            if (hasBoss && tier == bossTier)
                f.SetScaleMultiplier(1.5f);
        }
        if (sm != null)
        {
            sm.SetPositionOnSphere((pos - globe.GetCenter()).normalized);
            // Without this every fish inherits the prefab's identity rotation and they all set off along
            // the same world axis, which funnels the whole population into two points. See SetRandomHeading.
            sm.SetRandomHeading();
        }

        ApplyVisual(go, tier);

        // After ApplyVisual: the marker sizes itself off BodyRadius, which is measured from the mesh that
        // call just swapped in.
        if (f != null && hasBoss && tier == bossTier)
            BossMarker.Attach(f);

        // Also after ApplyVisual - the tint takes material instances off the Visual that call just built.
        // Ties go to the player when eating fish, so a same-tier fish is prey.
        if (GameManager.Instance == null || GameManager.Instance.ThreatTinting)
            ThreatTint.Attach(go, tier, tiesArePrey: true);

        if (tier < currentCounts.Length)
            currentCounts[tier]++;

        return go;
    }

    /// <summary>
    /// Picks a surface point that is at least <see cref="minDistanceFromPlayer"/> of arc away from the player,
    /// plus <see cref="extraDistanceForThreats"/> if this fish is big enough to eat the player.
    /// </summary>
    private Vector3 RandomPointAwayFromPlayer(int tier)
    {
        if (player == null) player = FindFirstObjectByType<PlayerFish>();
        if (player == null) return globe.RandomPointOnSurface();

        Fish playerFish = player.GetComponent<Fish>();
        bool isThreat = playerFish == null || tier > playerFish.SizeTier;
        float required = minDistanceFromPlayer + (isThreat ? extraDistanceForThreats : 0f);

        return globe.RandomPointOnSurfaceAwayFrom(player.transform.position, required);
    }

    /// <summary>Replace the placeholder Visual child with the correct fish model for this tier/level.</summary>
    private void ApplyVisual(GameObject go, int tier)
    {
        if (fishTierConfig == null) return;

        GameObject visualPrefab = null;
        float meshScale = 50f;
        Vector3 rotation = new Vector3(-90f, 0f, 0f);
        RuntimeAnimatorController animController = null;

        // Boss gets a unique model per level
        bool isBoss = hasBoss && tier == bossTier;
        if (isBoss)
        {
            var bossEntry = fishTierConfig.GetBossEntry(FishTierConfig.BossSlotForLevel(currentLevel));
            if (bossEntry != null && bossEntry.visualPrefab != null)
            {
                visualPrefab = bossEntry.visualPrefab;
                meshScale = bossEntry.meshScale;
                rotation = bossEntry.visualRotationEuler;
                animController = bossEntry.animatorController;
            }
        }

        // Normal tier (or boss with no entry falls through to tier visuals)
        if (visualPrefab == null)
        {
            var tierEntry = fishTierConfig.GetTierEntry(tier);
            if (tierEntry != null && tierEntry.visualPrefabs != null && tierEntry.visualPrefabs.Length > 0)
            {
                visualPrefab = tierEntry.visualPrefabs[Random.Range(0, tierEntry.visualPrefabs.Length)];
                meshScale = tierEntry.meshScale;
                rotation = tierEntry.visualRotationEuler;
                animController = tierEntry.animatorController;
            }
        }

        if (visualPrefab == null) return; // keep capsule fallback

        // Destroy old Visual child. Destroy() is deferred to the end of the frame, so detach and rename
        // it first - otherwise transform.Find("Visual") (here and in Fish.OrientCapsuleVisual) still
        // returns the doomed placeholder and the new visual never gets its orientation applied.
        Transform oldVisual = go.transform.Find("Visual");
        if (oldVisual != null)
        {
            oldVisual.name = "VisualOld";
            oldVisual.SetParent(null);
            Destroy(oldVisual.gameObject);
        }

        // Instantiate new visual
        GameObject visual = Instantiate(visualPrefab);
        visual.name = "Visual";
        visual.SetActive(true);
        foreach (Transform c in visual.GetComponentsInChildren<Transform>(true))
            c.gameObject.SetActive(true);
        foreach (var r in visual.GetComponentsInChildren<Renderer>(true))
            r.enabled = true;
        // worldPositionStays: false - keep the prefab's local transform instead of inheriting the
        // fish root's (position-dependent) world rotation.
        visual.transform.SetParent(go.transform, false);
        visual.transform.localPosition = Vector3.zero;

        // Apply scale from settings component or config
        var settings = visual.GetComponent<AIFishVisualSettings>();
        float scale = settings != null ? settings.MeshScale : meshScale;
        visual.transform.localScale = Vector3.one * scale;

        // Strip colliders
        foreach (var c in visual.GetComponentsInChildren<Collider>(true))
            Destroy(c);

        // Wire animator. Prefer the controller already on the visual prefab: animation clips bind to bones
        // by transform path and these variants do not share skeletons, so only a controller built from this
        // model's own rig will actually drive it. The tier-wide controller is just a fallback.
        var animator = visual.GetComponent<Animator>();
        if (animator == null || animator.runtimeAnimatorController == null)
        {
            if (animController != null)
            {
                if (animator == null)
                    animator = visual.AddComponent<Animator>();
                animator.runtimeAnimatorController = animController;
            }
        }

        // Apply rotation
        Fish f = go.GetComponent<Fish>();
        Vector3 rot = settings != null ? settings.VisualRotationEuler : rotation;
        visual.transform.localRotation = Quaternion.Euler(rot);
        if (f != null)
        {
            f.SetVisualRotationEuler(rot); // store on the Fish so later code re-applies the same base rotation
            f.RefreshBodyMeasurement();    // contact radius comes from the mesh, which just changed
        }
    }

    private void TryRespawnOne()
    {
        if (tierCounts == null || currentCounts == null) return;
        var all = ActorRegistry.AllFish;
        int[] present = new int[tierCounts.Length];
        for (int i = 0; i < all.Count; i++)
        {
            Fish f = all[i];
            if (f == null || f.IsPlayer) continue;
            if (f.SizeTier < present.Length)
                present[f.SizeTier]++;
        }

        for (int tier = 0; tier < tierCounts.Length; tier++)
        {
            if (hasBoss && tier == bossTier) continue;   // the boss is never replaced
            int target = tierCounts[tier];
            if (present[tier] < target)
            {
                SpawnOne(tier);
                return;
            }
        }
    }
}
