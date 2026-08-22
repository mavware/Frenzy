using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Creates (or repairs) Assets/Resources/SoundBank.asset with one entry per GameSound value, so every
/// event has a slot waiting for a clip. Re-running it adds entries for newly added enum values and leaves
/// existing clip assignments alone.
/// </summary>
public static class CreateSoundBank
{
    private const string ResourcesFolder = "Assets/Resources";
    private const string BankPath = "Assets/Resources/SoundBank.asset";

    /// <summary>
    /// Sensible starting values per sound: how loud, how much pitch spread, how often it may repeat.
    /// Only used for entries this tool adds - to change a level on an entry the asset already has, see
    /// SetSoundVolumes (Tools > Frenzy World > Retune Sound Volumes).
    /// </summary>
    private static readonly Dictionary<GameSound, (float volume, float pitch, float interval)> Defaults =
        new Dictionary<GameSound, (float, float, float)>
        {
            // Fires from a per-frame check and repeats constantly - vary it and rate limit it.
            { GameSound.EatFish,         (0.7f, 0.10f, 0.06f) },
            // One-off payoffs: no pitch wobble, they should sound deliberate and identical every time.
            { GameSound.EatBoss,         (1.0f, 0.00f, 0.50f) },
            { GameSound.EatBird,         (0.7f, 0.10f, 0.06f) },
            { GameSound.Grow,            (0.9f, 0.03f, 0.20f) },
            { GameSound.Dash,            (0.25f, 0.08f, 0.10f) },
            { GameSound.JumpStart,       (0.6f, 0.08f, 0.10f) },
            { GameSound.BounceOffLarger, (0.8f, 0.06f, 0.20f) },
            { GameSound.Death,           (1.0f, 0.00f, 1.00f) },
            { GameSound.LevelComplete,   (1.0f, 0.00f, 1.00f) },
            { GameSound.JumpLand,        (0.7f, 0.06f, 0.10f) },
            { GameSound.Cheer,           (1.0f, 0.00f, 1.00f) },
            { GameSound.Rumble,          (0.9f, 0.00f, 0.50f) },
            // A loop: no pitch wobble (it would drift every restart) and no rate limit.
            { GameSound.Swimming,        (0.07f, 0.00f, 0.00f) },
        };

    /// <summary>
    /// Seconds after which a clip is cut short (with a short fade). Anything not listed plays in full.
    /// The rumble file is nearly 7s but the boss shake it underscores is under a second.
    /// </summary>
    private static readonly Dictionary<GameSound, float> MaxSeconds = new Dictionary<GameSound, float>
    {
        { GameSound.Rumble, 1.1f },
    };

    /// <summary>Base playback speed per sound. Anything not listed plays as recorded.</summary>
    private static readonly Dictionary<GameSound, float> Pitches = new Dictionary<GameSound, float>
    {
        { GameSound.Swimming, 1.6f },   // "sped up" - tune on the asset
    };

    /// <summary>
    /// Clip file (under Assets/Resources/Sounds) per sound, so adding an mp3 and re-running this wires it
    /// up instead of needing a drag into the inspector. Existing assignments are never overwritten.
    /// </summary>
    private static readonly Dictionary<GameSound, string> ClipFiles = new Dictionary<GameSound, string>
    {
        { GameSound.EatFish,   "Eat Fish" },
        { GameSound.JumpStart, "jump start" },
        { GameSound.JumpLand,  "jump finish" },
        { GameSound.Cheer,     "cheer" },
        { GameSound.Rumble,    "rumble" },
        { GameSound.Swimming,  "swimming" },
    };

    private const string SoundsFolder = "Assets/Resources/Sounds";

    [MenuItem("Tools/Frenzy World/Create Sound Bank")]
    public static void CreateOrUpdateSoundBank()
    {
        if (!AssetDatabase.IsValidFolder(ResourcesFolder))
            AssetDatabase.CreateFolder("Assets", "Resources");

        SoundBank bank = AssetDatabase.LoadAssetAtPath<SoundBank>(BankPath);
        bool isNew = bank == null;
        if (isNew)
        {
            bank = ScriptableObject.CreateInstance<SoundBank>();
            bank.entries = Array.Empty<SoundBank.Entry>();
        }

        List<SoundBank.Entry> entries = bank.entries != null
            ? bank.entries.Where(e => e != null).ToList()
            : new List<SoundBank.Entry>();

        int added = 0;
        foreach (GameSound sound in Enum.GetValues(typeof(GameSound)).Cast<GameSound>())
        {
            if (entries.Any(e => e.sound == sound)) continue;

            var entry = new SoundBank.Entry { sound = sound };
            if (Defaults.TryGetValue(sound, out var d))
            {
                entry.volume = d.volume;
                entry.pitchVariation = d.pitch;
                entry.minInterval = d.interval;
            }
            entry.pitch = Pitches.TryGetValue(sound, out float p) ? p : 1f;
            entry.maxSeconds = MaxSeconds.TryGetValue(sound, out float m) ? m : 0f;
            entry.clips = Array.Empty<AudioClip>();
            entries.Add(entry);
            added++;
        }

        // Backfill: entries saved before `pitch` existed read back as 0, and any entry still without a clip
        // gets the matching file if one is sitting in the sounds folder.
        int bound = 0;
        foreach (var entry in entries)
        {
            if (entry.pitch <= 0f)
                entry.pitch = Pitches.TryGetValue(entry.sound, out float p) ? p : 1f;

            bool hasClip = entry.clips != null && entry.clips.Any(c => c != null);
            if (hasClip || !ClipFiles.TryGetValue(entry.sound, out string file)) continue;

            var clip = AssetDatabase.LoadAssetAtPath<AudioClip>($"{SoundsFolder}/{file}.mp3");
            if (clip == null)
            {
                Debug.LogWarning($"[CreateSoundBank] No clip at {SoundsFolder}/{file}.mp3 for {entry.sound}.");
                continue;
            }
            entry.clips = new[] { clip };
            bound++;
        }

        // Keep the asset ordered like the enum so the inspector reads predictably.
        entries = entries.OrderBy(e => (int)e.sound).ToList();
        bank.entries = entries.ToArray();

        if (isNew)
            AssetDatabase.CreateAsset(bank, BankPath);
        else
            EditorUtility.SetDirty(bank);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        int withClips = entries.Count(e => e.clips != null && e.clips.Length > 0 && e.clips.Any(c => c != null));
        Debug.Log($"[CreateSoundBank] {(isNew ? "Created" : "Updated")} {BankPath}: "
            + $"{entries.Count} entries ({added} new, {bound} clips auto-bound), {withClips} with clips assigned. "
            + "Drop AudioClips into the entries you want to hear - empty ones stay silent.");
        Selection.activeObject = bank;
    }
}
