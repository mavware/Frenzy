using System.Collections;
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
    private const string MutedPrefsKey = "FrenzyWorld.Muted";

    [SerializeField] private SoundBank bank;
    [Tooltip("Scales every sound effect. 0 mutes them all.")]
    [Range(0f, 1f)]
    [SerializeField] private float masterVolume = 1f;

    private AudioSource _source;
    private AudioSource _musicSource;
    private AudioSource _loopSource;
    /// <summary>Sources for clips with a maxSeconds cutoff - PlayOneShot cannot be stopped, so those need their own.</summary>
    private readonly List<AudioSource> _timedSources = new List<AudioSource>();
    private GameSound _loopingSound;
    private float _musicFadeStart = -1f;
    private readonly Dictionary<GameSound, float> _lastPlayTime = new Dictionary<GameSound, float>();

    private static SoundManager _instance;
    private static bool _quitting;
    private static bool _muted;
    private static bool _mutedLoaded;

    /// <summary>
    /// Master mute, toggled with M or from the pause menu. Kept static and in PlayerPrefs so it survives
    /// the scene reload every level change does, and so callers can read it before the manager exists.
    /// </summary>
    public static bool IsMuted
    {
        get
        {
            if (!_mutedLoaded)
            {
                _muted = PlayerPrefs.GetInt(MutedPrefsKey, 0) != 0;
                _mutedLoaded = true;
            }
            return _muted;
        }
    }

    /// <summary>Mute or unmute everything. Music follows immediately; effects pick it up on their next play.</summary>
    public static void SetMuted(bool muted)
    {
        _muted = muted;
        _mutedLoaded = true;
        PlayerPrefs.SetInt(MutedPrefsKey, muted ? 1 : 0);

        SoundManager manager = _quitting ? null : _instance;
        if (manager == null) return;
        manager.ApplyMusicVolume();
        // Kill a running loop now rather than leaving it audible until its caller next refreshes the
        // volume. Unmuting needs nothing: whatever owns the loop asks for it again every frame.
        if (muted && manager._loopSource != null) manager._loopSource.Stop();
    }

    public static void ToggleMute() => SetMuted(!IsMuted);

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
        _mutedLoaded = false;   // re-read the saved preference next time it is asked for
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

    /// <summary>
    /// Play a sound effect. Safe to call before any setup and safe when the clip is unassigned.
    ///
    /// <paramref name="volumeScale"/> multiplies the bank's authored level for this one play, for moments
    /// that want more weight than the everyday version of the same sound (the boss chomp is the ordinary
    /// eat sound pushed well past its usual level). Above 1 it amplifies, so keep it modest.
    /// </summary>
    public static void Play(GameSound sound, float volumeScale = 1f)
    {
        SoundManager manager = Instance;
        if (manager != null) manager.PlaySound(sound, volumeScale);
    }

    /// <summary>
    /// True when this sound actually has a clip behind it. Lets callers fall back to a stand-in rather
    /// than playing silence -- e.g. the boss chomp uses the ordinary eat sound until EatBoss is filled in.
    /// </summary>
    public static bool HasClips(GameSound sound)
    {
        SoundManager manager = Instance;
        if (manager == null) return false;
        manager.EnsureReady();
        SoundBank.Entry entry = manager.bank != null ? manager.bank.GetEntry(sound) : null;
        return entry != null && entry.clips != null && entry.clips.Length > 0;
    }

    /// <summary>
    /// The sound of eating something: always the chomp, plus a more specific sting layered on top when the
    /// bank actually has a clip for it. Only EatFish is filled in today, so every meal chomps and each
    /// sting starts sounding the moment someone assigns it - no code change needed.
    /// </summary>
    public static void PlayEat(GameSound sting, float volumeScale = 1f)
    {
        Play(GameSound.EatFish, volumeScale);
        // The sting plays at its own authored level: it is written for that moment and does not want the
        // chomp's boost on top.
        if (sting != GameSound.EatFish && HasClips(sting))
            Play(sting);
    }

    /// <summary>
    /// Start or stop a continuously looping effect - a sound tied to a state rather than an event, like
    /// swimming. Safe and cheap to call every frame: it only touches the AudioSource when something
    /// actually changes.
    /// </summary>
    public static void SetLoop(GameSound sound, bool active)
    {
        SoundManager manager = Instance;
        if (manager != null) manager.SetLoopingSound(sound, active);
    }

    /// <summary>Stop whatever loop is running, whichever sound it is.</summary>
    public static void StopLoop()
    {
        SoundManager manager = Instance;
        if (manager != null && manager._loopSource != null) manager._loopSource.Stop();
    }

    /// <summary>The authored master level, or zero while muted. Every play path scales by this.</summary>
    private float EffectiveVolume => IsMuted ? 0f : masterVolume;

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

        // Looping effects need their own source too, for the same reason music does - and separate from
        // music so a loop starting or stopping never disturbs the track.
        if (_loopSource == null)
        {
            _loopSource = gameObject.AddComponent<AudioSource>();
            _loopSource.playOnAwake = false;
            _loopSource.loop = true;
            _loopSource.spatialBlend = 0f;   // 2D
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
        float target = Mathf.Clamp01(bank.musicVolume) * EffectiveVolume;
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

    private void SetLoopingSound(GameSound sound, bool active)
    {
        EnsureReady();
        if (_loopSource == null) return;

        if (!active)
        {
            // Only stop the loop that asked to stop, so two callers cannot cut each other off.
            if (_loopSource.isPlaying && _loopingSound == sound)
                _loopSource.Stop();
            return;
        }

        if (bank == null || IsMuted) return;
        SoundBank.Entry entry = bank.GetEntry(sound);
        if (entry == null || entry.clips == null || entry.clips.Length == 0) return;

        AudioClip clip = entry.clips[0];   // a loop is one clip; picking at random would pop on restart
        if (clip == null) return;

        // Volume and pitch are refreshed every call so master volume changes take effect mid-loop.
        _loopSource.volume = Mathf.Clamp01(entry.volume) * EffectiveVolume;
        _loopSource.pitch = SoundBank.PitchOf(entry);

        if (_loopSource.isPlaying && _loopSource.clip == clip) return;

        _loopingSound = sound;
        _loopSource.clip = clip;
        _loopSource.Play();
    }

    private void PlaySound(GameSound sound, float volumeScale)
    {
        if (IsMuted) return;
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

        float basePitch = SoundBank.PitchOf(entry);
        float pitch = entry.pitchVariation > 0f
            ? basePitch + Random.Range(-entry.pitchVariation, entry.pitchVariation)
            : basePitch;
        // The authored level is clamped to its 0-1 range first, then scaled -- so a caller asking to be
        // loud gets it, while a bank entry can never exceed its own slider. Capped at 2 so a bad scale
        // cannot blow the mix out.
        float volume = Mathf.Min(Mathf.Clamp01(entry.volume) * EffectiveVolume * Mathf.Max(0f, volumeScale), 2f);

        // A clip that outlasts the moment it plays for gets cut short. PlayOneShot has no handle to stop,
        // so those clips go on their own source instead of the shared one.
        if (entry.maxSeconds > 0f && entry.maxSeconds < clip.length / Mathf.Max(pitch, 0.0001f))
        {
            AudioSource timed = GetTimedSource();
            timed.clip = clip;
            timed.pitch = pitch;
            timed.volume = volume;
            timed.Play();
            StartCoroutine(StopAfter(timed, entry.maxSeconds));
            return;
        }

        _source.pitch = pitch;
        _source.PlayOneShot(clip, volume);
    }

    /// <summary>A free source from the cutoff pool, growing it only when every existing one is busy.</summary>
    private AudioSource GetTimedSource()
    {
        foreach (AudioSource s in _timedSources)
            if (s != null && !s.isPlaying) return s;

        var source = gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.loop = false;
        source.spatialBlend = 0f;   // 2D, like every other source here
        _timedSources.Add(source);
        return source;
    }

    /// <summary>
    /// Let a clip run for <paramref name="seconds"/> then stop it, fading the tail so the cut does not
    /// click. Unscaled time throughout: audio plays in real seconds whether or not the game is paused.
    /// </summary>
    private IEnumerator StopAfter(AudioSource source, float seconds)
    {
        float startVolume = source.volume;
        float fade = Mathf.Min(0.3f, seconds * 0.4f);
        float end = Time.unscaledTime + seconds;

        while (source != null && source.isPlaying && Time.unscaledTime < end)
        {
            float remaining = end - Time.unscaledTime;
            if (fade > 0f && remaining < fade)
                source.volume = startVolume * (remaining / fade);
            yield return null;
        }

        if (source == null) yield break;
        source.Stop();
        source.volume = startVolume;   // the pool reuses it, so hand it back at full level
    }
}
