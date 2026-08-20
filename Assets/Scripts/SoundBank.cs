using UnityEngine;

/// <summary>Every sound effect the game can trigger. Add entries here and in the SoundBank asset.</summary>
public enum GameSound
{
    EatFish,
    EatBoss,
    EatBird,
    Grow,
    Dash,
    Jump,
    BounceOffLarger,
    Death,
    LevelComplete,
}

/// <summary>
/// Maps game events to audio clips. Lives at Assets/Resources/SoundBank.asset so both the authored scene
/// and the hierarchy GameManager builds at runtime can load it, the same way FishTierConfig works.
/// Create via Assets > Create > Globe Frenzy > Sound Bank, or Tools > Globe Frenzy > Create Sound Bank.
/// </summary>
[CreateAssetMenu(fileName = "SoundBank", menuName = "Globe Frenzy/Sound Bank")]
public class SoundBank : ScriptableObject
{
    [System.Serializable]
    public class Entry
    {
        public GameSound sound;

        [Tooltip("Clips for this event. One is picked at random per play, so repeats do not sound identical. " +
            "Leave empty to keep the event silent.")]
        public AudioClip[] clips;

        [Range(0f, 1f)]
        public float volume = 1f;

        [Tooltip("Random pitch spread, e.g. 0.08 plays between 0.92x and 1.08x. Keeps rapid repeats " +
            "(eating, dashing) from sounding like a stuck record.")]
        [Range(0f, 0.5f)]
        public float pitchVariation = 0.08f;

        [Tooltip("Minimum seconds between plays of this sound. Stops a single frame-by-frame event from " +
            "stacking dozens of copies. 0 = no limit.")]
        public float minInterval = 0.05f;
    }

    [Tooltip("One entry per sound. Events with no entry (or no clips) play nothing.")]
    public Entry[] entries;

    [Header("Music")]
    [Tooltip("Looping background track. Leave empty for no music.")]
    public AudioClip musicTrack;

    [Tooltip("Music level relative to the sound effects. Music should sit well under them.")]
    [Range(0f, 1f)]
    public float musicVolume = 0.35f;

    [Tooltip("Seconds to fade the music up when it starts, so it does not slam in at full level.")]
    [Range(0f, 10f)]
    public float musicFadeInSeconds = 1.5f;

    /// <summary>Find the entry for a sound, or null if it has none.</summary>
    public Entry GetEntry(GameSound sound)
    {
        if (entries == null) return null;
        foreach (Entry e in entries)
            if (e != null && e.sound == sound) return e;
        return null;
    }
}
