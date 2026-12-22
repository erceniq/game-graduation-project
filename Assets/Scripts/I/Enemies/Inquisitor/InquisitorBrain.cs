using System;
using UnityEngine;
using HUMAN.Core;
using HUMAN.Combat;
using HUMAN.Enemy;
using HUMAN.Enemies.Common;

namespace HUMAN.Enemies.Inquisitor
{
    [SelectionBase]
    public class InquisitorBrain : MonoBehaviour, IDamageable, IPoiseDamageable, IEnemyStatusProvider, IParryReactable
    {
        public enum InquisitorState
        {
            Anchor,
            AimingPierce,
            AimingMark,
            Staggered,
            Dead
        }

        [Header("Health & Poise")]
        [SerializeField] private float maxHealth = 95f;
        [SerializeField] private PoiseSystem poiseSystem;

        [Header("Perception & Teleport")]
        [SerializeField] private Transform target;
        [SerializeField] private float detectionRadius = 6.1f;
        [SerializeField] private float loseAggroRadius = 8.8f;
        [SerializeField] private float maxVerticalDetectionDiff = 4.2f;
        [SerializeField] private bool requireVisibleInCamera = true;
        [SerializeField, Range(0f, 0.25f)] private float cameraViewportMargin = 0.05f;
        [SerializeField] private float closeTeleportRadius = 3.0f;
        [SerializeField] private float teleportDistance = 6.5f;
        [SerializeField] private float teleportCooldown = 4.0f;

        [Header("Wall-Piercing & Mark Attacks")]
        [SerializeField] private Transform muzzlePoint;
        [SerializeField] private float attackCooldown = 2.1f;
        [SerializeField] private float pierceChargeDuration = 0.85f;
        [SerializeField] private float pierceSpeed = 24f;
        [SerializeField] private float pierceDamage = 15f;
        [SerializeField] private float markChargeDuration = 0.70f;
        [SerializeField] private float markSpeed = 19f;
        [SerializeField] private float markDamage = 10f;
        [SerializeField] private float markDuration = 4.5f;
        [SerializeField] private float markMultiplier = 1.35f;
        [SerializeField] private float staggerDuration = 1.30f;

        [Header("Visual References")]
        [SerializeField] private Renderer[] emblemRenderers;
        [SerializeField] private Light chargeLight;
        [SerializeField] private LineRenderer sightlineRenderer;
        [SerializeField] private EnemyLootDropper lootDropper;
        [SerializeField] private EnemyProceduralRig proceduralRig;

        private Rigidbody rb;
        private UnpushableKinematicMotor25D kinematicMotor;
        private float currentHealth;
        private bool isAlive = true;
        private bool isInitialized = false;
        private bool hasAggro = false;
        private float zLock = 0f;
        private float attackTimer = 0f;
        private float teleportTimer = 0f;
        private float stateTimer = 0f;
        private int shotCounter = 0;
        private Vector3 lockedAimDir = Vector3.left;
        private InquisitorState currentState = InquisitorState.Anchor;
        private MaterialPropertyBlock propBlock;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        public float CurrentHealth => currentHealth;
        public float MaxHealth => maxHealth;
        public bool IsAlive => isAlive;
        public bool IsStaggered => currentState == InquisitorState.Staggered;
        public Transform Target => target;
        public PoiseSystem PoiseSystem => poiseSystem;
        public InquisitorState CurrentState => currentState;

        public event Action<float, float> OnHealthChanged;
        public event Action OnDeath;
        public event Action<bool> OnStaggerStateChanged;

        public void EnsureInitialized()
        {
            if (isInitialized) return;
            isInitialized = true;

            currentHealth = maxHealth;
            isAlive = true;
            zLock = 0f;
            propBlock = new MaterialPropertyBlock();

            Vector3 p = transform.position;
            p.z = zLock;
            transform.position = p;

            if (rb == null) rb = GetComponent<Rigidbody>();
            if (kinematicMotor == null) kinematicMotor = GetComponent<UnpushableKinematicMotor25D>();
            if (kinematicMotor != null) kinematicMotor.EnsureInitialized();
            if (rb != null)
            {
                rb.constraints = RigidbodyConstraints.FreezePositionZ |
                                 RigidbodyConstraints.FreezeRotationX |
                                 RigidbodyConstraints.FreezeRotationY |
                                 RigidbodyConstraints.FreezeRotationZ;
                rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            }

            if (poiseSystem == null) poiseSystem = GetComponent<PoiseSystem>();
            if (poiseSystem != null)
            {
                poiseSystem.EnsureInitialized();
                poiseSystem.OnPoiseBroken -= HandlePoiseBroken;
                poiseSystem.OnPoiseBroken += HandlePoiseBroken;
            }

            if (lootDropper == null) lootDropper = GetComponent<EnemyLootDropper>();
            if (lootDropper != null) lootDropper.EnsureInitialized();

            if (muzzlePoint == null) muzzlePoint = transform.Find("MuzzlePoint");
            if (chargeLight == null) chargeLight = GetComponentInChildren<Light>(true);
            if (proceduralRig == null) proceduralRig = GetComponent<EnemyProceduralRig>();
            if (proceduralRig != null) proceduralRig.EnsureInitialized();
            if (sightlineRenderer == null)
            {
                sightlineRenderer = GetComponentInChildren<LineRenderer>(true);
            }
            if (sightlineRenderer != null)
            {
                sightlineRenderer.useWorldSpace = true;
                sightlineRenderer.positionCount = 2;
                sightlineRenderer.enabled = false;
            }

            GroundEnemyProjectileBridge bridge = GetComponent<GroundEnemyProjectileBridge>();
            if (bridge == null) bridge = gameObject.AddComponent<GroundEnemyProjectileBridge>();
            bridge.Configure(gameObject, 18f, 16f);

            attackTimer = UnityEngine.Random.Range(0.7f, 1.3f);
            SetEmblemGlow(new Color(0.95f, 0.22f, 0.20f, 1f), 1.3f, false);
        }

        private void Awake()
        {
            EnsureInitialized();
        }

        private void OnEnable()
        {
            EnsureInitialized();
            if (poiseSystem != null)
            {
                poiseSystem.OnPoiseBroken -= HandlePoiseBroken;
                poiseSystem.OnPoiseBroken += HandlePoiseBroken;
            }
        }

        private void OnDisable()
        {
            if (poiseSystem != null)
            {
                poiseSystem.OnPoiseBroken -= HandlePoiseBroken;
            }
        }

        private void Start()
        {
            EnsureInitialized();
            ResolveTarget();
        }

        private void ResolveTarget()
        {
            GameObject p = GameObject.FindGameObjectWithTag("Player");
            if (p != null) target = p.transform;
        }

        private void Update()
        {
            if (!isAlive) return;
            if (target == null || !target.gameObject.activeInHierarchy) ResolveTarget();

            if (attackTimer > 0f) attackTimer -= Time.deltaTime;
            if (teleportTimer > 0f) teleportTimer -= Time.deltaTime;

            float dist = target != null ? Vector2.Distance(transform.position, target.position) : float.MaxValue;

            switch (currentState)
            {
                case InquisitorState.Anchor:
                    if (!hasAggro)
                    {
                        if (EnemyDetectionHelper.CanAcquireTarget(transform, target, detectionRadius, maxVerticalDetectionDiff, requireVisibleInCamera, cameraViewportMargin, false, 1.0f))
                        {
                            hasAggro = true;
                        }
                    }
                    else if (target == null || dist > loseAggroRadius)
                    {
                        hasAggro = false;
                    }

                    if (hasAggro && target != null)
                    {
                        FaceTarget();
                        if (dist <= closeTeleportRadius && teleportTimer <= 0f)
                        {
                            TryTeleportAway();
                            break;
                        }
                        if (attackTimer <= 0f)
                        {
                            shotCounter++;
                            bool useMark = (shotCounter % 3 == 0);
                            ChangeState(useMark ? InquisitorState.AimingMark : InquisitorState.AimingPierce);
                        }
                    }
                    break;

                case InquisitorState.AimingPierce:
                    stateTimer -= Time.deltaTime;
                    if (stateTimer > 0.20f && target != null)
                    {
                        FaceTarget();
                        lockedAimDir = ComputeAimDirection();
                    }
                    if (proceduralRig != null) proceduralRig.SetPose(EnemyRigPose.Telegraph, 1f - Mathf.Clamp01(stateTimer / Mathf.Max(0.05f, pierceChargeDuration)));
                    UpdateSightline(true, new Color(1.0f, 0.16f, 0.20f, 0.85f), stateTimer <= 0.20f);
                    if (stateTimer <= 0f)
                    {
                        FireBeam(InquisitorBeam.BeamKind.WallPiercingLance);
                        if (proceduralRig != null) proceduralRig.TriggerRecoil(0.42f);
                        attackTimer = attackCooldown;
                        ChangeState(InquisitorState.Anchor);
                    }
                    break;

                case InquisitorState.AimingMark:
                    stateTimer -= Time.deltaTime;
                    if (stateTimer > 0.18f && target != null)
                    {
                        FaceTarget();
                        lockedAimDir = ComputeAimDirection();
                    }
                    if (proceduralRig != null) proceduralRig.SetPose(EnemyRigPose.Telegraph, 1f - Mathf.Clamp01(stateTimer / Mathf.Max(0.05f, markChargeDuration)));
                    UpdateSightline(true, new Color(1.0f, 0.75f, 0.15f, 0.85f), stateTimer <= 0.18f);
                    if (stateTimer <= 0f)
                    {
                        FireBeam(InquisitorBeam.BeamKind.MarkBeam);
                        if (proceduralRig != null) proceduralRig.TriggerRecoil(0.35f);
                        attackTimer = attackCooldown;
                        ChangeState(InquisitorState.Anchor);
                    }
                    break;

                case InquisitorState.Staggered:
                    if (proceduralRig != null) proceduralRig.SetPose(EnemyRigPose.Staggered);
                    stateTimer -= Time.deltaTime;
                    if (stateTimer <= 0f)
                    {
                        ChangeState(InquisitorState.Anchor);
                    }
                    break;
            }

            if (proceduralRig != null && currentState == InquisitorState.Anchor)
            {
                proceduralRig.SetPose(EnemyRigPose.Idle);
            }

            LockZ();
        }

        private void FixedUpdate()
        {
            if (!isAlive || rb == null) return;
            if (kinematicMotor != null)
            {
                kinematicMotor.MoveHorizontal(0f, Time.fixedDeltaTime);
            }
            else if (!rb.isKinematic)
            {
                rb.linearVelocity = new Vector3(0f, rb.linearVelocity.y, 0f);
            }
            LockZ();
        }

        private void LateUpdate()
        {
            LockZ();
        }

        private void ChangeState(InquisitorState next)
        {
            bool wasStag = currentState == InquisitorState.Staggered;
            currentState = next;
            bool isStag = next == InquisitorState.Staggered;
            if (wasStag != isStag) OnStaggerStateChanged?.Invoke(isStag);

            UpdateSightline(false, Color.red, false);

            if (next == InquisitorState.AimingPierce)
            {
                stateTimer = pierceChargeDuration;
                lockedAimDir = ComputeAimDirection();
                SetEmblemGlow(new Color(1.0f, 0.16f, 0.22f, 1f), 3.2f, true);
            }
            else if (next == InquisitorState.AimingMark)
            {
                stateTimer = markChargeDuration;
                lockedAimDir = ComputeAimDirection();
                SetEmblemGlow(new Color(1.0f, 0.74f, 0.14f, 1f), 3.5f, true);
            }
            else if (next == InquisitorState.Staggered)
            {
                stateTimer = staggerDuration;
                SetEmblemGlow(new Color(0.25f, 0.85f, 1.0f, 1f), 0.6f, false);
            }
            else
            {
                SetEmblemGlow(new Color(0.95f, 0.22f, 0.20f, 1f), 1.3f, false);
            }
        }

        public InquisitorBeam FireBeam(InquisitorBeam.BeamKind kind)
        {
            Vector3 origin = muzzlePoint != null ? muzzlePoint.position : (transform.position + Vector3.up * 1.4f);
            origin.z = zLock;
            Vector3 dir = lockedAimDir.sqrMagnitude > 0.001f ? lockedAimDir : ComputeAimDirection();

            float spd = kind == InquisitorBeam.BeamKind.WallPiercingLance ? pierceSpeed : markSpeed;
            float dmg = kind == InquisitorBeam.BeamKind.WallPiercingLance ? pierceDamage : markDamage;

            return InquisitorBeam.Spawn(origin, dir, this, kind, spd, dmg, markDuration, markMultiplier, zLock);
        }

        private Vector3 ComputeAimDirection()
        {
            Vector3 origin = muzzlePoint != null ? muzzlePoint.position : (transform.position + Vector3.up * 1.4f);
            origin.z = zLock;
            if (target == null) return new Vector3(transform.forward.x >= 0f ? 1f : -1f, 0f, 0f);
            Vector3 tPos = target.position + Vector3.up * 0.9f;
            tPos.z = zLock;
            Vector3 diff = tPos - origin;
            diff.z = 0f;
            return diff.sqrMagnitude > 0.0001f ? diff.normalized : Vector3.left;
        }

        private void UpdateSightline(bool active, Color c, bool lockedFlash)
        {
            if (sightlineRenderer == null) return;
            sightlineRenderer.enabled = active;
            if (!active) return;

            Vector3 origin = muzzlePoint != null ? muzzlePoint.position : (transform.position + Vector3.up * 1.4f);
            origin.z = zLock;
            sightlineRenderer.SetPosition(0, origin);
            sightlineRenderer.SetPosition(1, origin + lockedAimDir * 24f);
            Color finalCol = lockedFlash ? Color.Lerp(c, Color.white, 0.55f) : c;
            sightlineRenderer.startColor = finalCol;
            sightlineRenderer.endColor = new Color(finalCol.r, finalCol.g, finalCol.b, 0.15f);
            float w = lockedFlash ? 0.075f : 0.032f;
            sightlineRenderer.startWidth = w;
            sightlineRenderer.endWidth = w;
        }

        private void TryTeleportAway()
        {
            if (target == null) return;
            float awayX = transform.position.x >= target.position.x ? 1f : -1f;
            float[] candidateOffsets = new float[] { awayX * teleportDistance, awayX * (teleportDistance * 0.6f), -awayX * (teleportDistance * 0.8f) };

            for (int i = 0; i < candidateOffsets.Length; i++)
            {
                Vector3 candidate = transform.position + new Vector3(candidateOffsets[i], 0.5f, 0f);
                if (EnemyEnvironmentHelper.TryFindSafeGroundSpot(transform, candidate, 6.0f, out Vector3 safePos))
                {
                    if (CombatFeedbackController.HasInstance)
                    {
                        CombatFeedbackController.Instance.SpawnImpactSparks(transform.position + Vector3.up * 0.9f, Vector3.up);
                    }
                    transform.position = safePos;
                    teleportTimer = teleportCooldown;
                    FaceTarget();
                    return;
                }
            }
        }

        public void HandleReflectedLanceHit(Vector3 hitPoint, Vector3 hitDir, float reflectedDamage)
        {
            if (!isAlive) return;
            DamageData dmg = new DamageData
            {
                Amount = reflectedDamage,
                PoiseDamage = poiseSystem != null ? poiseSystem.MaxPoise : 50f,
                HitPoint = hitPoint,
                HitDirection = hitDir,
                Instigator = target != null ? target.gameObject : null,
                IsParryable = false
            };

            TakeDamage(dmg);
            if (isAlive)
            {
                if (poiseSystem != null) poiseSystem.TakePoiseDamage(poiseSystem.MaxPoise);
                ChangeState(InquisitorState.Staggered);
            }
        }

        private void FaceTarget()
        {
            if (target == null) return;
            float dx = target.position.x - transform.position.x;
            if (Mathf.Abs(dx) < 0.05f) return;
            transform.rotation = Quaternion.Euler(0f, dx >= 0f ? 90f : -90f, 0f);
        }

        private void LockZ()
        {
            Vector3 p = transform.position;
            if (Mathf.Abs(p.z - zLock) > 0.0005f)
            {
                p.z = zLock;
                transform.position = p;
            }
            if (rb != null && !rb.isKinematic && Mathf.Abs(rb.linearVelocity.z) > 0.0005f)
            {
                Vector3 v = rb.linearVelocity;
                v.z = 0f;
                rb.linearVelocity = v;
            }
        }

        private void SetEmblemGlow(Color c, float emission, bool lightOn)
        {
            if (emblemRenderers != null && propBlock != null)
            {
                for (int i = 0; i < emblemRenderers.Length; i++)
                {
                    if (emblemRenderers[i] == null) continue;
                    emblemRenderers[i].GetPropertyBlock(propBlock);
                    propBlock.SetColor(BaseColorId, c);
                    propBlock.SetColor(ColorId, c);
                    propBlock.SetColor(EmissionColorId, c * emission);
                    emblemRenderers[i].SetPropertyBlock(propBlock);
                }
            }
            if (chargeLight != null)
            {
                chargeLight.enabled = lightOn;
                chargeLight.color = c;
                chargeLight.intensity = lightOn ? emission * 1.3f : 0f;
            }
        }

        public void TakeDamage(DamageData damage)
        {
            if (!isAlive) return;
            currentHealth = Mathf.Max(0f, currentHealth - damage.Amount);
            OnHealthChanged?.Invoke(currentHealth, maxHealth);
            if (currentHealth > 0f) hasAggro = true;
            if (proceduralRig != null) proceduralRig.TriggerHitFlash();

            if (CombatFeedbackController.HasInstance)
            {
                Vector3 pt = damage.HitPoint != Vector3.zero ? damage.HitPoint : transform.position;
                Vector3 dir = damage.HitDirection != Vector3.zero ? damage.HitDirection : Vector3.right;
                CombatFeedbackController.Instance.TriggerEnemyHitFeedback(gameObject, pt, dir);
            }

            if (currentHealth <= 0f)
            {
                Die();
            }
        }

        public void TakePoiseDamage(float poiseDamage)
        {
            if (!isAlive || poiseSystem == null) return;
            poiseSystem.TakePoiseDamage(poiseDamage);
        }

        public void TriggerParried()
        {
            if (!isAlive) return;
            ChangeState(InquisitorState.Staggered);
        }

        private void HandlePoiseBroken()
        {
            if (!isAlive) return;
            if (CombatFeedbackController.HasInstance)
            {
                CombatFeedbackController.Instance.TriggerPoiseBreakFeedback(transform.position);
            }
            ChangeState(InquisitorState.Staggered);
        }

        private void Die()
        {
            if (!isAlive) return;
            isAlive = false;
            currentState = InquisitorState.Dead;
            UpdateSightline(false, Color.red, false);
            OnDeath?.Invoke();
            if (lootDropper != null && !lootDropper.HasDropped) lootDropper.DropLoot();
            EnemyProceduralRig.SpawnDeathBurst(transform.position + Vector3.up * 1.1f, new Color(1.0f, 0.20f, 0.20f, 1f), new Color(1.0f, 0.78f, 0.16f, 1f));
            gameObject.SetActive(false);
            Destroy(gameObject, 0.05f);
        }

#if UNITY_EDITOR
        private void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireSphere(transform.position, detectionRadius);
            Gizmos.color = Color.cyan;
            Gizmos.DrawWireSphere(transform.position, loseAggroRadius);
        }
#endif
    }
}
