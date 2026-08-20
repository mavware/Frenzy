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

    /// <summary>Sensible starting values per sound: how loud, how much pitch spread, how often it may repeat.</summary>
    private static readonly Dictionary<GameSound, (float volume, float pitch, float interval)> Defaults =
        new Dictionary<GameSound, (float, float, float)>
        {
            // Fires from a per-frame check and repeats constantly - vary it and rate limit it.
            { GameSound.EatFish,         (0.7f, 0.10f, 0.06f) },
            // One-off payoffs: no pitch wobble, they should sound deliberate and identical every time.
            { GameSound.EatBoss,         (1.0f, 0.00f, 0.50f) },
            { GameSound.EatBird,         (0.7f, 0.10f, 0.06f) },
            { GameSound.Grow,            (0.9f, 0.03f, 0.20f) },
            { GameSound.Dash,            (0.6f, 0.08f, 0.10f) },
            { GameSound.Jump,            (0.6f, 0.08f, 0.10f) },
            { GameSound.BounceOffLarger, (0.8f, 0.06f, 0.20f) },
            { GameSound.Death,           (1.0f, 0.00f, 1.00f) },
            { GameSound.LevelComplete,   (1.0f, 0.00f, 1.00f) },
        };

    [MenuItem("Tools/Globe Frenzy/Create Sound Bank")]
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
            entry.clips = Array.Empty<AudioClip>();
            entries.Add(entry);
            added++;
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
            + $"{entries.Count} entries ({added} new), {withClips} with clips assigned. "
            + "Drop AudioClips into the entries you want to hear - empty ones stay silent.");
        Selection.activeObject = bank;
    }
}
