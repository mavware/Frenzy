using UnityEngine;

/// <summary>
/// Spawns birds flying above the globe. Uses bird prefab with SphericalMovement.heightOffset set so they fly above the surface.
/// </summary>
public class BirdSpawner : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private GlobeArena globe;
    [SerializeField] private GameObject birdPrefab;
    [Tooltip("Bird model prefabs. Leave empty to load everything under Resources/BirdVisuals. " +
        "A random one is picked per spawn, so extra species just need a prefab in that folder.")]
    [SerializeField] private GameObject[] birdVisualPrefabs;
    [Tooltip("Animator controller for the bird models. Leave empty to load Resources/BirdAnimators/SparrowAnimator.")]
    [SerializeField] private RuntimeAnimatorController birdAnimator;

    [Header("Population")]
    [Tooltip("Target count per tier (tier 0 = smallest). A tier here is half a step above the fish tier of " +
        "the same number - see Bird.TierOffset - so birds never match a fish for size.")]
    [SerializeField] private int[] tierCounts = { 10, 6, 3, 1 };

    [Header("Spawn Placement")]
    [Tooltip("Minimum arc distance (world units along the surface) between the player and a newly spawned bird.")]
    [SerializeField] private float minDistanceFromPlayer = 8f;

    private PlayerFish player;
    private int[] currentCounts;

    public void SetReferences(GlobeArena arena, GameObject prefab)
    {
        globe = arena;
        birdPrefab = prefab;
    }

    private void Awake()
    {
        if (globe == null) globe = FindFirstObjectByType<GlobeArena>();
        if (birdVisualPrefabs == null || birdVisualPrefabs.Length == 0)
            birdVisualPrefabs = Resources.LoadAll<GameObject>("BirdVisuals");
        if (birdAnimator == null)
            birdAnimator = Resources.Load<RuntimeAnimatorController>("BirdAnimators/SparrowAnimator");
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

        Vector3 pos = RandomPointAwayFromPlayer();
        Vector3 dir = (pos - globe.GetCenter()).normalized;
        GameObject go = Instantiate(birdPrefab, pos, Quaternion.identity);

        Bird b = go.GetComponent<Bird>();
        SphericalMovement sm = go.GetComponent<SphericalMovement>();
        if (b != null) b.SetSizeTier(tier);
        if (sm != null)
        {
            sm.SetPositionOnSphere(dir);
            sm.SetRandomHeading();   // same reason as FishSpawner - see SphericalMovement.SetRandomHeading
        }

        ApplyVisual(go);

        // A bird ranks half a tier above its number (Bird.TierOffset), so it is always one or the other:
        // a tier-N bird is a threat to a tier-N player and prey to a tier-N+1 one.
        if (GameManager.Instance == null || GameManager.Instance.ThreatTinting)
            ThreatTint.Attach(go, tier + Bird.TierOffset);

        if (tier < currentCounts.Length)
            currentCounts[tier]++;

        return go;
    }

    /// <summary>Picks a surface point at least <see cref="minDistanceFromPlayer"/> of arc away from the player.</summary>
    private Vector3 RandomPointAwayFromPlayer()
    {
        if (player == null) player = FindFirstObjectByType<PlayerFish>();
        if (player == null) return globe.RandomPointOnSurface();

        return globe.RandomPointOnSurfaceAwayFrom(player.transform.position, minDistanceFromPlayer);
    }

    /// <summary>
    /// Replace the placeholder capsule Visual with a bird model. Mirrors FishSpawner.ApplyVisual, including
    /// the deferred-Destroy handling: Destroy() only takes effect at end of frame, so the old child is
    /// detached and renamed first or transform.Find("Visual") would still resolve to it.
    /// </summary>
    private void ApplyVisual(GameObject go)
    {
        if (birdVisualPrefabs == null || birdVisualPrefabs.Length == 0) return;

        GameObject visualPrefab = birdVisualPrefabs[Random.Range(0, birdVisualPrefabs.Length)];
        if (visualPrefab == null) return;

        Transform oldVisual = go.transform.Find("Visual");
        if (oldVisual != null)
        {
            oldVisual.name = "VisualOld";
            oldVisual.SetParent(null);
            Destroy(oldVisual.gameObject);
        }

        GameObject visual = Instantiate(visualPrefab);
        visual.name = "Visual";
        visual.SetActive(true);
        foreach (Transform c in visual.GetComponentsInChildren<Transform>(true))
            c.gameObject.SetActive(true);
        foreach (var r in visual.GetComponentsInChildren<Renderer>(true))
            r.enabled = true;

        // worldPositionStays: false - keep the prefab's local transform, not the bird root's world rotation.
        visual.transform.SetParent(go.transform, false);
        visual.transform.localPosition = Vector3.zero;

        var settings = visual.GetComponent<BirdVisualSettings>();
        visual.transform.localScale = Vector3.one * (settings != null ? settings.MeshScale : 50f);

        foreach (var c in visual.GetComponentsInChildren<Collider>(true))
            Destroy(c);

        if (birdAnimator != null)
        {
            var animator = visual.GetComponent<Animator>();
            if (animator == null)
                animator = visual.AddComponent<Animator>();
            animator.runtimeAnimatorController = birdAnimator;

            // Bursts of wing beats separated by glides, rather than flapping non-stop.
            if (go.GetComponent<BirdFlapCycle>() == null)
                go.AddComponent<BirdFlapCycle>();
        }

        Vector3 rot = settings != null ? settings.VisualRotationEuler : Vector3.zero;
        visual.transform.localRotation = Quaternion.Euler(rot);

        Bird bird = go.GetComponent<Bird>();
        if (bird != null)
        {
            bird.SetVisualRotationEuler(rot);
            bird.RefreshBodyMeasurement(); // contact radius comes from the mesh, which just changed
        }
    }
}
