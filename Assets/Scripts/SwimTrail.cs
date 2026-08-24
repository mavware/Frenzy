using UnityEngine;

/// <summary>
/// The bubbles a swimming fish leaves behind it, from the NamuFX Bubbles_Vertical_Loop effect.
///
/// One particle system, attached once and left alive for the fish's lifetime; what changes is whether it
/// is emitting. Spawning and destroying an effect every time the player stops and starts would churn
/// GameObjects several times a second and cut each stream of bubbles off mid-rise.
///
/// Two conditions silence it, and both are about the trail being evidence rather than decoration: a fish
/// that is barely moving has disturbed nothing, and a fish mid-jump is not in the water at all.
/// </summary>
[RequireComponent(typeof(SphericalMovement))]
public class SwimTrail : MonoBehaviour
{
    [Tooltip("Below this speed nothing is emitted - a drifting fish leaves no trail.")]
    [SerializeField] private float minSpeed = 0.6f;

    private SphericalMovement _movement;
    private Fish _fish;
    private ParticleSystem _bubbles;
    private Vector3 _lastPosition;
    private bool _hasLast;
    private bool _emitting;

    private void Awake()
    {
        _movement = GetComponent<SphericalMovement>();
        _fish = GetComponent<Fish>();

        WaterFXConfig config = WaterFX.Config;
        if (config == null) return;

        // Behind the fish, in body radii. The effect is parented, so the fish's own tier scale carries
        // this back further as the player grows without any extra bookkeeping.
        float behind = config.trailBehind * (_fish != null ? Mathf.Max(0.05f, _fish.BodyRadius) : 1f);
        float scale = transform.localScale.x;
        if (scale > 0.001f) behind /= scale;   // localPosition is in the parent's scaled space

        _bubbles = WaterFX.AttachLoop(config.swimTrail, transform, new Vector3(0f, 0f, -behind),
            config.trailRiseSpeed, config.trailRate);
        SetEmitting(false);
    }

    private void OnEnable()
    {
        // Forget where we were: re-enabling after the overworld or the boss cinematic would otherwise
        // measure one enormous frame of travel and read as full speed.
        _hasLast = false;
    }

    private void OnDisable()
    {
        // The effect is a child object, so disabling this component would not stop it on its own - it
        // would keep trailing bubbles across the overworld map.
        SetEmitting(false);
    }

    private void LateUpdate()
    {
        if (_bubbles == null) return;

        // After movement has run, so the speed measured is this frame's actual travel.
        Vector3 position = transform.position;
        if (!_hasLast)
        {
            _lastPosition = position;
            _hasLast = true;
            return;
        }

        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        // Airborne: a fish mid-jump is not touching the water, so it disturbs none. Checked against the
        // jump offset rather than PlayerFish's own airborne test, so anything that leaves the surface
        // stops trailing without SwimTrail needing to know what it is.
        bool airborne = _movement != null && _movement.JumpOffset > 0.01f;

        Vector3 travel = position - _lastPosition;
        _lastPosition = position;
        if (airborne)
        {
            SetEmitting(false);
            return;
        }

        SetEmitting(travel.magnitude / dt >= minSpeed);
    }

    private void SetEmitting(bool on)
    {
        if (_bubbles == null || on == _emitting) return;
        _emitting = on;

        ParticleSystem.EmissionModule emission = _bubbles.emission;
        emission.enabled = on;
        // Only the emission is gated. The system itself keeps running so bubbles already in the water
        // finish rising instead of vanishing the moment the fish stops.
        if (on && !_bubbles.isPlaying) _bubbles.Play();
    }
}
