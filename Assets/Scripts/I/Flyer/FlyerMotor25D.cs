using UnityEngine;

namespace HUMAN.Flyer
{
    public class FlyerMotor25D : MonoBehaviour
    {
        [Header("Flight & Orbit")]
        [SerializeField] private float hoverMoveSpeed = 11.2f;
        [SerializeField] private float hoverAcceleration = 28.0f;
        [SerializeField] private float oscillationFreqX = 2.35f;
        [SerializeField] private float oscillationFreqY = 4.40f;
        [SerializeField] private float oscillationAmpX = 1.75f;
        [SerializeField] private float oscillationAmpY = 1.05f;
        [SerializeField] private float dynamicShiftIntervalMin = 1.0f;
        [SerializeField] private float dynamicShiftIntervalMax = 1.7f;
        [SerializeField] private float dynamicAltitudeAmplitude = 1.25f;
        [SerializeField] private float dynamicRadiusAmplitude = 1.10f;
        [SerializeField] private float separationRadius = 2.00f;
        [SerializeField] private float separationWeight = 4.80f;

        [Header("Obstacle Avoidance")]
        [SerializeField] private float avoidanceProbeRadius = 0.46f;
        [SerializeField] private float avoidanceDistance = 1.55f;
        [SerializeField] private float avoidanceWeight = 7.50f;
        [SerializeField] private float minGroundClearance = 1.55f;
        [SerializeField] private LayerMask environmentMask = ~0;

        [Header("Evade Dash")]
        [SerializeField] private float evadeSpeed = 21.5f;
        [SerializeField] private float evadeDuration = 0.15f;
        [SerializeField] private TrailRenderer dashTrail;

        private Rigidbody rb;
        private float zPositionLock = 0f;
        private float phaseOffset = 0f;
        private float evadeTimer = 0f;
        private Vector2 evadeVelocity = Vector2.zero;
        private Vector2 lungeVelocity = Vector2.zero;
        private bool isLunging = false;
        private Vector2 currentVelocity2D = Vector2.zero;
        private bool isAirborne = true;
        private float dynamicShiftTimer = 0f;
        private Vector2 dynamicSlotOffset = Vector2.zero;
        private Vector2 dynamicSlotTarget = Vector2.zero;

        public Vector2 CurrentVelocity2D => currentVelocity2D;
        public float EvadeDuration => evadeDuration;
        public bool IsEvading => evadeTimer > 0f;
        public float FacingSign => transform.forward.x >= 0f ? 1f : -1f;

        private static readonly Vector2[] ProbeDirections = new Vector2[]
        {
            Vector2.right,
            Vector2.left,
            Vector2.up,
            Vector2.down,
            new Vector2(0.707f, 0.707f),
            new Vector2(-0.707f, 0.707f),
            new Vector2(0.707f, -0.707f),
            new Vector2(-0.707f, -0.707f)
        };

        public void EnsureInitialized(float zLock)
        {
            if (rb == null) rb = GetComponent<Rigidbody>();
            zPositionLock = zLock;
            phaseOffset = (Mathf.Abs(GetInstanceID()) % 100) * 0.13f;

            if (dashTrail == null)
            {
                Transform t = transform.Find("DashTrail");
                if (t != null) dashTrail = t.GetComponent<TrailRenderer>();
            }
            if (dashTrail != null)
            {
                dashTrail.emitting = false;
            }

            if (rb != null)
            {
                rb.constraints = RigidbodyConstraints.FreezePositionZ |
                                 RigidbodyConstraints.FreezeRotationX |
                                 RigidbodyConstraints.FreezeRotationY |
                                 RigidbodyConstraints.FreezeRotationZ;
                rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            }

            SetAirbornePhysics(true);
            LockZ();
        }

        public void SetAirbornePhysics(bool airborne)
        {
            isAirborne = airborne;
            if (rb != null)
            {
                rb.useGravity = !airborne;
                rb.linearDamping = airborne ? 5.0f : 1.4f;
                if (airborne)
                {
                    rb.linearVelocity = new Vector3(rb.linearVelocity.x, rb.linearVelocity.y, 0f);
                }
            }
        }

        public void SteerOrbit(FlyerBrain owner, Vector2 slotWorldXY, float fixedDeltaTime)
        {
            if (!isAirborne) SetAirbornePhysics(true);

            dynamicShiftTimer -= fixedDeltaTime;
            if (dynamicShiftTimer <= 0f)
            {
                dynamicShiftTimer = Random.Range(dynamicShiftIntervalMin, dynamicShiftIntervalMax);
                dynamicSlotTarget = new Vector2(
                    Random.Range(-dynamicRadiusAmplitude, dynamicRadiusAmplitude),
                    Random.Range(-dynamicAltitudeAmplitude * 0.65f, dynamicAltitudeAmplitude)
                );
            }
            dynamicSlotOffset = Vector2.Lerp(dynamicSlotOffset, dynamicSlotTarget, fixedDeltaTime * 3.8f);

            float t = Time.time + phaseOffset;
            Vector2 lissajous = new Vector2(
                Mathf.Sin(t * oscillationFreqX) * oscillationAmpX,
                Mathf.Sin(t * oscillationFreqY) * oscillationAmpY
            );

            Vector2 desiredPos = slotWorldXY + dynamicSlotOffset + lissajous;
            Vector2 myPos = new Vector2(transform.position.x, transform.position.y);
            Vector2 toTarget = desiredPos - myPos;

            Vector2 desiredVel = toTarget.magnitude > 0.08f
                ? toTarget.normalized * Mathf.Min(hoverMoveSpeed, toTarget.magnitude * 3.4f)
                : Vector2.zero;

            if (FlyerSquadCoordinator.HasInstance)
            {
                desiredVel += FlyerSquadCoordinator.Instance.GetSeparationVector(owner, separationRadius) * separationWeight;
            }

            desiredVel += ComputeAvoidanceForce();

            if (desiredVel.magnitude > hoverMoveSpeed * 1.35f)
            {
                desiredVel = desiredVel.normalized * (hoverMoveSpeed * 1.35f);
            }

            currentVelocity2D = Vector2.MoveTowards(currentVelocity2D, desiredVel, hoverAcceleration * fixedDeltaTime);
            ApplyVelocity2D(currentVelocity2D);
            LockZ();
        }

        public void HoverBrake(float fixedDeltaTime)
        {
            if (!isAirborne) SetAirbornePhysics(true);
            Vector2 avoid = ComputeAvoidanceForce() * 0.5f;
            currentVelocity2D = Vector2.MoveTowards(currentVelocity2D, avoid, hoverAcceleration * 1.25f * fixedDeltaTime);
            ApplyVelocity2D(currentVelocity2D);
            LockZ();
        }

        public void StartEvadeDash(Vector2 direction)
        {
            if (!isAirborne) SetAirbornePhysics(true);

            if (direction.sqrMagnitude < 0.001f)
            {
                direction = new Vector2(-FacingSign, 0.55f);
            }
            direction.Normalize();

            direction = ResolveClearDashDirection(direction);
            evadeVelocity = direction * evadeSpeed;
            evadeTimer = evadeDuration;
            currentVelocity2D = evadeVelocity;

            if (dashTrail != null)
            {
                dashTrail.Clear();
                dashTrail.emitting = true;
            }

            ApplyVelocity2D(evadeVelocity);
            LockZ();
        }

        public bool UpdateEvadeDash(float fixedDeltaTime)
        {
            if (evadeTimer <= 0f)
            {
                StopEvadeDash();
                return false;
            }

            Vector3 dir3 = new Vector3(evadeVelocity.x, evadeVelocity.y, 0f).normalized;
            if (HasBlockingEnvironment(transform.position, dir3, avoidanceProbeRadius + 0.45f))
            {
                StopEvadeDash();
                return false;
            }

            ApplyVelocity2D(evadeVelocity);
            LockZ();
            evadeTimer -= fixedDeltaTime;

            if (evadeTimer <= 0f)
            {
                StopEvadeDash();
                return false;
            }

            return true;
        }

        public void StopEvadeDash()
        {
            evadeTimer = 0f;
            evadeVelocity = Vector2.zero;
            if (dashTrail != null)
            {
                dashTrail.emitting = false;
            }
            currentVelocity2D *= 0.35f;
            ApplyVelocity2D(currentVelocity2D);
        }

        public void StartCloseLunge(Vector2 direction, float speed)
        {
            if (!isAirborne) SetAirbornePhysics(true);
            if (direction.sqrMagnitude < 0.001f)
            {
                direction = new Vector2(FacingSign, -0.2f);
            }
            direction.Normalize();

            isLunging = true;
            lungeVelocity = direction * Mathf.Max(8f, speed);
            currentVelocity2D = lungeVelocity;

            if (dashTrail != null)
            {
                dashTrail.Clear();
                dashTrail.emitting = true;
            }

            ApplyVelocity2D(lungeVelocity);
            LockZ();
        }

        public bool UpdateCloseLunge(float fixedDeltaTime)
        {
            if (!isLunging) return false;

            Vector3 dir3 = new Vector3(lungeVelocity.x, lungeVelocity.y, 0f).normalized;
            if (HasBlockingEnvironment(transform.position, dir3, avoidanceProbeRadius + 0.35f))
            {
                StopCloseLunge();
                return false;
            }

            ApplyVelocity2D(lungeVelocity);
            LockZ();
            return true;
        }

        public void StopCloseLunge()
        {
            if (!isLunging) return;
            isLunging = false;
            lungeVelocity = Vector2.zero;
            if (dashTrail != null)
            {
                dashTrail.emitting = false;
            }
            currentVelocity2D *= 0.3f;
            ApplyVelocity2D(currentVelocity2D);
        }

        public void ApplyAirborneKnockback(Vector2 impulse)
        {
            SetAirbornePhysics(true);
            if (dashTrail != null) dashTrail.emitting = false;
            evadeTimer = 0f;
            evadeVelocity = Vector2.zero;
            currentVelocity2D = impulse;
            ApplyVelocity2D(currentVelocity2D);
            LockZ();
        }

        public void UpdateAirborneWobble(float fixedDeltaTime)
        {
            if (!isAirborne) SetAirbornePhysics(true);
            Vector2 avoid = ComputeAvoidanceForce() * 0.85f;
            Vector2 wobbleDrift = new Vector2(Mathf.Sin(Time.time * 22f) * 1.1f, Mathf.Cos(Time.time * 18f) * 0.7f);
            Vector2 targetVel = avoid + wobbleDrift;
            currentVelocity2D = Vector2.Lerp(currentVelocity2D, targetVel, fixedDeltaTime * 6.5f);
            ApplyVelocity2D(currentVelocity2D);
            LockZ();
        }

        public void ApplyDropImpulse(Vector2 impulse)
        {
            SetAirbornePhysics(false);
            if (dashTrail != null) dashTrail.emitting = false;
            if (rb != null && !rb.isKinematic)
            {
                rb.linearVelocity = new Vector3(impulse.x, impulse.y, 0f);
            }
            currentVelocity2D = impulse;
            LockZ();
        }

        public void StopHorizontalOnGround()
        {
            if (rb != null && !rb.isKinematic)
            {
                rb.linearVelocity = new Vector3(Mathf.Lerp(rb.linearVelocity.x, 0f, Time.fixedDeltaTime * 8f), rb.linearVelocity.y, 0f);
            }
            LockZ();
        }

        public void FaceHorizontal(float deltaX)
        {
            if (Mathf.Abs(deltaX) < 0.05f) return;
            float angleY = deltaX >= 0f ? 90f : -90f;
            transform.rotation = Quaternion.Euler(0f, angleY, 0f);
        }

        public bool IsGrounded()
        {
            RaycastHit[] hits = Physics.SphereCastAll(transform.position, avoidanceProbeRadius * 0.65f, Vector3.down, 0.55f, environmentMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < hits.Length; i++)
            {
                if (IsOwnOrPlayerCollider(hits[i].collider)) continue;
                return true;
            }
            return false;
        }

        public void LockZ()
        {
            Vector3 p = transform.position;
            if (Mathf.Abs(p.z - zPositionLock) > 0.0005f)
            {
                p.z = zPositionLock;
                transform.position = p;
            }
            if (rb != null && !rb.isKinematic && Mathf.Abs(rb.linearVelocity.z) > 0.0005f)
            {
                Vector3 v = rb.linearVelocity;
                v.z = 0f;
                rb.linearVelocity = v;
            }
        }

        private void ApplyVelocity2D(Vector2 vel)
        {
            if (rb != null && !rb.isKinematic)
            {
                rb.linearVelocity = new Vector3(vel.x, vel.y, 0f);
            }
            else
            {
                transform.position += new Vector3(vel.x, vel.y, 0f) * Time.fixedDeltaTime;
            }
        }

        private Vector2 ComputeAvoidanceForce()
        {
            Vector2 force = Vector2.zero;
            Vector3 origin = transform.position;

            for (int i = 0; i < ProbeDirections.Length; i++)
            {
                Vector2 dir2 = ProbeDirections[i];
                Vector3 dir3 = new Vector3(dir2.x, dir2.y, 0f);
                if (TryGetClosestEnvironmentHit(origin, dir3, avoidanceDistance, out RaycastHit hit))
                {
                    float factor = 1f - Mathf.Clamp01(hit.distance / avoidanceDistance);
                    force -= dir2 * (factor * avoidanceWeight);
                }
            }

            if (TryGetClosestEnvironmentHit(origin, Vector3.down, minGroundClearance, out RaycastHit groundHit))
            {
                float lift = (minGroundClearance - groundHit.distance) / minGroundClearance;
                force.y += lift * avoidanceWeight * 1.4f;
            }

            return force;
        }

        private Vector2 ResolveClearDashDirection(Vector2 preferred)
        {
            Vector2[] candidates = new Vector2[]
            {
                preferred,
                new Vector2(preferred.x, Mathf.Abs(preferred.y) + 0.55f).normalized,
                new Vector2(-preferred.x, 0.55f).normalized,
                new Vector2(preferred.x, -0.45f).normalized,
                Vector2.up
            };

            for (int i = 0; i < candidates.Length; i++)
            {
                Vector3 dir3 = new Vector3(candidates[i].x, candidates[i].y, 0f);
                if (!HasBlockingEnvironment(transform.position, dir3, 1.85f))
                {
                    return candidates[i];
                }
            }

            return Vector2.up;
        }

        private bool HasBlockingEnvironment(Vector3 origin, Vector3 dir, float distance)
        {
            return TryGetClosestEnvironmentHit(origin, dir, distance, out _);
        }

        private bool TryGetClosestEnvironmentHit(Vector3 origin, Vector3 dir, float distance, out RaycastHit closest)
        {
            closest = default;
            float bestDist = float.MaxValue;
            RaycastHit[] hits = Physics.SphereCastAll(origin, avoidanceProbeRadius * 0.65f, dir, distance, environmentMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < hits.Length; i++)
            {
                if (IsOwnOrPlayerCollider(hits[i].collider)) continue;
                if (hits[i].distance < bestDist)
                {
                    bestDist = hits[i].distance;
                    closest = hits[i];
                }
            }
            return bestDist < float.MaxValue;
        }

        private bool IsOwnOrPlayerCollider(Collider col)
        {
            if (col == null) return true;
            if (col.transform.IsChildOf(transform)) return true;
            if (col.transform.root != null && col.transform.root.CompareTag("Player")) return true;
            if (col.GetComponentInParent<FlyerBrain>() != null) return true;
            return false;
        }
    }
}
