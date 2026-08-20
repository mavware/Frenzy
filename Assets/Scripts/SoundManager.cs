using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Plays one-shot sound effects. Self-bootstrapping: the first SoundManager.Play call creates the
/// singleton and loads Resources/SoundBank, so neither the authored scene nor GameManager's runtime
/// hierarchy has to wire anything up.
///
/// It is DontDestroyOnLoad because level progression reloads the scene (GameManager.Victory increments
/// the level, then NextLevel calls SceneManager.LoadScene). A scene-local AudioSource would be destroyed
/// mid-clip and cut the level-complete sting off; this one rings out across the reload.
///
/// Playback is 2D (spatialBlend 0) - every sound here is a player event, and panning them around a globe
/// camera would add movement without adding information.
/// </summary>
[DefaultExecutionOrder(-100)]
public class SoundManager : MonoBehaviour
{
    private const string BankResourcePath = "SoundBank";

    [SerializeField] private SoundBank bank;
    [Tooltip("Scales every sound effect. 0 mutes them all.")]
    [Range(0f, 1f)]
    [SerializeField] private float masterVolume = 1f;

    private AudioSource _source;
    private AudioSource _musicSource;
    private float _musicFadeStart = -1f;
    private readonly Dictionary<GameSound, float> _lastPlayTime = new Dictionary<GameSound, float>();

    private static SoundManager _instance;
    private static bool _quitting;

    /// <summary>
    /// Reset the statics at the start of every play session. Exiting play mode in the editor fires
    /// OnApplicationQuit, which latches _quitting; without this the next session would find it still true
    /// and silently refuse to play anything. Runs whether or not domain reload is enabled.
    /// </summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        _instance = null;
        _quitting = false;
    }

    public static SoundManager Instance
    {
        get
        {
            if (_quitting) return null;
            if (_instance != null) return _instance;

            _instance = FindFirstObjectByType<SoundManager>();
            if (_instance == null)
            {
                var go = new GameObject("SoundManager");
                _instance = go.AddComponent<SoundManager>();
            }
            return _instance;
        }
    }

    /// <summary>Play a sound effect. Safe to call before any setup and safe when the clip is unassigned.</summary>
    public static void Play(GameSound sound)
    {
        SoundManager manager = Instance;
        if (manager != null) manager.PlaySound(sound);
    }

    /// <summary>Set the overall volume (0-1) for effects and music, e.g. from a settings menu.</summary>
    public static void SetMasterVolume(float volume)
    {
        SoundManager manager = Instance;
        if (manager == null) return;
        manager.masterVolume = Mathf.Clamp01(volume);
        manager.ApplyMusicVolume();
    }

    /// <summary>Start the background track if it is not already going. Safe to call repeatedly.</summary>
    public static void PlayMusic()
    {
        SoundManager manager = Instance;
        if (manager != null) manager.StartMusic();
    }

    public static void StopMusic()
    {
        SoundManager manager = Instance;
        if (manager != null && manager._musicSource != null) manager._musicSource.Stop();
    }

    /// <summary>
    /// Start the music without anything having to ask for it. Scene setup lives in two places (the authored
    /// scene and GameManager's runtime build), so bootstrapping here keeps both working with no wiring.
    /// </summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void BootstrapMusic()
    {
        PlayMusic();
    }

    private void Awake()
    {
        if (_instance != null && _instance != this)
        {
            Destroy(gameObject);
            return;
        }
        _instance = this;
        DontDestroyOnLoad(gameObject);
        EnsureReady();
    }

    /// <summary>
    /// Load the bank and prepare the AudioSource. Called from Awake and again before any play, so a sound
    /// fired before this component's Awake has run still works instead of silently dropping.
    /// </summary>
    private void EnsureReady()
    {
        if (bank == null)
            bank = Resources.Load<SoundBank>(BankResourcePath);

        if (_source == null)
        {
            _source = GetComponent<AudioSource>();
            if (_source == null)
                _source = gameObject.AddComponent<AudioSource>();
            _source.playOnAwake = false;
            _source.loop = false;
            _source.spatialBlend = 0f;   // 2D
        }

        // Music needs its own source: PlayOneShot on the effects source would not loop, and setting a
        // looping clip there would be cut off by the next effect.
        if (_musicSource == null)
        {
            _musicSource = gameObject.AddComponent<AudioSource>();
            _musicSource.playOnAwake = false;
            _musicSource.loop = true;
            _musicSource.spatialBlend = 0f;
            _musicSource.priority = 0;   // never voice-stolen by a burst of effects
        }
    }

    /// <summary>
    /// Begin the looping track. Deliberately a no-op when the same clip is already playing: finishing a
    /// level reloads the scene, and because this object survives that, the music should carry across the
    /// reload rather than restarting from the top each level.
    /// </summary>
    private void StartMusic()
    {
        EnsureReady();
        if (bank == null || _musicSource == null || bank.musicTrack == null) return;
        if (_musicSource.isPlaying && _musicSource.clip == bank.musicTrack) return;

        _musicSource.clip = bank.musicTrack;
        _musicFadeStart = bank.musicFadeInSeconds > 0f ? Time.unscaledTime : -1f;
        ApplyMusicVolume();
        _musicSource.Play();
    }

    private void ApplyMusicVolume()
    {
        if (_musicSource == null || bank == null) return;
        float target = Mathf.Clamp01(bank.musicVolume) * masterVolume;
        if (_musicFadeStart >= 0f && bank.musicFadeInSeconds > 0f)
        {
            float t = Mathf.Clamp01((Time.unscaledTime - _musicFadeStart) / bank.musicFadeInSeconds);
            if (t >= 1f) _musicFadeStart = -1f;
            target *= t;
        }
        _musicSource.volume = target;
    }

    private void Update()
    {
        // Only does work while a fade is in progress.
        if (_musicFadeStart >= 0f) ApplyMusicVolume();
    }

    private void OnApplicationQuit()
    {
        _quitting = true;
    }

    private void PlaySound(GameSound sound)
    {
        EnsureReady();
        if (bank == null || _source == null) return;

        SoundBank.Entry entry = bank.GetEntry(sound);
        if (entry == null || entry.clips == null || entry.clips.Length == 0) return;

        // Rate limit: several of these fire from per-frame checks (TryEat runs every Update).
        if (entry.minInterval > 0f
            && _lastPlayTime.TryGetValue(sound, out float last)
            && Time.unscaledTime - last < entry.minInterval)
            return;
        _lastPlayTime[sound] = Time.unscaledTime;

        AudioClip clip = entry.clips[Random.Range(0, entry.clips.Length)];
        if (clip == null) return;

        _source.pitch = entry.pitchVariation > 0f
            ? 1f + Random.Range(-entry.pitchVariation, entry.pitchVariation)
            : 1f;
        _source.PlayOneShot(clip, Mathf.Clamp01(entry.volume) * masterVolume);
    }
}
