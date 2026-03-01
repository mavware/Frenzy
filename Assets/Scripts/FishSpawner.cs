using UnityEngine;

/// <summary>
/// Spawns AI fish on the globe at various size tiers. Call from GameManager or keep running to maintain population.
/// </summary>
public class FishSpawner : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private GlobeArena globe;
    [SerializeField] private GameObject aiFishPrefab;

    [Header("Population")]
    [SerializeField] private float respawnDelay = 2f;
    [SerializeField] private bool maintainPopulation = true;

    private int[] tierCounts;
    private int[] currentCounts;
    private int bossTier;
    private float nextRespawnTime;

    public void SetReferences(GlobeArena arena, GameObject prefab)
    {
        globe = arena;
        aiFishPrefab = prefab;
    }

    private void Awake()
    {
        if (globe == null) globe = FindFirstObjectByType<GlobeArena>();
    }

    private void Start()
    {
        ApplyLevelConfig();
        SpawnAll();
    }

    private void ApplyLevelConfig()
    {
        int level = GameManager.Instance != null ? GameManager.Instance.CurrentLevel : 1;
        bossTier = GameManager.Instance != null ? GameManager.Instance.BossTier : Mathf.Min(3 + level, 5);
        tierCounts = GetTierCountsForLevel(level);
        currentCounts = new int[tierCounts.Length];
    }

    /// <summary>One boss at top tier; lower tiers scale with level (harder = more fish).</summary>
    private int[] GetTierCountsForLevel(int level)
    {
        int[] counts = new int[bossTier + 1];
        for (int i = 0; i < bossTier; i++)
            counts[i] = 12 + level * 3 - i * 2;
        counts[bossTier] = 1;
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

        Vector3 pos = globe.RandomPointOnSurface();
        GameObject go = Instantiate(aiFishPrefab, pos, Quaternion.identity);

        Fish f = go.GetComponent<Fish>();
        SphericalMovement sm = go.GetComponent<SphericalMovement>();
        if (f != null) f.SetSizeTier(tier);
        if (sm != null)
        {
            sm.SetPositionOnSphere((pos - globe.GetCenter()).normalized);
        }

        if (tier < currentCounts.Length)
            currentCounts[tier]++;

        return go;
    }

    private void TryRespawnOne()
    {
        if (tierCounts == null || currentCounts == null) return;
        Fish[] all = FindObjectsByType<Fish>(FindObjectsSortMode.None);
        int[] present = new int[tierCounts.Length];
        foreach (Fish f in all)
        {
            if (f.GetComponent<PlayerFish>() != null) continue;
            if (f.SizeTier < present.Length)
                present[f.SizeTier]++;
        }

        for (int tier = 0; tier < tierCounts.Length; tier++)
        {
            if (tier == bossTier) continue;
            int target = tierCounts[tier];
            if (present[tier] < target)
            {
                SpawnOne(tier);
                return;
            }
        }
    }
}
