using UnityEngine;

/// <summary>
/// Gives a bird a natural flight rhythm: a burst of wing beats, then a glide with the wings held still,
/// then another burst. Real birds do not flap continuously, and a whole flock beating in lockstep reads
/// as obviously mechanical.
///
/// The burst length is randomised per bird and re-rolled every cycle, and the starting phase is randomised
/// too, so birds spawned on the same frame do not stay in sync.
///
/// Works by driving Animator.speed rather than by adding a Glide state to the controller: the flap take is
/// the only clip the model ships with, so "gliding" is that clip parked on its loop frame - which is the
/// wings-spread pose the cycle begins and ends on.
/// </summary>
[DisallowMultipleComponent]
public class BirdFlapCycle : MonoBehaviour
{
    [Header("Flap burst")]
    [Tooltip("Fewest wing beats before the bird settles into a glide.")]
    [SerializeField] private int minFlaps = 4;
    [Tooltip("Most wing beats before the bird settles into a glide.")]
    [SerializeField] private int maxFlaps = 10;

    [Header("Glide")]
    [Tooltip("Seconds the wings stay still between bursts.")]
    [SerializeField] private float glideSeconds = 3f;
    [Tooltip("Randomly shorten or lengthen each glide by up to this many seconds, so birds do not fall " +
        "back into step with each other. 0 = every glide exactly glideSeconds.")]
    [SerializeField] private float glideVariation = 0.6f;

    [Tooltip("Multiplier on the animator. The controller already sets the beat rate, so 1 keeps that.")]
    [SerializeField] private float flapSpeed = 1f;

    private Animator _animator;
    private int _stateHash;
    private int _targetFlaps;
    private float _flapStartNormalized;
    private float _glideEndTime;
    private bool _gliding;

    private void Awake()
    {
        _animator = GetComponentInChildren<Animator>();
    }

    private void OnEnable()
    {
        // Stagger the first burst so a freshly spawned flock does not beat in unison.
        _gliding = true;
        _glideEndTime = Time.time + Random.Range(0f, glideSeconds);
    }

    private void Update()
    {
        if (_animator == null || _animator.runtimeAnimatorController == null)
        {
            // The spawner swaps the visual in after Awake, so keep looking until one turns up.
            _animator = GetComponentInChildren<Animator>();
            return;
        }

        if (_gliding)
        {
            if (Time.time >= _glideEndTime) BeginFlapBurst();
            return;
        }

        AnimatorStateInfo state = _animator.GetCurrentAnimatorStateInfo(0);
        // normalizedTime counts loops: 2.5 means two and a half full wing beats.
        if (state.normalizedTime - _flapStartNormalized >= _targetFlaps)
            BeginGlide(state);
    }

    private void BeginFlapBurst()
    {
        _gliding = false;
        _targetFlaps = Random.Range(minFlaps, maxFlaps + 1);
        _animator.speed = Mathf.Max(0.01f, flapSpeed);
        _flapStartNormalized = _animator.GetCurrentAnimatorStateInfo(0).normalizedTime;
    }

    private void BeginGlide(AnimatorStateInfo state)
    {
        _gliding = true;
        _stateHash = state.shortNameHash;
        // Park on the loop frame before freezing, so the wings stop in the pose the cycle starts from
        // rather than halfway through a downstroke.
        _animator.Play(_stateHash, 0, 0f);
        _animator.speed = 0f;   // pose still evaluates at speed 0, it just stops advancing
        _glideEndTime = Time.time + Mathf.Max(0f, glideSeconds + Random.Range(-glideVariation, glideVariation));
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        minFlaps = Mathf.Max(1, minFlaps);
        maxFlaps = Mathf.Max(minFlaps, maxFlaps);
        glideSeconds = Mathf.Max(0f, glideSeconds);
        glideVariation = Mathf.Clamp(glideVariation, 0f, glideSeconds);
    }
#endif
}
