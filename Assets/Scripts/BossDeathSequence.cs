using System.Collections;
using UnityEngine;

/// <summary>
/// The beat between eating the boss and the level ending: the camera swings around to look the boss in
/// the face, the boss shudders, then it blows apart.
///
/// Built like LevelStartIntro - it takes the camera off GlobeCamera and the player off PlayerFish for the
/// duration, drives Camera.main itself, then hands control back and fires a callback. Nothing else in the
/// scene is paused, so the ocean keeps moving around the shot.
///
/// The boss is deliberately NOT destroyed by the eat itself (see PlayerFish.TryEat) - this sequence owns
/// removing it, because it has to still be there to be looked at and shaken.
/// </summary>
public class BossDeathSequence : MonoBehaviour
{
    /// <summary>Chomp boost used when no instance is tuning it - keeps the no-cinematic path in step.</summary>
    public const float DefaultChompVolumeScale = 1.8f;

    [Header("Camera")]
    [Tooltip("Seconds for the camera to swing around to the boss's face.")]
    [SerializeField] private float panSeconds = 1.1f;
    [Tooltip("How far in front of the boss the camera sits, as a multiple of the boss's body radius.")]
    [SerializeField] private float faceDistance = 3.2f;
    [Tooltip("How far the camera lifts off the surface, as a multiple of the boss's body radius. " +
        "A little lift reads as looking at the fish rather than being swallowed by it.")]
    [SerializeField] private float faceLift = 0.9f;

    [Header("Vibrate")]
    [Tooltip("Seconds the boss shudders before it goes.")]
    [SerializeField] private float vibrateSeconds = 0.9f;
    [Tooltip("Peak shake distance, as a multiple of the boss's body radius. The shake ramps up to this " +
        "over the vibrate, so it builds instead of starting at full rattle.")]
    [SerializeField] private float vibrateAmplitude = 0.12f;
    [Tooltip("Shakes per second.")]
    [SerializeField] private float vibrateFrequency = 34f;

    [Header("Explode")]
    [Tooltip("Spawned at the boss when it pops. Leave empty and the boss simply disappears.")]
    [SerializeField] private GameObject explosionPrefab;
    [Tooltip("Multiplies the chomp's authored volume so the boss goes down harder than an ordinary fish. " +
        "Above 1 amplifies; SoundManager caps the result at 2.")]
    [Range(0f, 3f)]
    [SerializeField] private float chompVolumeScale = DefaultChompVolumeScale;
    [Tooltip("Seconds to hold on the empty water after the boss goes, before the level wraps up.")]
    [SerializeField] private float holdAfterExplosionSeconds = 0.55f;
    [Tooltip("Delay between the chomp and the cheer, so the two land as a beat rather than on top of " +
        "each other. Must be under the hold above or the level ends before the cheer starts.")]
    [SerializeField] private float cheerDelaySeconds = 0.3f;

    private Fish _boss;
    private Camera _camera;
    private GlobeCamera _globeCamera;
    private PlayerFish _player;
    private System.Action _onComplete;

    /// <summary>
    /// Play the whole sequence on <paramref name="boss"/>. <paramref name="onComplete"/> fires once the
    /// boss is gone and control has been handed back - that is where the level should actually end.
    /// </summary>
    public void Play(Fish boss, System.Action onComplete)
    {
        _boss = boss;
        _onComplete = onComplete;
        _camera = Camera.main;
        _globeCamera = FindFirstObjectByType<GlobeCamera>();
        _player = FindFirstObjectByType<PlayerFish>();

        if (_boss == null || _camera == null)
        {
            // Nothing to show. End the level rather than leaving it hanging on a shot we cannot frame.
            Finish();
            return;
        }

        if (_player != null) _player.enabled = false;
        if (_globeCamera != null) _globeCamera.enabled = false;   // we own the camera until Finish

        // Stop the boss swimming out of the shot we are about to line up.
        var ai = _boss.GetComponent<AIFish>();
        if (ai != null) ai.enabled = false;

        // The find-me marker has done its job, and the camera is about to fill frame with the boss.
        foreach (var marker in FindObjectsByType<BossMarker>(FindObjectsSortMode.None))
            marker.Hide();

        StartCoroutine(Run());
    }

    private IEnumerator Run()
    {
        yield return Pan();
        yield return Vibrate();
        Explode();

        bool cheered = false;
        float elapsed = 0f;
        while (elapsed < holdAfterExplosionSeconds)
        {
            elapsed += Time.deltaTime;
            if (!cheered && elapsed >= cheerDelaySeconds)
            {
                SoundManager.Play(GameSound.Cheer);
                cheered = true;
            }
            yield return null;
        }

        // A hold shorter than the delay would swallow the cheer entirely.
        if (!cheered) SoundManager.Play(GameSound.Cheer);

        Finish();
    }

    /// <summary>Swing the camera around to look the boss in the face.</summary>
    private IEnumerator Pan()
    {
        Vector3 startPos = _camera.transform.position;
        Quaternion startRot = _camera.transform.rotation;

        var arena = FindFirstObjectByType<GlobeArena>();
        Vector3 centre = arena != null ? arena.GetCenter() : Vector3.zero;

        float elapsed = 0f;
        while (elapsed < panSeconds)
        {
            if (_boss == null) yield break;   // something else removed it; skip to the wrap-up
            elapsed += Time.deltaTime;
            float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / panSeconds));

            // Recomputed every frame: the boss keeps drifting, and a pose baked at the start would leave
            // the camera aimed at where it used to be.
            GetFacePose(centre, out Vector3 endPos, out Quaternion endRot);

            // Slerp about the globe centre so the camera arcs over the surface instead of cutting through
            // the planet - the same move LevelStartIntro uses to fly down.
            _camera.transform.position = Vector3.Slerp(startPos - centre, endPos - centre, t) + centre;
            _camera.transform.rotation = Quaternion.Slerp(startRot, endRot, t);
            yield return null;
        }
    }

    /// <summary>
    /// Where the camera has to be to fill frame with the boss's face: out in front of its nose, lifted a
    /// little off the surface, looking back down its length.
    /// </summary>
    private void GetFacePose(Vector3 centre, out Vector3 position, out Quaternion rotation)
    {
        Vector3 bossPos = _boss.transform.position;
        Vector3 radialUp = (bossPos - centre).normalized;

        var movement = _boss.GetComponent<SphericalMovement>();
        Vector3 forward = movement != null ? movement.ForwardTangent : Vector3.zero;
        if (forward.sqrMagnitude < 0.001f)
        {
            // No heading to read - fall back to facing the player, so the shot still frames something
            // deliberate rather than an arbitrary axis.
            Vector3 toPlayer = _player != null ? _player.transform.position - bossPos : _camera.transform.position - bossPos;
            forward = Vector3.ProjectOnPlane(toPlayer, radialUp);
            if (forward.sqrMagnitude < 0.001f) forward = Vector3.Cross(radialUp, Vector3.up);
        }
        forward.Normalize();

        float radius = Mathf.Max(_boss.BodyRadius, 0.01f);
        position = bossPos + forward * (radius * faceDistance) + radialUp * (radius * faceLift);
        rotation = Quaternion.LookRotation((bossPos - position).normalized, radialUp);
    }

    /// <summary>Shake the boss in place, building from a tremor to a full rattle.</summary>
    private IEnumerator Vibrate()
    {
        // Shake the Visual child, not the root: the root's position is owned by SphericalMovement and is
        // recomputed from the sphere every frame, so anything written there is thrown away.
        Transform visual = _boss != null ? _boss.transform.Find("Visual") : null;
        if (visual == null) yield break;

        Vector3 basePos = visual.localPosition;
        // localPosition is inside the parent's scale, so convert the world-space amplitude we want into
        // local units - otherwise a 1.5x boss would shake 1.5x as far as intended.
        float scale = Mathf.Max(_boss.CurrentScale, 0.0001f);
        float amplitude = _boss.BodyRadius * vibrateAmplitude / scale;

        SoundManager.Play(GameSound.Rumble);

        float elapsed = 0f;
        while (elapsed < vibrateSeconds)
        {
            if (visual == null) yield break;
            elapsed += Time.deltaTime;
            float ramp = Mathf.Clamp01(elapsed / vibrateSeconds);
            float phase = elapsed * vibrateFrequency;

            // Different multiples per axis so it jitters rather than sliding along one line.
            Vector3 offset = new Vector3(
                Mathf.Sin(phase * 6.28f),
                Mathf.Sin(phase * 8.11f + 1.7f),
                Mathf.Sin(phase * 7.37f + 3.1f)) * (amplitude * ramp);

            visual.localPosition = basePos + offset;
            yield return null;
        }

        if (visual != null) visual.localPosition = basePos;
    }

    private void Explode()
    {
        if (_boss == null) return;

        // The chomp lands here rather than on the bite: the bite is the setup, this is the payoff.
        PlayBossChomp(chompVolumeScale);

        if (explosionPrefab != null)
            Instantiate(explosionPrefab, _boss.transform.position, _boss.transform.rotation);

        // The boss bypasses Fish.OnEatenBy - this sequence owns removing it - so its burst is fired here
        // or it would be the one death in the game with nothing left behind.
        var movement = _boss.GetComponent<SphericalMovement>();
        Vector3 radialUp = movement != null ? movement.PositionOnSphere : Vector3.up;
        WaterFX.PlayOneShot(WaterFX.Config?.bossEaten, _boss.transform.position, radialUp);

        Destroy(_boss.gameObject);
        _boss = null;
    }

    /// <summary>
    /// The sound of the boss going: the ordinary chomp pushed louder, plus the EatBoss sting layered on
    /// top once the bank has a clip for it. Static so the no-cinematic path in GameManager sounds the same.
    /// </summary>
    public static void PlayBossChomp(float volumeScale)
    {
        SoundManager.PlayEat(GameSound.EatBoss, volumeScale);
    }

    private void Finish()
    {
        // The boss is destroyed here rather than on the eat, so bail out early and it would survive.
        if (_boss != null)
        {
            Destroy(_boss.gameObject);
            _boss = null;
        }

        if (_globeCamera != null) _globeCamera.enabled = true;
        if (_player != null) _player.enabled = true;

        _onComplete?.Invoke();
        Destroy(gameObject);   // the whole holder, not just the component
    }
}
