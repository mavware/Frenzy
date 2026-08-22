using UnityEditor;
using UnityEngine;

/// <summary>
/// Points the SoundBank's looping music at a track. The bank is an asset, so the open Editor holds it in
/// memory and would overwrite a hand-edited file - this changes it through the AssetDatabase instead.
///
/// CreateSoundBank deliberately never touches musicTrack (it only manages the effect entries), so the
/// choice made here survives re-running the rest of the sound pipeline.
/// </summary>
public static class SetBackgroundMusic
{
    private const string BankPath = "Assets/Resources/SoundBank.asset";
    private const string TrackPath = "Assets/Resources/Sounds/Background Music 2.mp3";

    [MenuItem("Tools/Frenzy World/Set Background Music")]
    public static void Apply()
    {
        SoundBank bank = AssetDatabase.LoadAssetAtPath<SoundBank>(BankPath);
        if (bank == null)
        {
            Debug.LogWarning($"No sound bank at {BankPath} -- run 'Create Sound Bank' first.");
            return;
        }

        AudioClip track = AssetDatabase.LoadAssetAtPath<AudioClip>(TrackPath);
        if (track == null)
        {
            Debug.LogWarning($"Music track not found: {TrackPath}");
            return;
        }

        if (bank.musicTrack == track)
        {
            Debug.Log($"Background music is already \"{track.name}\" -- nothing to change.");
            return;
        }

        string previous = bank.musicTrack != null ? bank.musicTrack.name : "(none)";
        Undo.RecordObject(bank, "Set Background Music");
        bank.musicTrack = track;
        EditorUtility.SetDirty(bank);
        AssetDatabase.SaveAssets();

        Debug.Log($"Background music: \"{previous}\" -> \"{track.name}\".");
    }
}
