using System;
using UnityEngine;
using HUMAN.Core;
using HUMAN.Combat;
using HUMAN.Enemy;
using HUMAN.Enemies.Common;

namespace HUMAN.Enemies.Shieldbearer
{
    [SelectionBase]
    public class ShieldbearerBrain : MonoBehaviour, IDamageable, IPoiseDamageable, IEnemyStatusProvider, IParryReactable
    {
        public enum ShieldbearerState
        {
            Patrol,
            Advance,
            ShieldBash,
            KineticRelease,
            GuardBroken,
            Dead
        }

        [Header("Health & Poise")]
        [SerializeField] private float maxHealth = 140f;
        [SerializeField] private PoiseSystem poiseSystem;

        [Header("Movement & Heavy Turn")]
        [SerializeField] private Transform target;
        [SerializeField] private float detectionRadius = 4.2f;
        [SerializeField] private float loseAggroRadius = 6.2f;
        [SerializeField] private float maxVerticalDetectionDiff = 3.2f;
        [SerializeField] private bool requireVisibleInCamera = true;
        [SerializeField, Range(0f, 0.25f)] private float cameraViewportMargin = 0.05f;
        [SerializeField] private bool requireLineOfSight = true;
        [SerializeField] private float moveSpeed = 2.6f;
        [SerializeField] private float turnDelayDuration = 0.65f;
        [SerializeField] private float patrolRange = 3.0f;

        [Header("Kinetic Absorber Shield")]
        [SerializeField] private float chargePerHit = 0.25f;
        [SerializeField] private float flankDamageMultiplier = 1.5f;
        [SerializeField] private float guardBrokenDamageMultiplier = 1.5f;
        [SerializeField] private float guardBrokenDuration = 1.6f;

        [Header("Bash & Kinetic Release")]
        [SerializeField] private float bashRange = 2.5f;
        [SerializeField] private float bashTelegraphDuration = 0.50f;
        [SerializeField] private float bashDamage = 16f;
        [SerializeField] private float bashCooldown = 1.9f;
        [SerializeField] private float kineticReleaseRange = 3.8f;
        [SerializeField] private float kineticReleaseTelegraph = 0.45f;
        [SerializeField] private float kineticReleaseDamage = 20f;

        [Header("Visual References")]
        [SerializeField] private Transform shieldTransform;
        [SerializeField] private Renderer kineticBarRenderer;
        [SerializeField] private Light shieldLight;
        [SerializeField] private EnemyLootDropper lootDropper;
        [SerializeField] private EnemyProceduralRig proceduralRig;

        private Rigidbody rb;
        private UnpushableKinematicMotor25D kinematicMotor;
        private LineRenderer shockWarningLine;
        private float currentHealth;
        private bool isAlive = true;
        private bool isInitialized = false;
        private float zLock = 0f;
        private Vector3 spawnPos;
        private int patrolDir = 1;
        private float facingSign = 1f;
        private float turnDelayTimer = 0f;
        private float bashCooldownTimer = 0f;
        private float stateTimer = 0f;
        private bool attackHitDelivered = false;
        private float kineticCharge01 = 0f;
        private ShieldbearerState currentState = ShieldbearerState.Patrol;
        private MaterialPropertyBlock propBlock;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        public float CurrentHealth => currentHealth;
        public float MaxHealth => maxHealth;
        public bool IsAlive => isAlive;
        public bool IsStaggered => currentState == ShieldbearerState.GuardBroken;
        public Transform Target => target;
        public PoiseSystem PoiseSystem => poiseSystem;
        public ShieldbearerState CurrentState => currentState;
        public float KineticCharge01 => kineticCharge01;
        public float FacingSign => facingSign;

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
            kineticCharge01 = 0f;
            propBlock = new MaterialPropertyBlock();

            spawnPos = transform.position;
            spawnPos.z = zLock;
            transform.position = spawnPos;
            facingSign = transform.forward.x >= 0f ? 1f : -1f;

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

            if (shieldTransform == null) shieldTransform = transform.Find("Visuals/ShieldRoot");
            if (shieldLight == null) shieldLight = GetComponentInChildren<Light>(true);
            if (proceduralRig == null) proceduralRig = GetComponent<EnemyProceduralRig>();
            if (proceduralRig != null) proceduralRig.EnsureInitialized();

            if (shockWarningLine == null)
            {
                GameObject lineObj = new GameObject("KineticWarningLine");
                lineObj.transform.SetParent(transform, false);
                shockWarningLine = lineObj.AddComponent<LineRenderer>();
                shockWarningLine.useWorldSpace = true;
                shockWarningLine.positionCount = 2;
                shockWarningLine.startWidth = 0.12f;
                shockWarningLine.endWidth = 0.04f;
                shockWarningLine.material = new Material(Shader.Find("Sprites/Default"));
                shockWarningLine.startColor = new Color(1.0f, 0.55f, 0.10f, 0.9f);
                shockWarningLine.endColor = new Color(1.0f, 0.25f, 0.05f, 0.15f);
                shockWarningLine.enabled = false;
            }

            GroundEnemyProjectileBridge bridge = GetComponent<GroundEnemyProjectileBridge>();
            if (bridge == null) bridge = gameObject.AddComponent<GroundEnemyProjectileBridge>();
            bridge.Configure(gameObject, 18f, 16f);

            UpdateKineticVisuals(0f);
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

            if (bashCooldownTimer > 0f) bashCooldownTimer -= Time.deltaTime;

            float dist = target != null ? Vector2.Distance(transform.position, target.position) : float.MaxValue;

            switch (currentState)
            {
                case ShieldbearerState.Patrol:
                    if (EnemyDetectionHelper.CanAcquireTarget(transform, target, detectionRadius, maxVerticalDetectionDiff, requireVisibleInCamera, cameraViewportMargin, requireLineOfSight, 1.0f))
                    {
                        ChangeState(ShieldbearerState.Advance);
                    }
                    break;

                case ShieldbearerState.Advance:
                    if (target == null || dist > loseAggroRadius)
                    {
                        ChangeState(ShieldbearerState.Patrol);
                        break;
                    }
                    UpdateHeavyTurn();
                    if (kineticCharge01 >= 1.0f)
                    {
                        ChangeState(ShieldbearerState.KineticRelease);
                        break;
                    }
                    float dx = target.position.x - transform.position.x;
                    bool inFront = (dx * facingSign) >= -0.1f;
                    if (inFront && dist <= bashRange && bashCooldownTimer <= 0f)
                    {
                        ChangeState(ShieldbearerState.ShieldBash);
                    }
                    break;

                case ShieldbearerState.ShieldBash:
                    stateTimer -= Time.deltaTime;
                    if (proceduralRig != null) proceduralRig.SetPose(EnemyRigPose.Telegraph, 1f - Mathf.Clamp01(stateTimer / Mathf.Max(0.05f, bashTelegraphDuration)));
                    if (!attackHitDelivered && stateTimer <= 0.08f)
                    {
                        attackHitDelivered = true;
                        DeliverFrontalAttack(bashRange, bashDamage, 4.5f);
                        if (proceduralRig != null) proceduralRig.TriggerRecoil(0.35f);
                    }
                    if (stateTimer <= 0f)
                    {
                        bashCooldownTimer = bashCooldown;
                        ChangeState(ShieldbearerState.Advance);
                    }
                    break;

                case ShieldbearerState.KineticRelease:
                    stateTimer -= Time.deltaTime;
                    float prog = 1f - Mathf.Clamp01(stateTimer / Mathf.Max(0.05f, kineticReleaseTelegraph));
                    if (proceduralRig != null) proceduralRig.SetPose(EnemyRigPose.Telegraph, prog);
                    UpdateKineticVisuals(prog);
                    UpdateShockWarning(true, prog);
                    if (!attackHitDelivered && stateTimer <= 0.08f)
                    {
                        attackHitDelivered = true;
                        UpdateShockWarning(false, 0f);
                        DeliverFrontalAttack(kineticReleaseRange, kineticReleaseDamage, 7.0f);
                        SpawnKineticWaveVFX();
                        if (proceduralRig != null) proceduralRig.TriggerRecoil(0.50f);
                        kineticCharge01 = 0f;
                        UpdateKineticVisuals(0f);
                    }
                    if (stateTimer <= 0f)
                    {
                        ChangeState(ShieldbearerState.Advance);
                    }
                    break;

                case ShieldbearerState.GuardBroken:
                    UpdateShockWarning(false, 0f);
                    if (proceduralRig != null) proceduralRig.SetPose(EnemyRigPose.Staggered);
                    stateTimer -= Time.deltaTime;
                    if (stateTimer <= 0f)
                    {
                        ChangeState(ShieldbearerState.Advance);
                    }
                    break;
            }

            if (proceduralRig != null && (currentState == ShieldbearerState.Patrol || currentState == ShieldbearerState.Advance))
            {
                float curVx = kinematicMotor != null ? kinematicMotor.CurrentVelocityX : (rb != null && !rb.isKinematic ? rb.linearVelocity.x : 0f);
                bool moving = Mathf.Abs(curVx) > 0.2f;
                proceduralRig.SetPose(moving ? EnemyRigPose.Move : EnemyRigPose.Idle);
            }

            UpdateShieldPose();
            LockZ();
        }

        private void FixedUpdate()
        {
            if (!isAlive || rb == null) return;

            float vx = 0f;
            if (currentState == ShieldbearerState.Patrol)
            {
                float dx = transform.position.x - spawnPos.x;
                if (dx > patrolRange) patrolDir = -1;
                else if (dx < -patrolRange) patrolDir = 1;
                if (!HasGroundAhead(patrolDir)) patrolDir = -patrolDir;
                vx = patrolDir * (moveSpeed * 0.65f);
                SetFacing(patrolDir);
            }
            else if (currentState == ShieldbearerState.Advance && target != null)
            {
                float dx = target.position.x - transform.position.x;
                if ((dx * facingSign) > 0.1f && Mathf.Abs(dx) > bashRange * 0.85f)
                {
                    if (HasGroundAhead(facingSign))
                    {
                        vx = facingSign * moveSpeed;
                    }
                }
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

        private void UpdateHeavyTurn()
        {
            if (target == null) return;
            float dx = target.position.x - transform.position.x;
            if (Mathf.Abs(dx) < 0.25f) return;

            float desiredSign = Mathf.Sign(dx);
            if (desiredSign * facingSign < 0f)
            {
                turnDelayTimer += Time.deltaTime;
                if (turnDelayTimer >= turnDelayDuration)
                {
                    turnDelayTimer = 0f;
                    SetFacing(desiredSign);
                }
            }
            else
            {
                turnDelayTimer = 0f;
            }
        }

        private void SetFacing(float sign)
        {
            facingSign = sign >= 0f ? 1f : -1f;
            transform.rotation = Quaternion.Euler(0f, facingSign >= 0f ? 90f : -90f, 0f);
        }

        private void ChangeState(ShieldbearerState next)
        {
            bool wasStag = currentState == ShieldbearerState.GuardBroken;
            currentState = next;
            bool isStag = next == ShieldbearerState.GuardBroken;
            if (wasStag != isStag) OnStaggerStateChanged?.Invoke(isStag);

            attackHitDelivered = false;
            turnDelayTimer = 0f;

            if (next == ShieldbearerState.ShieldBash)
            {
                stateTimer = bashTelegraphDuration;
            }
            else if (next == ShieldbearerState.KineticRelease)
            {
                stateTimer = kineticReleaseTelegraph;
            }
            else if (next == ShieldbearerState.GuardBroken)
            {
                stateTimer = guardBrokenDuration;
                kineticCharge01 = 0f;
                UpdateKineticVisuals(0f);
            }
        }

        private void DeliverFrontalAttack(float range, float dmgAmount, float knockback)
        {
            if (target == null) return;
            Vector3 toPlayer = (target.position + Vector3.up * 0.9f) - (transform.position + Vector3.up * 0.9f);
            toPlayer.z = 0f;

            if (toPlayer.magnitude > range) return;
            if ((toPlayer.x * facingSign) < -0.25f) return;

            Vector3 hitDir = new Vector3(facingSign, 0f, 0f);
            DamageData dmg = new DamageData
            {
                Amount = dmgAmount,
                PoiseDamage = 20f,
                HitPoint = target.position + Vector3.up * 0.9f,
                HitDirection = hitDir,
                Instigator = gameObject,
                IsParryable = true,
                OverrideKnockback = true,
                KnockbackForce = knockback
            };

            IParryable parryable = target.GetComponent<IParryable>() ?? target.GetComponentInChildren<IParryable>();
            if (parryable != null && parryable.TryParry(dmg))
            {
                return;
            }

            IDamageable damageable = target.GetComponent<IDamageable>() ?? target.GetComponentInChildren<IDamageable>();
            if (damageable != null && damageable.IsAlive)
            {
                damageable.TakeDamage(dmg);
            }
        }

        private bool IsFrontAttack(DamageData damage)
        {
            if (damage.Instigator != null)
            {
                float instDx = damage.Instigator.transform.position.x - transform.position.x;
                if (Mathf.Abs(instDx) > 0.1f)
                {
                    return (instDx * facingSign) > 0f;
                }
            }
            if (damage.HitPoint != Vector3.zero)
            {
                float hitDx = damage.HitPoint.x - transform.position.x;
                if (Mathf.Abs(hitDx) > 0.08f)
                {
                    return (hitDx * facingSign) > 0f;
                }
            }
            if (Mathf.Abs(damage.HitDirection.x) > 0.05f)
            {
                return (damage.HitDirection.x * facingSign) < 0f;
            }
            return true;
        }

        public void TakeDamage(DamageData damage)
        {
            if (!isAlive) return;

            if (currentState == ShieldbearerState.GuardBroken)
            {
                ApplyHealthDamage(damage.Amount * guardBrokenDamageMultiplier, damage);
                return;
            }

            if (currentState == ShieldbearerState.Patrol)
            {
                ChangeState(ShieldbearerState.Advance);
            }

            if (IsFrontAttack(damage))
            {
                kineticCharge01 = Mathf.Clamp01(kineticCharge01 + chargePerHit);
                UpdateKineticVisuals(0f);

                if (CombatFeedbackController.HasInstance)
                {
                    Vector3 pt = damage.HitPoint != Vector3.zero ? damage.HitPoint : (transform.position + new Vector3(facingSign * 0.6f, 0.9f, 0f));
                    CombatFeedbackController.Instance.SpawnImpactSparks(pt, new Vector3(facingSign, 0f, 0f));
                }

                if (kineticCharge01 >= 1.0f && currentState != ShieldbearerState.KineticRelease)
                {
                    ChangeState(ShieldbearerState.KineticRelease);
                }
                return;
            }

            ApplyHealthDamage(damage.Amount * flankDamageMultiplier, damage);
        }

        private void ApplyHealthDamage(float amount, DamageData damage)
        {
            currentHealth = Mathf.Max(0f, currentHealth - amount);
            OnHealthChanged?.Invoke(currentHealth, maxHealth);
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
            if (currentState != ShieldbearerState.GuardBroken)
            {
                poiseSystem.TakePoiseDamage(poiseDamage * 0.35f);
            }
            else
            {
                poiseSystem.TakePoiseDamage(poiseDamage);
            }
        }

        public void TriggerParried()
        {
            if (!isAlive) return;
            if (CombatFeedbackController.HasInstance)
            {
                CombatFeedbackController.Instance.TriggerPoiseBreakFeedback(transform.position + Vector3.up * 0.9f);
            }
            ChangeState(ShieldbearerState.GuardBroken);
        }

        private void HandlePoiseBroken()
        {
            if (!isAlive) return;
            TriggerParried();
        }

        private void UpdateShieldPose()
        {
            if (shieldTransform == null) return;

            Quaternion targetRot = Quaternion.identity;
            Vector3 targetPos = new Vector3(0f, 0.95f, 0.56f);

            if (currentState == ShieldbearerState.GuardBroken)
            {
                targetRot = Quaternion.Euler(35f, 45f, -35f);
                targetPos = new Vector3(0.32f, 0.70f, 0.38f);
            }
            else if (currentState == ShieldbearerState.ShieldBash || currentState == ShieldbearerState.KineticRelease)
            {
                targetRot = Quaternion.Euler(-12f, 0f, 0f);
                targetPos = new Vector3(0f, 0.98f, 0.68f);
            }

            shieldTransform.localRotation = Quaternion.Slerp(shieldTransform.localRotation, targetRot, Time.deltaTime * 14f);
            shieldTransform.localPosition = Vector3.Lerp(shieldTransform.localPosition, targetPos, Time.deltaTime * 14f);
        }

        private void UpdateKineticVisuals(float releasePulse)
        {
            Color lowCol = new Color(0.28f, 0.32f, 0.38f, 1f);
            Color fullCol = new Color(1.0f, 0.45f, 0.08f, 1f);
            Color c = Color.Lerp(lowCol, fullCol, kineticCharge01);
            if (releasePulse > 0f) c = Color.Lerp(c, Color.white, releasePulse * 0.7f);

            float emission = Mathf.Lerp(0.15f, 3.8f, kineticCharge01) + releasePulse * 3.5f;

            if (kineticBarRenderer != null && propBlock != null)
            {
                kineticBarRenderer.GetPropertyBlock(propBlock);
                propBlock.SetColor(BaseColorId, c);
                propBlock.SetColor(ColorId, c);
                propBlock.SetColor(EmissionColorId, c * emission);
                kineticBarRenderer.SetPropertyBlock(propBlock);

                float orbScale = Mathf.Lerp(0.96f, 1.14f, kineticCharge01 + releasePulse * 0.25f);
                kineticBarRenderer.transform.localScale = Vector3.one * orbScale;
            }

            if (shieldLight != null)
            {
                shieldLight.enabled = kineticCharge01 > 0.05f || releasePulse > 0f;
                shieldLight.color = c;
                shieldLight.intensity = kineticCharge01 * 1.1f + releasePulse * 1.4f;
            }
        }

        private void SpawnKineticWaveVFX()
        {
            Vector3 origin = transform.position + new Vector3(facingSign * 0.7f, 0.9f, 0f);
            GameObject vfx = new GameObject("ShieldKineticWaveVFX");
            vfx.transform.position = origin;

            ParticleSystem ps = vfx.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.duration = 0.40f;
            main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.20f, 0.38f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(6.0f, 13.0f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.16f, 0.38f);
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(1.0f, 0.85f, 0.35f, 1f),
                new Color(1.0f, 0.35f, 0.06f, 1f));
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            var em = ps.emission;
            em.enabled = true;
            em.rateOverTime = 0f;
            em.SetBursts(new ParticleSystem.Burst[] { new ParticleSystem.Burst(0f, 34) });

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 35f;
            shape.radius = 0.25f;
            vfx.transform.rotation = Quaternion.LookRotation(new Vector3(facingSign, 0f, 0f));

            var psr = vfx.GetComponent<ParticleSystemRenderer>();
            if (psr != null)
            {
                Shader sh = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Sprites/Default");
                psr.sharedMaterial = new Material(sh);
            }

            ps.Play();
            Destroy(vfx, 0.85f);
        }

        private void UpdateShockWarning(bool active, float progress)
        {
            if (shockWarningLine == null) return;
            shockWarningLine.enabled = active;
            if (!active) return;

            Vector3 start = new Vector3(transform.position.x + facingSign * 0.55f, transform.position.y + 0.15f, zLock);
            Vector3 end = new Vector3(transform.position.x + facingSign * Mathf.Lerp(1.2f, kineticReleaseRange, progress), transform.position.y + 0.15f, zLock);
            shockWarningLine.SetPosition(0, start);
            shockWarningLine.SetPosition(1, end);
            float w = Mathf.Lerp(0.08f, 0.24f, progress);
            shockWarningLine.startWidth = w;
            shockWarningLine.endWidth = w * 0.35f;
        }

        private bool HasGroundAhead(float dirX)
        {
            return EnemyEnvironmentHelper.HasWalkableGroundAhead(transform, dirX, 0.85f, 2.2f)
                && !EnemyEnvironmentHelper.HasWallAhead(transform, dirX, 0.85f);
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

        private void Die()
        {
            if (!isAlive) return;
            isAlive = false;
            currentState = ShieldbearerState.Dead;
            OnDeath?.Invoke();
            if (lootDropper != null && !lootDropper.HasDropped) lootDropper.DropLoot();
            UpdateShockWarning(false, 0f);
            EnemyProceduralRig.SpawnDeathBurst(transform.position + Vector3.up * 1.0f, new Color(1.0f, 0.50f, 0.10f, 1f), new Color(0.55f, 0.65f, 0.78f, 1f));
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
