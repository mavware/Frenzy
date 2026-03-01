using UnityEngine;

/// <summary>
/// Spawns birds flying above the globe. Uses bird prefab with SphericalMovement.heightOffset set so they fly above the surface.
/// </summary>
public class BirdSpawner : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private GlobeArena globe;
    [SerializeField] private GameObject birdPrefab;

    [Header("Population")]
    [Tooltip("Target count per tier (tier 0 = smallest).")]
    [SerializeField] private int[] tierCounts = { 10, 6, 3, 1 };

    private int[] currentCounts;

    public void SetReferences(GlobeArena arena, GameObject prefab)
    {
        globe = arena;
        birdPrefab = prefab;
    }

    private void Awake()
    {
        if (globe == null) globe = FindFirstObjectByType<GlobeArena>();
        currentCounts = new int[tierCounts.Length];
    }

    private void Start()
    {
        SpawnAll();
    }

    public void SpawnAll()
    {
        if (globe == null || birdPrefab == null) return;

        for (int tier = 0; tier < tierCounts.Length; tier++)
        {
            int target = tier < tierCounts.Length ? tierCounts[tier] : 0;
            for (int i = 0; i < target; i++)
                SpawnOne(tier);
        }
    }

    public GameObject SpawnOne(int tier)
    {
        if (globe == null || birdPrefab == null) return null;

        Vector3 pos = globe.RandomPointOnSurface();
        Vector3 dir = (pos - globe.GetCenter()).normalized;
        GameObject go = Instantiate(birdPrefab, pos, Quaternion.identity);

        Bird b = go.GetComponent<Bird>();
        SphericalMovement sm = go.GetComponent<SphericalMovement>();
        if (b != null) b.SetSizeTier(tier);
        if (sm != null)
            sm.SetPositionOnSphere(dir);

        if (tier < currentCounts.Length)
            currentCounts[tier]++;

        return go;
    }
}
