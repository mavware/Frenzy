using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Retunes the mix of sounds that are already in the SoundBank asset: how loud they are, and how long
/// they are allowed to run.
///
/// CreateSoundBank only applies its Defaults table to entries it *adds*, so editing a level for a sound
/// that already exists in the asset does nothing there. This pass writes the listed levels onto the
/// existing entries; every sound not listed keeps whatever it was tuned to.
/// </summary>
public static class SetSoundVolumes
{
    private const string BankPath = "Assets/Resources/SoundBank.asset";

    /// <summary>
    /// Sound -> volume. The dash burst and the swim loop both fire constantly while you play, so they sat
    /// too far forward in the mix and drowned the one-off sounds that actually carry information.
    /// </summary>
    private static readonly Dictionary<GameSound, float> Volumes = new Dictionary<GameSound, float>
    {
        { GameSound.Dash,     0.25f },
        { GameSound.Swimming, 0.07f },
    };

    /// <summary>
    /// Sound -> seconds before the clip is cut short (with a short fade out). The rumble file runs nearly
    /// 7s, but the boss shake it underscores is 0.9s - unshortened it droned on through the explosion and
    /// into the victory card.
    /// </summary>
    private static readonly Dictionary<GameSound, float> MaxSeconds = new Dictionary<GameSound, float>
    {
        { GameSound.Rumble, 1.1f },
    };

    [MenuItem("Tools/Frenzy World/Retune Sound Volumes")]
    public static void ApplyVolumes()
    {
        SoundBank bank = AssetDatabase.LoadAssetAtPath<SoundBank>(BankPath);
        if (bank == null)
        {
            Debug.LogError($"[SetSoundVolumes] No sound bank at {BankPath}. Run Tools > Frenzy World > Create Sound Bank first.");
            return;
        }

        var changed = new List<string>();
        foreach (var pair in Volumes)
        {
            SoundBank.Entry entry = bank.entries?.FirstOrDefault(e => e != null && e.sound == pair.Key);
            if (entry == null)
            {
                Debug.LogWarning($"[SetSoundVolumes] No entry for {pair.Key} in the bank - skipped.");
                continue;
            }
            if (Mathf.Approximately(entry.volume, pair.Value)) continue;

            changed.Add($"{pair.Key} {entry.volume:0.###} -> {pair.Value:0.###}");
            entry.volume = pair.Value;
        }

        foreach (var pair in MaxSeconds)
        {
            SoundBank.Entry entry = bank.entries?.FirstOrDefault(e => e != null && e.sound == pair.Key);
            if (entry == null)
            {
                Debug.LogWarning($"[SetSoundVolumes] No entry for {pair.Key} in the bank - skipped.");
                continue;
            }
            if (Mathf.Approximately(entry.maxSeconds, pair.Value)) continue;

            changed.Add($"{pair.Key} length {(entry.maxSeconds > 0f ? $"{entry.maxSeconds:0.###}s" : "full")} -> {pair.Value:0.###}s");
            entry.maxSeconds = pair.Value;
        }

        if (changed.Count == 0)
        {
            Debug.Log("[SetSoundVolumes] Every listed sound was already at its target volume and length.");
            return;
        }

        EditorUtility.SetDirty(bank);
        AssetDatabase.SaveAssets();
        Debug.Log("[SetSoundVolumes] " + string.Join(", ", changed));
    }
}
