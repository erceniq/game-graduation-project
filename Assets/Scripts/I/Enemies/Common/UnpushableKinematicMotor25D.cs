using UnityEngine;

namespace HUMAN.Enemies.Common
{
    public class UnpushableKinematicMotor25D : MonoBehaviour
    {
        [SerializeField] private float gravity = 19.62f;
        [SerializeField] private float maxFallSpeed = 22f;
        [SerializeField] private float probeRadius = 0.28f;
        [SerializeField] private float bodyHeight = 1.2f;
        [SerializeField] private float zLock = 0f;

        private Rigidbody rb;
        private CapsuleCollider cap;
        private Vector2 currentVel;
        private bool isGrounded;
        private bool initialized;

        public float CurrentVelocityX => currentVel.x;
        public float CurrentVelocityY => currentVel.y;
        public bool IsGrounded => isGrounded;

        private void Awake()
        {
            EnsureInitialized();
        }

        public void EnsureInitialized()
        {
            if (initialized) return;
            initialized = true;

            rb = GetComponent<Rigidbody>();
            cap = GetComponent<CapsuleCollider>();

            if (cap != null)
            {
                probeRadius = Mathf.Clamp(cap.radius * 0.9f, 0.18f, 0.45f);
                bodyHeight = Mathf.Max(0.5f, cap.height);
            }

            if (rb != null)
            {
                rb.isKinematic = true;
                rb.useGravity = false;
                rb.interpolation = RigidbodyInterpolation.Interpolate;
                rb.constraints = RigidbodyConstraints.FreezePositionZ |
                                 RigidbodyConstraints.FreezeRotationX |
                                 RigidbodyConstraints.FreezeRotationY |
                                 RigidbodyConstraints.FreezeRotationZ;
            }
        }

        public void SetVerticalVelocity(float vy)
        {
            currentVel.y = vy;
        }

        public void MoveHorizontal(float vx, float dt)
        {
            MoveXY(vx, currentVel.y, true, dt);
        }

        public void MoveXY(float vx, float vy, bool applyGravity, float dt)
        {
            EnsureInitialized();
            if (dt <= 0f) return;

            Vector3 pos = rb != null ? rb.position : transform.position;
            pos.z = zLock;

            float targetX = pos.x;
            float dx = vx * dt;
            if (Mathf.Abs(dx) > 0.0001f)
            {
                float dirX = Mathf.Sign(dx);
                float castDist = Mathf.Abs(dx) + probeRadius * 0.5f;
                Vector3 wallOrigin = new Vector3(pos.x, pos.y + Mathf.Min(0.65f, bodyHeight * 0.5f), zLock);
                bool blocked = false;
                RaycastHit[] wallHits = Physics.SphereCastAll(wallOrigin, probeRadius * 0.72f, new Vector3(dirX, 0f, 0f), castDist, ~0, QueryTriggerInteraction.Ignore);
                for (int i = 0; i < wallHits.Length; i++)
                {
                    if (EnemyEnvironmentHelper.IsHazardOrEntity(wallHits[i].collider, transform)) continue;
                    if (Mathf.Abs(wallHits[i].normal.x) > 0.6f)
                    {
                        blocked = true;
                        break;
                    }
                }
                if (!blocked)
                {
                    targetX += dx;
                }
                else
                {
                    vx = 0f;
                }
            }

            float nextVy = vy;
            float targetY = pos.y;
            bool groundedNow = false;

            if (applyGravity)
            {
                if (nextVy <= 0.05f)
                {
                    float probeStartY = pos.y + probeRadius + 0.12f;
                    float fallStep = Mathf.Abs(nextVy * dt) + 0.20f;
                    RaycastHit[] downHits = Physics.SphereCastAll(new Vector3(targetX, probeStartY, zLock), probeRadius * 0.85f, Vector3.down, fallStep + probeRadius + 0.12f, ~0, QueryTriggerInteraction.Ignore);
                    float bestGroundY = float.MinValue;
                    for (int i = 0; i < downHits.Length; i++)
                    {
                        if (EnemyEnvironmentHelper.IsHazardOrEntity(downHits[i].collider, transform)) continue;
                        if (downHits[i].normal.y < 0.45f) continue;
                        if (downHits[i].point.y > pos.y + 0.35f) continue;
                        if (downHits[i].point.y > bestGroundY)
                        {
                            bestGroundY = downHits[i].point.y;
                            groundedNow = true;
                        }
                    }

                    if (groundedNow && bestGroundY >= pos.y + nextVy * dt - 0.12f)
                    {
                        targetY = bestGroundY;
                        nextVy = 0f;
                    }
                    else
                    {
                        groundedNow = false;
                        nextVy = Mathf.Max(nextVy - gravity * dt, -maxFallSpeed);
                        targetY = pos.y + nextVy * dt;
                    }
                }
                else
                {
                    float upStep = nextVy * dt;
                    Vector3 headOrigin = new Vector3(targetX, pos.y + bodyHeight * 0.65f, zLock);
                    bool hitCeil = false;
                    RaycastHit[] upHits = Physics.SphereCastAll(headOrigin, probeRadius * 0.75f, Vector3.up, upStep + 0.15f, ~0, QueryTriggerInteraction.Ignore);
                    for (int i = 0; i < upHits.Length; i++)
                    {
                        if (EnemyEnvironmentHelper.IsHazardOrEntity(upHits[i].collider, transform)) continue;
                        if (upHits[i].normal.y < -0.45f)
                        {
                            hitCeil = true;
                            break;
                        }
                    }
                    if (hitCeil)
                    {
                        nextVy = 0f;
                    }
                    else
                    {
                        targetY = pos.y + upStep;
                        nextVy = Mathf.Max(nextVy - gravity * dt, -maxFallSpeed);
                    }
                }
            }
            else
            {
                targetY = pos.y + nextVy * dt;
            }

            isGrounded = groundedNow;
            currentVel = new Vector2(vx, nextVy);

            Vector3 nextPos = new Vector3(targetX, targetY, zLock);
            if (rb != null)
            {
                rb.MovePosition(nextPos);
            }
            else
            {
                transform.position = nextPos;
            }
        }
    }
}
