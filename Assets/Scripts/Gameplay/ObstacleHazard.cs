using NutriMind.Core;
using NutriMind.Interface;
using UnityEngine;

namespace NutriMind.Gameplay
{
    public enum ObstacleType
    {
        FallingBlock,
        FlyingAcross,
        StaticCrate,
        ChemicalPuddle,
        EnergyBarrier,
        BouncingBall,
        RollingRock
    }

    /// <summary>
    /// Unified 3D obstacle hazard supporting LiteraQuest, SciVenture, and PE & Health obstacles.
    /// Deducts points (or triggers a mind challenge) when the player collides with an active hazard.
    /// </summary>
    public class ObstacleHazard : MonoBehaviour
    {
        [Header("Obstacle Type")]
        [SerializeField] ObstacleType obstacleType = ObstacleType.FallingBlock;
        [SerializeField] int penaltyPoints = 3;
        [SerializeField] float hitCooldown = 2.0f;

        [Header("Motion Settings")]
        [SerializeField] float moveSpeed = 3.5f;
        [SerializeField] float moveDistance = 4.0f;
        [SerializeField] Vector3 moveAxis = Vector3.right;
        [SerializeField] float bounceHeight = 1.6f;
        [SerializeField] float fallHeight = 5.0f;
        [SerializeField] float fallPauseSeconds = 1.2f;

        [Header("Energy Barrier Toggle")]
        [SerializeField] float activeDuration = 2.2f;
        [SerializeField] float inactiveDuration = 2.0f;
        [SerializeField] GameObject[] barrierVisuals;

        Vector3 startPos;
        float lastHitTime = -10f;
        float cycleTimer;
        bool barrierActive = true;
        float fallProgress;
        bool fallingDown = true;
        float fallWaitUntil;
        Collider[] allColliders;

        void Awake()
        {
            startPos = transform.position;
            allColliders = GetComponentsInChildren<Collider>(true);

            // Ensure there is at least one trigger collider to detect the player
            bool hasTrigger = false;
            for (int i = 0; i < allColliders.Length; i++)
            {
                if (allColliders[i].isTrigger) { hasTrigger = true; break; }
            }
            if (!hasTrigger && obstacleType != ObstacleType.StaticCrate)
            {
                var trigger = gameObject.AddComponent<SphereCollider>();
                trigger.isTrigger = true;
                trigger.radius = 0.85f;
                allColliders = GetComponentsInChildren<Collider>(true);
            }
        }

        void Update()
        {
            switch (obstacleType)
            {
                case ObstacleType.FallingBlock:
                    UpdateFallingBlock();
                    break;
                case ObstacleType.FlyingAcross:
                    UpdateFlyingAcross();
                    break;
                case ObstacleType.EnergyBarrier:
                    UpdateEnergyBarrier();
                    break;
                case ObstacleType.BouncingBall:
                    UpdateBouncingBall();
                    break;
                case ObstacleType.RollingRock:
                    UpdateRollingRock();
                    break;
                case ObstacleType.ChemicalPuddle:
                    float pulse = 1f + 0.04f * Mathf.Sin(Time.time * 4f);
                    transform.localScale = new Vector3(transform.localScale.x, transform.localScale.y, transform.localScale.z) * (pulse / Mathf.Max(0.95f, transform.localScale.y > 0 ? 1f : 1f));
                    break;
            }
        }

        void UpdateFallingBlock()
        {
            if (Time.time < fallWaitUntil) return;

            if (fallingDown)
            {
                fallProgress += Time.deltaTime * (moveSpeed / Mathf.Max(0.5f, fallHeight));
                if (fallProgress >= 1f)
                {
                    fallProgress = 1f;
                    fallingDown = false;
                    fallWaitUntil = Time.time + fallPauseSeconds;
                }
            }
            else
            {
                fallProgress -= Time.deltaTime * 1.4f;
                if (fallProgress <= 0f)
                {
                    fallProgress = 0f;
                    fallingDown = true;
                    fallWaitUntil = Time.time + 0.5f;
                }
            }

            float y = Mathf.Lerp(startPos.y + fallHeight, startPos.y, fallProgress * fallProgress);
            transform.position = new Vector3(startPos.x, y, startPos.z);
        }

        void UpdateFlyingAcross()
        {
            Vector3 axis = moveAxis.sqrMagnitude > 0.001f ? moveAxis.normalized : Vector3.right;
            float offset = Mathf.Sin(Time.time * moveSpeed) * moveDistance;
            float bob = Mathf.Sin(Time.time * moveSpeed * 2f) * 0.25f;
            transform.position = startPos + axis * offset + Vector3.up * bob;
            transform.Rotate(Vector3.up, 120f * Time.deltaTime, Space.Self);
        }

        void UpdateEnergyBarrier()
        {
            cycleTimer += Time.deltaTime;
            float limit = barrierActive ? activeDuration : inactiveDuration;
            if (cycleTimer >= limit)
            {
                cycleTimer = 0f;
                barrierActive = !barrierActive;

                if (barrierVisuals != null)
                {
                    for (int i = 0; i < barrierVisuals.Length; i++)
                    {
                        if (barrierVisuals[i] != null) barrierVisuals[i].SetActive(barrierActive);
                    }
                }
                for (int i = 0; i < allColliders.Length; i++)
                {
                    if (allColliders[i] != null) allColliders[i].enabled = barrierActive;
                }
            }
        }

        void UpdateBouncingBall()
        {
            Vector3 axis = moveAxis.sqrMagnitude > 0.001f ? moveAxis.normalized : Vector3.right;
            float offset = Mathf.Sin(Time.time * (moveSpeed * 0.6f)) * moveDistance;
            float bounce = Mathf.Abs(Mathf.Sin(Time.time * moveSpeed * 1.4f)) * bounceHeight;
            transform.position = startPos + axis * offset + Vector3.up * bounce;
            transform.Rotate(Vector3.forward, 180f * Time.deltaTime, Space.Self);
        }

        void UpdateRollingRock()
        {
            Vector3 axis = moveAxis.sqrMagnitude > 0.001f ? moveAxis.normalized : Vector3.right;
            float prevOffset = Mathf.Sin((Time.time - Time.deltaTime) * (moveSpeed * 0.55f)) * moveDistance;
            float offset = Mathf.Sin(Time.time * (moveSpeed * 0.55f)) * moveDistance;
            transform.position = startPos + axis * offset;

            float delta = offset - prevOffset;
            Vector3 rollAxis = Vector3.Cross(Vector3.up, axis);
            transform.Rotate(rollAxis, delta * 95f, Space.World);
        }

        void OnTriggerEnter(Collider other) => TryApplyPenalty(other);
        void OnTriggerStay(Collider other) => TryApplyPenalty(other);

        void TryApplyPenalty(Collider other)
        {
            if (obstacleType == ObstacleType.EnergyBarrier && !barrierActive) return;
            if (obstacleType == ObstacleType.StaticCrate) return;
            if (Time.time - lastHitTime < hitCooldown) return;
            if (other.GetComponentInParent<PlayerController>() == null) return;

            lastHitTime = Time.time;

            if (penaltyPoints > 0 && GameSession.Instance != null)
            {
                int delta = GameSession.Instance.AddMindChallengePoints(-penaltyPoints);
                var hud = FindAnyObjectByType<HUDController>();
                if (hud != null)
                {
                    if (GameSession.Instance.CurrentMission != null)
                    {
                        hud.Refresh(GameSession.Instance.CurrentMission);
                    }
                    hud.Toast(delta < 0 ? $"Hit Obstacle! {delta} Points!" : "Watch out for obstacles!");
                }
            }
        }
    }
}
