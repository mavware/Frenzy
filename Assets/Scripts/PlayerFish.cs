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

    private Fish fish;
    private SphericalMovement sphericalMovement;
    private GlobeArena globe;
    private Vector2 moveInput;
    private float lastEatTime;
    private bool isDead;
    private float spawnTime;
    private float dashEndTime;
    private float jumpStartTime = -999f;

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

            break; // one per cooldown
        }
    }

    private void CheckDeathFromLargerFish()
    {
        if (Time.time - spawnTime < spawnInvincibilityDuration) return;
        if (IsAirborne()) return;

        Fish[] allFish = FindObjectsByType<Fish>(FindObjectsSortMode.None);
        foreach (Fish other in allFish)
        {
            if (other == fish) continue;
            if (other.GetComponent<PlayerFish>() != null) continue;
            if (!fish.WouldBeEatenBy(other)) continue;
            if (other.SqrDistanceTo(fish) > other.ContactRadius * other.ContactRadius) continue;

            Die();
            return;
        }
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
