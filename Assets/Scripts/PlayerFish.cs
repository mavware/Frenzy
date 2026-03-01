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

    [Header("Eating")]
    [SerializeField] private float eatCooldown = 0.2f;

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
        }
        if ((Input.GetKeyDown(KeyCode.LeftShift) || Input.GetKeyDown(KeyCode.RightShift)) && Time.time >= jumpStartTime + jumpDuration)
        {
            jumpStartTime = Time.time;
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
            float height = jumpHeight * 4f * t * (1f - t);
            sphericalMovement.SetJumpOffset(height);
        }
        else
            sphericalMovement.SetJumpOffset(0f);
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
            if (!fish.CanEat(other)) continue;
            if (!fish.IsInContactRange(other)) continue;

            other.OnEatenBy(fish);
            fish.SetSizeTier(fish.SizeTier + 1);
            lastEatTime = Time.time;

            if (GameManager.Instance != null)
                GameManager.Instance.OnPlayerAteFish(other);

            break;
        }

        Bird[] allBirds = FindObjectsByType<Bird>(FindObjectsSortMode.None);
        foreach (Bird bird in allBirds)
        {
            if (fish.SizeTier <= bird.SizeTier) continue;
            if (!bird.IsInContactRange(transform.position)) continue;

            bird.OnEatenBy(fish);
            fish.SetSizeTier(fish.SizeTier + 1);
            lastEatTime = Time.time;

            if (GameManager.Instance != null)
                GameManager.Instance.OnPlayerAteBird(bird);

            break;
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
            if (other.SqrDistanceTo(fish) > other.ContactRadius * other.ContactRadius) continue;

            // If we're airborne or just landed, we "landed on top" → bounce off instead of dying
            if (IsAirborne() || Time.time - (jumpStartTime + jumpDuration) < landedOnTopGraceTime)
            {
                BounceOffLargerFish(other);
                return;
            }

            Die();
            return;
        }

        if (!IsAirborne())
        {
            Bird[] allBirds = FindObjectsByType<Bird>(FindObjectsSortMode.None);
            foreach (Bird bird in allBirds)
            {
                if (bird.SizeTier <= fish.SizeTier) continue;
                if (!bird.IsInContactRange(transform.position)) continue;

                Die();
                return;
            }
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
