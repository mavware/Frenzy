using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// Player-controlled fish. Moves on the globe, eats smaller fish (grows), dies to larger fish.
/// </summary>
[RequireComponent(typeof(Fish))]
[RequireComponent(typeof(SphericalMovement))]
public class PlayerFish : MonoBehaviour
{
    [Header("Movement")]
    [SerializeField] private float moveSpeed = 6f;
    [Tooltip("Speed scales with player size (CurrentScale).")]
    [SerializeField] private float speedPerScale = 1f;
    [Tooltip("Degrees per second when turning left/right.")]
    [SerializeField] private float turnSpeed = 180f;
    [Header("Dash")]
    [SerializeField] private float dashSpeed = 14f;
    [SerializeField] private float dashDuration = 0.25f;
    [Header("Jump")]
    [Tooltip("Jump with Left Shift to avoid enemies (invulnerable while airborne).")]
    [SerializeField] private float jumpHeight = 2.5f;
    [SerializeField] private float jumpDuration = 0.4f;
    [Tooltip("Extra jump height per unit of player scale above 1, so a bigger fish leaps higher. " +
        "Deliberately below fully proportional: the camera only pulls back a little as you grow, and a " +
        "proportional jump would carry a tier-4 fish past it.")]
    [SerializeField] private float jumpHeightPerScale = 3f;
    [Tooltip("Shape of the jump arc. 1 = plain parabola. Below 1 flattens the top, so the fish pops off " +
        "the surface fast and hangs at the peak instead of tracing a lazy symmetric curve.")]
    [Range(0.3f, 1.5f)]
    [SerializeField] private float jumpHangShape = 0.65f;
    [Tooltip("Peak pitch of the model during a jump (degrees), reached mid-ascent nose-up and " +
        "mid-descent nose-down. The fish is level at take-off, apex and landing.")]
    [SerializeField] private float jumpTiltAngle = 35f;
    [Tooltip("Flip pitch direction if the fish tilts the wrong way (e.g. nose down when ascending).")]
    [SerializeField] private bool invertJumpTilt;

    [Header("Animation speed")]
    [Tooltip("Animator playback rate while airborne.")]
    [SerializeField] private float airborneAnimationSpeed = 2.5f;
    [Tooltip("Animator playback rate while dashing.")]
    [SerializeField] private float dashAnimationSpeed = 2f;
    [Tooltip("Animator playback rate when drifting with no forward input.")]
    [SerializeField] private float idleAnimationSpeed = 0.5f;

    [Header("Eating")]
    [SerializeField] private float eatCooldown = 0.2f;
    [Tooltip("Number of fish/birds to eat before gaining one size tier (slower growth = longer to win).")]
    [SerializeField] private int fishRequiredToGrow = 3;

    [Header("Spawn")]
    [Tooltip("Seconds of invincibility after spawn so you aren't eaten immediately.")]
    [SerializeField] private float spawnInvincibilityDuration = 2.5f;

    [Header("Bounce")]
    [Tooltip("When landing on a larger fish, push this far along the surface (world units) then bounce up.")]
    [SerializeField] private float bounceOffDistance = 2.5f;
    [Tooltip("If we were airborne this recently (seconds), touching a larger fish counts as 'landed on top' and we bounce instead of dying.")]
    [SerializeField] private float landedOnTopGraceTime = 0.2f;
    [Tooltip("Time over which the bounce-off push is smoothed (avoids camera/forward jump).")]
    [SerializeField] private float bounceSmoothDuration = 0.12f;
    [Tooltip("Instant nudge away from enemy before smooth push (stops 'sucked in' look).")]
    [SerializeField] private float bounceNudgeDistance = 0.6f;

    private Fish fish;
    private SphericalMovement sphericalMovement;
    private GlobeArena globe;
    private Vector2 moveInput;
    private float lastEatTime;
    private bool isDead;
    private float spawnTime;
    private float dashEndTime;
    private float jumpStartTime = -999f;
    private Vector3 _bounceStartOnSphere;
    private Vector3 _bounceTargetOnSphere;
    private float _bounceUntilTime = -1f;
    private int _growthProgress;

    private void Awake()
    {
        fish = GetComponent<Fish>();
        sphericalMovement = GetComponent<SphericalMovement>();
        globe = FindFirstObjectByType<GlobeArena>();
        spawnTime = Time.time;
    }

    private void OnEnable()
    {
    }

    private void Update()
    {
        if (isDead) return;

        ReadInput();
        Move();
        UpdateJump();
        UpdateJumpTilt();
        bool moving = moveInput.y > 0.01f;
        // Keep Speed param > 0.1 so we stay in the Swim state; animator.speed carries the rest.
        fish.SetMovementSpeed(1f);
        // Airborne and dashing beat forward input: the fish is thrashing hard whether or not W is held,
        // and previously a standing jump animated at the slow idle rate.
        float animSpeed = moving ? 1f : idleAnimationSpeed;
        if (IsAirborne())
            animSpeed = airborneAnimationSpeed;
        else if (Time.time < dashEndTime)
            animSpeed = dashAnimationSpeed;
        fish.SetAnimationSpeed(animSpeed);
        TryEat();
        CheckDeathFromLargerFish();
    }

    private void ReadInput()
    {
        moveInput = Vector2.zero;
        moveInput.x = Input.GetAxisRaw("Horizontal");
        moveInput.y = Input.GetAxisRaw("Vertical");
#if ENABLE_INPUT_SYSTEM
        if (moveInput.sqrMagnitude < 0.01f && Keyboard.current != null)
        {
            if (Keyboard.current.wKey.isPressed || Keyboard.current.upArrowKey.isPressed) moveInput.y += 1f;
            if (Keyboard.current.sKey.isPressed || Keyboard.current.downArrowKey.isPressed) moveInput.y -= 1f;
            if (Keyboard.current.dKey.isPressed || Keyboard.current.rightArrowKey.isPressed) moveInput.x += 1f;
            if (Keyboard.current.aKey.isPressed || Keyboard.current.leftArrowKey.isPressed) moveInput.x -= 1f;
        }
#endif
        if (moveInput.sqrMagnitude > 1f)
            moveInput.Normalize();

        if (Input.GetKeyDown(KeyCode.Space))
        {
            dashEndTime = Time.time + dashDuration;
            SoundManager.Play(GameSound.Dash);
        }
        if ((Input.GetKeyDown(KeyCode.LeftShift) || Input.GetKeyDown(KeyCode.RightShift)) && Time.time >= jumpStartTime + jumpDuration)
        {
            jumpStartTime = Time.time;
            SoundManager.Play(GameSound.Jump);
        }
    }

    private void Move()
    {
        sphericalMovement.RecoverPosition();
        if (sphericalMovement.PositionOnSphere.sqrMagnitude < 0.01f) return;

        // Smooth bounce-off: interpolate toward target over bounceSmoothDuration
        if (Time.time < _bounceUntilTime && _bounceTargetOnSphere.sqrMagnitude > 0.01f)
        {
            float duration = bounceSmoothDuration;
            float elapsed = duration - (_bounceUntilTime - Time.time);
            float alpha = Mathf.Clamp01(elapsed / duration);
            alpha = alpha * alpha * (3f - 2f * alpha); // smoothstep for ease-out at end
            Vector3 smoothed = Vector3.Slerp(_bounceStartOnSphere, _bounceTargetOnSphere, alpha).normalized;
            sphericalMovement.SetPositionOnSphere(smoothed);
            if (alpha >= 0.999f)
                _bounceUntilTime = -1f;
            return;
        }

        // Left/Right: turn in place (no movement). Up: move forward. Down: brake (no movement).
        float turn = moveInput.x * turnSpeed * Mathf.Deg2Rad * Time.deltaTime;
        if (Mathf.Abs(turn) > 0.0001f)
            sphericalMovement.Turn(turn);

        if (moveInput.y > 0.01f)
        {
            float baseSpeed = moveSpeed * Mathf.Max(0.5f, fish.CurrentScale) * speedPerScale;
            float speed = (Time.time < dashEndTime) ? (dashSpeed * Mathf.Max(0.5f, fish.CurrentScale)) : baseSpeed;
            sphericalMovement.MoveInTangentDirection(sphericalMovement.ForwardTangent, speed);
        }
        // moveInput.y <= 0: brake / no forward input — don't move
    }

    private void UpdateJump()
    {
        float t = (Time.time - jumpStartTime) / jumpDuration;
        if (t >= 0f && t < 1f)
        {
            // Bigger fish leap higher, matching how moveSpeed already scales with CurrentScale.
            float peak = jumpHeight + (fish.CurrentScale - 1f) * jumpHeightPerScale;
            // sin(pi*t) raised to a power below 1: same symmetric arc (so the jump tilt still reverses at
            // the apex), but a sharper launch and a flatter, floatier top than a plain parabola.
            float height = Mathf.Max(0f, peak) * Mathf.Pow(Mathf.Sin(Mathf.PI * t), jumpHangShape);
            sphericalMovement.SetJumpOffset(height);
        }
        else
            sphericalMovement.SetJumpOffset(0f);
    }

    private void UpdateJumpTilt()
    {
        Transform visual = transform.Find("Visual");
        if (visual == null) return;
        float t = (Time.time - jumpStartTime) / jumpDuration;
        float tilt = 0f;
        if (t >= 0f && t < 1f)
        {
            // Follow the arc: nose away from the globe while climbing, back towards it while falling, level
            // at take-off, apex and landing. Jump height is 4h*t*(1-t), so vertical velocity reverses at
            // t = 0.5 - which is exactly where this crosses zero. Negative pitches the nose up.
            tilt = -jumpTiltAngle * Mathf.Sin(2f * Mathf.PI * t);
        }
        if (invertJumpTilt)
            tilt = -tilt;

        // Pitch about the model's OWN lateral axis. The previous version rotated about transform.forward,
        // a world-space axis, while assigning the result to a local rotation - so the tilt came out
        // different depending on where the fish stood on the globe and which way it faced, since the root's
        // world orientation changes with both. Applying the pitch inside the model's frame (baseRot last)
        // keeps "nose away from the globe" meaning the same thing everywhere.
        Quaternion tiltRot = Quaternion.AngleAxis(tilt, Vector3.right);
        Quaternion baseRot = Quaternion.Euler(fish.VisualRotationEuler);
        visual.localRotation = baseRot * tiltRot;
    }

    private bool IsAirborne()
    {
        float t = (Time.time - jumpStartTime) / jumpDuration;
        return t >= 0f && t < 1f;
    }

    private void TryEat()
    {
        if (Time.time - lastEatTime < eatCooldown) return;

        Fish[] allFish = FindObjectsByType<Fish>(FindObjectsSortMode.None);
        foreach (Fish other in allFish)
        {
            if (other == fish) continue;
            if (other.GetComponent<PlayerFish>() != null) continue;
            // Every collision must resolve: player eats when same size or larger (player wins ties).
            if (fish.SizeTier < other.SizeTier) continue;
            if (!fish.IsInContactRange(other)) continue;

            other.OnEatenBy(fish);
            lastEatTime = Time.time;
            if (GameManager.Instance != null)
                GameManager.Instance.OnPlayerAteFish(other);
            TryGrow();

            break;
        }

        Bird[] allBirds = FindObjectsByType<Bird>(FindObjectsSortMode.None);
        foreach (Bird bird in allBirds)
        {
            if (fish.SizeTier <= bird.SizeTier) continue;
            if (!bird.IsInContactRange(sphericalMovement.WorldPosition, fish.ContactRadius)) continue;

            bird.OnEatenBy(fish);
            SoundManager.Play(GameSound.EatBird);
            lastEatTime = Time.time;
            if (GameManager.Instance != null)
                GameManager.Instance.OnPlayerAteBird(bird);
            TryGrow();

            break;
        }
    }

    private void TryGrow()
    {
        _growthProgress++;
        if (_growthProgress >= fishRequiredToGrow)
        {
            _growthProgress = 0;
            fish.SetSizeTier(fish.SizeTier + 1);
            SoundManager.Play(GameSound.Grow);
        }
    }

    private void CheckDeathFromLargerFish()
    {
        if (Time.time - spawnTime < spawnInvincibilityDuration) return;

        Fish[] allFish = FindObjectsByType<Fish>(FindObjectsSortMode.None);
        foreach (Fish other in allFish)
        {
            if (other == fish) continue;
            if (other.GetComponent<PlayerFish>() != null) continue;
            if (!fish.WouldBeEatenBy(other)) continue;
            if (!other.IsInContactRange(fish)) continue;

            // If we're airborne or just landed, we "landed on top" → bounce off instead of dying
            if (IsAirborne() || Time.time - (jumpStartTime + jumpDuration) < landedOnTopGraceTime)
            {
                BounceOffLargerFish(other);
                SoundManager.Play(GameSound.BounceOffLarger);
                return;
            }

            Die();
            return;
        }

        // Check larger birds (always, including when airborne — colliding with a bigger bird kills you).
        Vector3 myWorldPos = sphericalMovement.WorldPosition;
        Bird[] allBirds = FindObjectsByType<Bird>(FindObjectsSortMode.None);
        foreach (Bird bird in allBirds)
        {
            if (bird.SizeTier <= fish.SizeTier) continue;
            if (!bird.IsInContactRange(myWorldPos, fish.ContactRadius)) continue;

            Die();
            return;
        }
    }

    private void BounceOffLargerFish(Fish larger)
    {
        Vector3 center = sphericalMovement.GetCenter();
        Vector3 myPos = sphericalMovement.WorldPosition;
        Vector3 otherPos = larger.SphericalMovement.WorldPosition;
        Vector3 away = (myPos - otherPos).normalized;
        Vector3 surfaceNormal = (myPos - center).normalized;
        Vector3 awayTangent = Vector3.ProjectOnPlane(away, surfaceNormal);
        if (awayTangent.sqrMagnitude < 0.01f)
            awayTangent = Vector3.ProjectOnPlane(Vector3.right, surfaceNormal);
        awayTangent = awayTangent.normalized;

        float radius = sphericalMovement.GlobeRadius;
        Vector3 posOnSphere = sphericalMovement.PositionOnSphere;

        // Nudge out immediately so we don't interpolate from inside/on the enemy (avoids "sucked in" look)
        Vector3 nudgeDir = (posOnSphere + awayTangent * (bounceNudgeDistance / radius)).normalized;
        sphericalMovement.SetPositionOnSphere(nudgeDir);

        Vector3 fullTarget = (nudgeDir + awayTangent * ((bounceOffDistance - bounceNudgeDistance) / radius)).normalized;

        _bounceStartOnSphere = nudgeDir;
        _bounceTargetOnSphere = fullTarget;
        _bounceUntilTime = Time.time + Mathf.Max(0.02f, bounceSmoothDuration);

        jumpStartTime = Time.time;
    }

    private void Die()
    {
        if (isDead) return;
        isDead = true;
        SoundManager.Play(GameSound.Death);
        if (GameManager.Instance != null)
            GameManager.Instance.OnPlayerDied();
        else
            Destroy(gameObject);
    }

    public void SetMoveSpeed(float speed)
    {
        moveSpeed = speed;
    }
}
