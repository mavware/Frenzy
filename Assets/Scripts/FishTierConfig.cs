using UnityEngine;

/// <summary>
/// Configuration asset that maps size tiers to fish visual prefabs and defines per-level boss models.
/// Create via Assets > Create > Frenzy World > Fish Tier Config.
/// </summary>
[CreateAssetMenu(fileName = "FishTierConfig", menuName = "Frenzy World/Fish Tier Config")]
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
        [Tooltip("Species name shown on the level banner, e.g. \"Arowana\". Leave empty and the prefab " +
            "name is tidied up instead.")]
        public string displayName;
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

    /// <summary>
    /// The boss for a level. Authored levels match exactly; past the last authored one the list cycles,
    /// the way <see cref="WorldThemes.ForLevel"/> does, so a long run keeps naming its bosses instead of
    /// falling through to an anonymous tier fish with a blank banner.
    ///
    /// A level *inside* the authored range with no entry is a genuine gap and still returns null - only
    /// levels past the end wrap. Entries carry their own <c>level</c> field rather than being positional,
    /// so this cannot just index the array.
    /// </summary>
    public BossEntry GetBossEntry(int level)
    {
        if (bossEntries == null || bossEntries.Length == 0) return null;

        foreach (var e in bossEntries)
            if (e != null && e.level == level) return e;

        int highest = 0;
        foreach (var e in bossEntries)
            if (e != null && e.level > highest) highest = e.level;
        if (highest <= 0) return null;

        // Inside the authored range and unmatched: a hole someone left, not the end of the list.
        if (level >= 1 && level <= highest) return null;

        int wrapped = ((level - 1) % highest + highest) % highest + 1;   // negative-safe
        foreach (var e in bossEntries)
            if (e != null && e.level == wrapped) return e;
        return null;
    }

    /// <summary>
    /// Display name for a level's boss, e.g. "Arowana". Falls back to tidying the prefab name so an entry
    /// authored before displayName existed - or a new one someone forgot to name - still reads sensibly.
    /// Returns an empty string when the level has no boss entry at all.
    /// </summary>
    public string GetBossName(int level)
    {
        BossEntry entry = GetBossEntry(level);
        if (entry == null) return string.Empty;
        if (!string.IsNullOrWhiteSpace(entry.displayName)) return entry.displayName;
        return entry.visualPrefab != null ? PrettifyPrefabName(entry.visualPrefab.name) : string.Empty;
    }

    /// <summary>
    /// Which boss entry a level uses. **Bosses belong to globes, not to levels.** A globe spans several
    /// levels and only its last one is a boss fight, so entry 1 is the first region's boss, entry 2 the
    /// second's, and so on - keying them by absolute level instead would hand each region whichever entry
    /// its final level number happened to land on.
    /// </summary>
    public static int BossSlotForLevel(int level) => WorldThemes.WorldIndexForLevel(level) + 1;

    /// <summary>Convenience for callers that only need the name and have no config reference.</summary>
    public static string BossNameForLevel(int level)
    {
        var config = Resources.Load<FishTierConfig>("FishTierConfig");
        return config != null ? config.GetBossName(BossSlotForLevel(level)) : string.Empty;
    }

    /// <summary>"ArowanaFish_01" -> "Arowana Fish". Drops the variant suffix and splits camel case.</summary>
    private static string PrettifyPrefabName(string prefabName)
    {
        if (string.IsNullOrEmpty(prefabName)) return string.Empty;

        // Drop a trailing "_01" style variant number.
        int lastUnderscore = prefabName.LastIndexOf('_');
        if (lastUnderscore > 0 && lastUnderscore < prefabName.Length - 1)
        {
            bool allDigits = true;
            for (int i = lastUnderscore + 1; i < prefabName.Length; i++)
                if (!char.IsDigit(prefabName[i])) { allDigits = false; break; }
            if (allDigits) prefabName = prefabName.Substring(0, lastUnderscore);
        }

        var sb = new System.Text.StringBuilder(prefabName.Length + 4);
        for (int i = 0; i < prefabName.Length; i++)
        {
            char c = prefabName[i];
            if (c == '_') { sb.Append(' '); continue; }
            // Space before a capital that starts a new word, so "FlowerHorn" reads as two words.
            if (i > 0 && char.IsUpper(c) && !char.IsUpper(prefabName[i - 1]) && sb.Length > 0 && sb[sb.Length - 1] != ' ')
                sb.Append(' ');
            sb.Append(c);
        }
        return sb.ToString();
    }
}
