using UnityEngine;

/// <summary>
/// Configuration asset that maps size tiers to fish visual prefabs and defines per-level boss models.
/// Create via Assets > Create > Globe Frenzy > Fish Tier Config.
/// </summary>
[CreateAssetMenu(fileName = "FishTierConfig", menuName = "Globe Frenzy/Fish Tier Config")]
public class FishTierConfig : ScriptableObject
{
    [System.Serializable]
    public class TierEntry
    {
        public int tier;
        [Tooltip("Visual prefabs for this tier. A random one is picked per spawn for variety.")]
        public GameObject[] visualPrefabs;
        [Tooltip("Scale applied to the visual mesh (FBX models are often tiny; e.g. 50).")]
        public float meshScale = 50f;
        public Vector3 visualRotationEuler = Vector3.zero;
        public RuntimeAnimatorController animatorController;
    }

    [System.Serializable]
    public class BossEntry
    {
        [Tooltip("Game level this boss appears on (1, 2, 3, ...).")]
        public int level;
        public GameObject visualPrefab;
        public float meshScale = 50f;
        public Vector3 visualRotationEuler = Vector3.zero;
        public RuntimeAnimatorController animatorController;
    }

    [Tooltip("One entry per size tier. Each entry lists the visual prefabs available for that tier.")]
    public TierEntry[] tierEntries;

    [Tooltip("Per-level boss overrides. The boss uses the highest tier but gets a unique model.")]
    public BossEntry[] bossEntries;

    /// <summary>Find the TierEntry for the given tier, or null.</summary>
    public TierEntry GetTierEntry(int tier)
    {
        if (tierEntries == null) return null;
        foreach (var e in tierEntries)
            if (e.tier == tier) return e;
        return null;
    }

    /// <summary>Find the BossEntry for the given level, or null.</summary>
    public BossEntry GetBossEntry(int level)
    {
        if (bossEntries == null) return null;
        foreach (var e in bossEntries)
            if (e.level == level) return e;
        return null;
    }
}
