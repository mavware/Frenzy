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

    private Fish fish;
    private SphericalMovement sphericalMovement;
    private float wanderTurnRate;   // radians per second, positive = right
    private float nextDirectionChange;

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
            return;
        }

        Fish fleeFrom = FindNearestLargerFish();
        Fish chase = FindNearestSmallerFish();

        if (fleeFrom != null)
        {
            FleeFrom(fleeFrom);
            return;
        }

        if (chase != null)
        {
            Chase(chase);
            return;
        }

        Wander();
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
            sphericalMovement.Turn(wanderTurnRate * Time.deltaTime);
        }
        MoveForward(wanderSpeed);
    }

    private Fish FindNearestLargerFish()
    {
        Fish[] all = FindObjectsByType<Fish>(FindObjectsSortMode.None);
        Fish nearest = null;
        float nearestSqr = detectionRadius * detectionRadius;

        foreach (Fish other in all)
        {
            if (other == fish) continue;
            if (!fish.WouldBeEatenBy(other)) continue;
            float sqr = fish.SqrDistanceTo(other);
            if (sqr < nearestSqr)
            {
                nearestSqr = sqr;
                nearest = other;
            }
        }
        return nearest;
    }

    private Fish FindNearestSmallerFish()
    {
        Fish[] all = FindObjectsByType<Fish>(FindObjectsSortMode.None);
        Fish nearest = null;
        float nearestSqr = detectionRadius * detectionRadius;

        foreach (Fish other in all)
        {
            if (other == fish) continue;
            if (other.GetComponent<PlayerFish>() != null) continue; // Skip player (optional: could chase if smaller)
            if (!fish.CanEat(other)) continue;
            float sqr = fish.SqrDistanceTo(other);
            if (sqr < nearestSqr)
            {
                nearestSqr = sqr;
                nearest = other;
            }
        }
        return nearest;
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
        float maxTurn = turnSpeed * Mathf.Deg2Rad * Time.deltaTime;
        angle = Mathf.Clamp(angle, -maxTurn, maxTurn);
        sphericalMovement.Turn(angle);
    }
}
