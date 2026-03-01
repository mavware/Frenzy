using UnityEngine;

/// <summary>
/// AI bird that flies over the globe. Tier 0–2 fly straight; tier 3+ wander with direction changes.
/// </summary>
[RequireComponent(typeof(Bird))]
[RequireComponent(typeof(SphericalMovement))]
public class AIBird : MonoBehaviour
{
    [Header("Movement")]
    [SerializeField] private float wanderSpeed = 4f;
    [SerializeField] private float directionChangeInterval = 2.5f;
    [SerializeField] private float wanderTurnSpeed = 80f;

    private Bird bird;
    private SphericalMovement sphericalMovement;
    private float wanderTurnRate;
    private float nextDirectionChange;

    private void Awake()
    {
        bird = GetComponent<Bird>();
        sphericalMovement = GetComponent<SphericalMovement>();
        nextDirectionChange = Time.time + directionChangeInterval;
        wanderTurnRate = 0f;
    }

    private void Update()
    {
        Wander();
    }

    private void Wander()
    {
        if (bird.SizeTier >= 3)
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

    private void MoveForward(float speed)
    {
        if (sphericalMovement.ForwardTangent.sqrMagnitude < 0.01f) return;
        sphericalMovement.MoveInTangentDirection(sphericalMovement.ForwardTangent, speed);
    }
}
