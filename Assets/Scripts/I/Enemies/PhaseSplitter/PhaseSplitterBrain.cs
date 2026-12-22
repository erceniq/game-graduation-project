using System;
using UnityEngine;
using HUMAN.Core;
using HUMAN.Combat;
using HUMAN.Enemy;
using HUMAN.Enemies.Common;

namespace HUMAN.Enemies.PhaseSplitter
{
    [SelectionBase]
    public class PhaseSplitterBrain : MonoBehaviour, IDamageable, IPoiseDamageable, IEnemyStatusProvider, IParryReactable
    {
        public enum SplitterState
        {
            GroundPatrol,
            ChargingOrb,
            BackstepSlide,
            Staggered,
            Dead
        }

        [Header("Health & Poise")]
        [SerializeField] private float maxHealth = 85f;
        [SerializeField] private PoiseSystem poiseSystem;

        [Header("Perception & Ground Movement")]
        [SerializeField] private Transform target;
        [SerializeField] private float detectionRadius = 4.9f;
        [SerializeField] private float loseAggroRadius = 7.0f;
        [SerializeField] private float maxVerticalDetectionDiff = 3.8f;
        [SerializeField] private bool requireVisibleInCamera = true;
        [SerializeField, Range(0f, 0.25f)] private float cameraViewportMargin = 0.05f;
        [SerializeField] private bool requireLineOfSight = true;
        [SerializeField] private float preferredMinDistance = 3.0f;
        [SerializeField] private float preferredMaxDistance = 4.6f;
        [SerializeField] private float closeBackstepRadius = 3.5f;
        [SerializeField] private float moveSpeed = 4.2f;
        [SerializeField] private float backstepSpeed = 12.5f;
        [SerializeField] private float backstepDuration = 0.24f;
        [SerializeField] private float backstepCooldown = 1.8f;
        [SerializeField] private float patrolRange = 3.0f;

        [Header("Phase-Split Rifle Attack")]
        [SerializeField] private Transform muzzlePoint;
        [SerializeField] private float attackCooldown = 2.0f;
        [SerializeField] private float chargeDuration = 0.55f;
        [SerializeField] private float orbSpeed = 11.5f;
        [SerializeField] private float splitBeamSpeed = 21f;
        [SerializeField] private float splitBeamDamage = 12f;
        [SerializeField] private float splitAngleDegrees = 32f;
        [SerializeField] private float staggerDuration = 1.25f;

        [Header("Visual References")]
        [SerializeField] private Renderer[] crystalRenderers;
        [SerializeField] private Light chargeLight;
        [SerializeField] private EnemyLootDropper lootDropper;
        [SerializeField] private EnemyProceduralRig proceduralRig;

        private Rigidbody rb;
        private UnpushableKinematicMotor25D kinematicMotor;
        private float currentHealth;
        private bool isAlive = true;
        private bool isInitialized = false;
        private bool hasAggro = false;
        private float zLock = 0f;
        private Vector3 spawnPosition;
        private int patrolDir = 1;
        private float cooldownTimer = 0f;
        private float backstepCooldownTimer = 0f;
        private float stateTimer = 0f;
        private float backstepDirX = 1f;
        private SplitterState currentState = SplitterState.GroundPatrol;
        private MaterialPropertyBlock propBlock;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        public float CurrentHealth => currentHealth;
        public float MaxHealth => maxHealth;
        public bool IsAlive => isAlive;
        public bool IsStaggered => currentState == SplitterState.Staggered;
        public Transform Target => target;
        public PoiseSystem PoiseSystem => poiseSystem;
        public SplitterState CurrentState => currentState;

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

            spawnPosition = transform.position;
            spawnPosition.z = zLock;
            transform.position = spawnPosition;

            if (rb == null) rb = GetComponent<Rigidbody>();
            if (kinematicMotor == null) kinematicMotor = GetComponent<UnpushableKinematicMotor25D>();
            if (kinematicMotor != null) kinematicMotor.EnsureInitialized();
            if (rb != null)
            {
                rb.useGravity = true;
                rb.linearDamping = 0.5f;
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

            GroundEnemyProjectileBridge bridge = GetComponent<GroundEnemyProjectileBridge>();
            if (bridge == null) bridge = gameObject.AddComponent<GroundEnemyProjectileBridge>();
            bridge.Configure(gameObject, 18f, 16f);

            cooldownTimer = UnityEngine.Random.Range(0.6f, 1.2f);
            SetCrystalGlow(new Color(0.76f, 0.22f, 1.0f, 1f), 1.4f, false);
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

            if (cooldownTimer > 0f) cooldownTimer -= Time.deltaTime;
            if (backstepCooldownTimer > 0f) backstepCooldownTimer -= Time.deltaTime;

            float dist = target != null ? Vector2.Distance(transform.position, target.position) : float.MaxValue;

            switch (currentState)
            {
                case SplitterState.GroundPatrol:
                    if (!hasAggro)
                    {
                        if (EnemyDetectionHelper.CanAcquireTarget(transform, target, detectionRadius, maxVerticalDetectionDiff, requireVisibleInCamera, cameraViewportMargin, requireLineOfSight, 0.9f))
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
                        if (dist <= closeBackstepRadius && backstepCooldownTimer <= 0f)
                        {
                            backstepDirX = transform.position.x >= target.position.x ? 1f : -1f;
                            if (CanMoveGrounded(backstepDirX))
                            {
                                backstepCooldownTimer = backstepCooldown;
                                ChangeState(SplitterState.BackstepSlide);
                                break;
                            }
                        }
                        if (cooldownTimer <= 0f)
                        {
                            ChangeState(SplitterState.ChargingOrb);
                        }
                    }
                    break;

                case SplitterState.ChargingOrb:
                    FaceTarget();
                    stateTimer -= Time.deltaTime;
                    float prog = 1f - Mathf.Clamp01(stateTimer / Mathf.Max(0.05f, chargeDuration));
                    SetCrystalGlow(Color.Lerp(new Color(0.76f, 0.22f, 1.0f, 1f), Color.white, prog * 0.55f), 1.8f + prog * 3.5f, true);
                    if (proceduralRig != null) proceduralRig.SetPose(EnemyRigPose.Telegraph, prog);
                    if (stateTimer <= 0f)
                    {
                        FirePhaseOrb();
                        if (proceduralRig != null) proceduralRig.TriggerRecoil(0.42f);
                        cooldownTimer = attackCooldown;
                        ChangeState(SplitterState.GroundPatrol);
                    }
                    break;

                case SplitterState.BackstepSlide:
                    FaceTarget();
                    if (proceduralRig != null) proceduralRig.SetPose(EnemyRigPose.Rush);
                    stateTimer -= Time.deltaTime;
                    if (stateTimer <= 0f)
                    {
                        ChangeState(SplitterState.GroundPatrol);
                    }
                    break;

                case SplitterState.Staggered:
                    if (proceduralRig != null) proceduralRig.SetPose(EnemyRigPose.Staggered);
                    stateTimer -= Time.deltaTime;
                    if (stateTimer <= 0f)
                    {
                        ChangeState(SplitterState.GroundPatrol);
                    }
                    break;
            }

            if (proceduralRig != null && currentState == SplitterState.GroundPatrol)
            {
                float curVx = kinematicMotor != null ? kinematicMotor.CurrentVelocityX : (rb != null && !rb.isKinematic ? rb.linearVelocity.x : 0f);
                bool moving = Mathf.Abs(curVx) > 0.25f;
                proceduralRig.SetPose(moving ? EnemyRigPose.Move : EnemyRigPose.Idle);
            }

            LockZ();
        }

        private void FixedUpdate()
        {
            if (!isAlive || rb == null) return;

            float vx = 0f;

            if (currentState == SplitterState.GroundPatrol)
            {
                if (hasAggro && target != null)
                {
                    float dx = target.position.x - transform.position.x;
                    float absDx = Mathf.Abs(dx);
                    float dirToPlayer = Mathf.Sign(dx);
                    if (absDx > preferredMaxDistance && CanMoveGrounded(dirToPlayer))
                    {
                        vx = dirToPlayer * moveSpeed;
                    }
                    else if (absDx < preferredMinDistance && CanMoveGrounded(-dirToPlayer))
                    {
                        vx = -dirToPlayer * (moveSpeed * 0.85f);
                    }
                }
                else
                {
                    float dx = transform.position.x - spawnPosition.x;
                    if (dx > patrolRange) patrolDir = -1;
                    else if (dx < -patrolRange) patrolDir = 1;
                    if (!CanMoveGrounded(patrolDir)) patrolDir = -patrolDir;
                    vx = patrolDir * (moveSpeed * 0.6f);
                    FaceX(patrolDir);
                }
            }
            else if (currentState == SplitterState.BackstepSlide)
            {
                vx = CanMoveGrounded(backstepDirX) ? (backstepDirX * backstepSpeed) : 0f;
            }

            if (kinematicMotor != null)
            {
                kinematicMotor.MoveHorizontal(vx, Time.fixedDeltaTime);
            }
            else if (rb != null && !rb.isKinematic)
            {
                rb.linearVelocity = new Vector3(vx, rb.linearVelocity.y, 0f);
            }
            LockZ();
        }

        private void LateUpdate()
        {
            LockZ();
        }

        private bool CanMoveGrounded(float dirX)
        {
            return EnemyEnvironmentHelper.HasWalkableGroundAhead(transform, dirX, 0.75f, 2.4f)
                && !EnemyEnvironmentHelper.HasWallAhead(transform, dirX, 0.75f);
        }

        private void ChangeState(SplitterState next)
        {
            bool wasStag = currentState == SplitterState.Staggered;
            currentState = next;
            bool isStag = next == SplitterState.Staggered;
            if (wasStag != isStag) OnStaggerStateChanged?.Invoke(isStag);

            if (next == SplitterState.ChargingOrb)
            {
                stateTimer = chargeDuration;
            }
            else if (next == SplitterState.BackstepSlide)
            {
                stateTimer = backstepDuration;
            }
            else if (next == SplitterState.Staggered)
            {
                stateTimer = staggerDuration;
                SetCrystalGlow(new Color(0.25f, 0.85f, 1.0f, 1f), 0.6f, false);
            }
            else
            {
                SetCrystalGlow(new Color(0.76f, 0.22f, 1.0f, 1f), 1.4f, false);
            }
        }

        public PhaseSplitOrb FirePhaseOrb()
        {
            Vector3 origin = muzzlePoint != null ? muzzlePoint.position : (transform.position + Vector3.up * 1.15f + transform.forward * 0.75f);
            origin.z = zLock;

            float dirX = target != null ? Mathf.Sign(target.position.x - origin.x) : (transform.forward.x >= 0f ? 1f : -1f);
            if (Mathf.Abs(dirX) < 0.1f) dirX = 1f;
            Vector3 dir = new Vector3(dirX, 0f, 0f);

            return PhaseSplitOrb.Spawn(origin, dir, this, orbSpeed, splitBeamSpeed, splitBeamDamage, splitAngleDegrees, zLock);
        }

        public void HandleReflectedPhaseHit(Vector3 hitPoint, Vector3 hitDir, float reflectedDamage)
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
                ChangeState(SplitterState.Staggered);
            }
        }

        private void FaceTarget()
        {
            if (target == null) return;
            FaceX(target.position.x - transform.position.x);
        }

        private void FaceX(float deltaX)
        {
            if (Mathf.Abs(deltaX) < 0.05f) return;
            transform.rotation = Quaternion.Euler(0f, deltaX >= 0f ? 90f : -90f, 0f);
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

        private void SetCrystalGlow(Color c, float emission, bool lightOn)
        {
            if (crystalRenderers != null && propBlock != null)
            {
                for (int i = 0; i < crystalRenderers.Length; i++)
                {
                    if (crystalRenderers[i] == null) continue;
                    crystalRenderers[i].GetPropertyBlock(propBlock);
                    propBlock.SetColor(BaseColorId, c);
                    propBlock.SetColor(ColorId, c);
                    propBlock.SetColor(EmissionColorId, c * emission);
                    crystalRenderers[i].SetPropertyBlock(propBlock);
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
            ChangeState(SplitterState.Staggered);
        }

        private void HandlePoiseBroken()
        {
            if (!isAlive) return;
            if (CombatFeedbackController.HasInstance)
            {
                CombatFeedbackController.Instance.TriggerPoiseBreakFeedback(transform.position);
            }
            ChangeState(SplitterState.Staggered);
        }

        private void Die()
        {
            if (!isAlive) return;
            isAlive = false;
            currentState = SplitterState.Dead;
            OnDeath?.Invoke();
            if (lootDropper != null && !lootDropper.HasDropped) lootDropper.DropLoot();
            EnemyProceduralRig.SpawnDeathBurst(transform.position + Vector3.up * 0.95f, new Color(0.85f, 0.25f, 1.0f, 1f), new Color(1.0f, 0.72f, 0.25f, 1f));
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
