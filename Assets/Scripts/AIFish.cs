using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// AI fish that wanders on the globe and flees from larger fish / chases smaller fish.
/// </summary>
[RequireComponent(typeof(Fish))]
[RequireComponent(typeof(SphericalMovement))]
public class AIFish : MonoBehaviour
{
    [Header("Movement")]
    [SerializeField] private float wanderSpeed = 3f;
    [SerializeField] private float chaseSpeed = 5f;
    [SerializeField] private float fleeSpeed = 7f;
    [SerializeField] private float directionChangeInterval = 2f;
    [Tooltip("Degrees per second when turning toward chase/flee target.")]
    [SerializeField] private float turnSpeed = 180f;
    [Tooltip("Degrees per second when wandering (tier 2+). Random left/right each interval.")]
    [SerializeField] private float wanderTurnSpeed = 90f;
    [SerializeField] private float detectionRadius = 8f;
    [Tooltip("Turn rate kept at the largest size tier, as a fraction. 1 = big fish pivot as sharply as small " +
        "ones; 0.5 = they take twice as long to come about. Applies to wandering and to chase/flee steering.")]
    [Range(0.1f, 1f)]
    [SerializeField] private float turnSpeedAtLargestTier = 0.5f;
    [Tooltip("Fallback largest size tier, used to pace the falloff when there is no GameManager.")]
    [SerializeField] private int fallbackLargestTier = 5;

    private Fish fish;
    private SphericalMovement sphericalMovement;
    private float wanderTurnRate;   // radians per second, positive = right
    private float nextDirectionChange;

    /// <summary>
    /// How sharply this fish can turn, relative to a tier-0 fish. Falls off with size: a large body carries
    /// more momentum and cannot pivot as tightly, so big fish sweep round in wide arcs while small ones dart.
    /// </summary>
    public float TurnRateMultiplier
    {
        get
        {
            if (fish == null) fish = GetComponent<Fish>();   // may be read before Awake
            if (fish == null) return 1f;
            int maxTier = GameManager.Instance != null ? GameManager.Instance.MaxSizeTier : fallbackLargestTier;
            if (maxTier <= 0) return 1f;
            float growth = Mathf.Clamp01((float)fish.SizeTier / maxTier);
            return Mathf.Lerp(1f, turnSpeedAtLargestTier, growth);
        }
    }

    private void Awake()
    {
        fish = GetComponent<Fish>();
        sphericalMovement = GetComponent<SphericalMovement>();
        nextDirectionChange = Time.time + directionChangeInterval;
        wanderTurnRate = 0f;
    }

    private void Update()
    {
        // Tier 0, 1, and 2: only move in a straight line (no chase, no flee)
        if (fish.SizeTier <= 2)
        {
            Wander();
            fish.SetMovementSpeed(1f); // they still swim, so keep the animator out of Idle
            return;
        }

        ScanNeighbours(out Fish fleeFrom, out Fish chase);

        if (fleeFrom != null)
        {
            FleeFrom(fleeFrom);
            fish.SetMovementSpeed(1f);
            return;
        }

        if (chase != null)
        {
            Chase(chase);
            fish.SetMovementSpeed(1f);
            return;
        }

        Wander();
        fish.SetMovementSpeed(1f);
    }

    private void Wander()
    {
        // Tier 0, 1, 2: move straight (turn only set at spawn). Tier 3+: turn randomly each interval.
        if (fish.SizeTier >= 3)
        {
            if (Time.time >= nextDirectionChange)
            {
                wanderTurnRate = (Random.Range(0, 2) == 0 ? 1f : -1f) * wanderTurnSpeed * Mathf.Deg2Rad;
                nextDirectionChange = Time.time + directionChangeInterval;
            }
            sphericalMovement.Turn(wanderTurnRate * TurnRateMultiplier * Time.deltaTime);
        }
        MoveForward(wanderSpeed);
    }

    /// <summary>
    /// Nearest threat and nearest meal within <see cref="detectionRadius"/>, in one pass over the registry.
    /// This runs every frame on every tier-3+ fish, so it walks the level once rather than twice and never
    /// allocates - it used to be two FindObjectsByType scans per fish per frame.
    /// </summary>
    private void ScanNeighbours(out Fish fleeFrom, out Fish chase)
    {
        fleeFrom = null;
        chase = null;
        float nearestLargerSqr = detectionRadius * detectionRadius;
        float nearestSmallerSqr = nearestLargerSqr;

        IReadOnlyList<Fish> all = ActorRegistry.AllFish;
        for (int i = 0; i < all.Count; i++)
        {
            Fish other = all[i];
            if (other == null || other == fish) continue;

            bool larger = fish.WouldBeEatenBy(other);
            // Skip the player as prey (optional: could chase if smaller) - but never as a threat.
            bool smaller = fish.CanEat(other) && !other.IsPlayer;
            if (!larger && !smaller) continue;

            float sqr = fish.SqrDistanceTo(other);
            if (larger && sqr < nearestLargerSqr)
            {
                nearestLargerSqr = sqr;
                fleeFrom = other;
            }
            else if (smaller && sqr < nearestSmallerSqr)
            {
                nearestSmallerSqr = sqr;
                chase = other;
            }
        }
    }

    private void FleeFrom(Fish larger)
    {
        Vector3 away = (sphericalMovement.WorldPosition - larger.SphericalMovement.WorldPosition).normalized;
        TurnTowardTangent(away, fleeSpeed);
        MoveForward(fleeSpeed);
    }

    private void Chase(Fish smaller)
    {
        Vector3 toTarget = (smaller.SphericalMovement.WorldPosition - sphericalMovement.WorldPosition).normalized;
        TurnTowardTangent(toTarget, chaseSpeed);
        MoveForward(chaseSpeed);
    }

    /// <summary>Move forward in current facing direction (same as player).</summary>
    private void MoveForward(float speed)
    {
        if (sphericalMovement.ForwardTangent.sqrMagnitude < 0.01f) return;
        sphericalMovement.MoveInTangentDirection(sphericalMovement.ForwardTangent, speed);
    }

    /// <summary>Turn toward a world-space direction (projected onto tangent plane). Clamped per frame so we don't snap.</summary>
    private void TurnTowardTangent(Vector3 worldDir, float moveSpeed)
    {
        Vector3 up = sphericalMovement.PositionOnSphere.normalized;
        Vector3 desired = Vector3.ProjectOnPlane(worldDir, up).normalized;
        if (desired.sqrMagnitude < 0.01f) return;

        Vector3 fwd = sphericalMovement.ForwardTangent;
        if (fwd.sqrMagnitude < 0.01f) return;

        // Signed angle: positive = turn right, negative = turn left
        Vector3 cross = Vector3.Cross(fwd, desired);
        float sinAngle = Vector3.Dot(cross, up);
        float cosAngle = Vector3.Dot(fwd, desired);
        float angle = Mathf.Atan2(sinAngle, cosAngle);
        float maxTurn = turnSpeed * TurnRateMultiplier * Mathf.Deg2Rad * Time.deltaTime;
        angle = Mathf.Clamp(angle, -maxTurn, maxTurn);
        sphericalMovement.Turn(angle);
    }
}
