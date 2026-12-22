using System;
using UnityEngine;
using UnityEngine.InputSystem;
using HUMAN.Core;
using HUMAN.Combat;
using HUMAN.Enemy;
using HUMAN.Enemies.Common;

namespace HUMAN.Enemies.Kamikaze
{
    [SelectionBase]
    public class KamikazeBrain : MonoBehaviour, IDamageable, IPoiseDamageable, IEnemyStatusProvider, IParryReactable
    {
        public enum KamikazeState
        {
            Idle,
            Stalk,
            OverloadRush,
            CriticalFuse,
            Dead
        }

        public enum DetonationCause
        {
            None,
            SelfOrEnvironment,
            PlayerDirect,
            PlayerChain
        }

        [Header("Health & Poise")]
        [SerializeField] private float maxHealth = 28f;
        [SerializeField] private PoiseSystem poiseSystem;

        [Header("Movement & Fuse Triggers")]
        [SerializeField] private Transform target;
        [SerializeField] private float detectionRadius = 4.5f;
        [SerializeField] private float loseAggroRadius = 6.5f;
        [SerializeField] private float maxVerticalDetectionDiff = 3.4f;
        [SerializeField] private bool requireVisibleInCamera = true;
        [SerializeField, Range(0f, 0.25f)] private float cameraViewportMargin = 0.05f;
        [SerializeField] private bool requireLineOfSight = true;
        [SerializeField] private float walkSpeed = 3.8f;
        [SerializeField] private float rushSpeed = 8.4f;
        [SerializeField] private float leapVerticalSpeed = 9.8f;
        [SerializeField] private float airSteerSpeed = 9.2f;
        [SerializeField] private float leapCooldown = 0.75f;
        [SerializeField] private float fuseTriggerRadius = 3.2f;
        [SerializeField] private float aimIgniteDuration = 0.25f;
        [SerializeField] private float detonateContactRadius = 1.65f;

        [Header("Critical Explosion & Friendly Fire")]
        [SerializeField] private float criticalFuseDuration = 0.45f;
        [SerializeField] private float chainReactionDelay = 0.15f;
        [SerializeField] private int maxChainDepth = 8;
        [SerializeField] private float explosionRadius = 3.4f;
        [SerializeField] private float playerExplosionDamage = 22f;
        [SerializeField] private float friendlyFireDamage = 34f;
        [SerializeField] private float friendlyFirePoise = 45f;

        [Header("Visual References")]
        [SerializeField] private Renderer[] coreRenderers;
        [SerializeField] private Renderer[] eyeRenderers;
        [SerializeField] private Transform thrusterPoint;
        [SerializeField] private Light fuseLight;
        [SerializeField] private TrailRenderer sprintTrail;
        [SerializeField] private EnemyLootDropper lootDropper;
        [SerializeField] private EnemyProceduralRig proceduralRig;
        [SerializeField] private GameObject explosionVfxPrefab;

        private Rigidbody rb;
        private UnpushableKinematicMotor25D kinematicMotor;
        private Collider rootCollider;
        private LineRenderer blastWarningRing;
        private float currentHealth;
        private bool isAlive = true;
        private bool isInitialized = false;
        private bool hasDetonated = false;
        private bool hasDroppedDeathSignals = false;
        private float zLock = 0f;
        private float aimTimer = 0f;
        private float fuseTimer = 0f;
        private float activeFuseDuration = 0.45f;
        private float sparkTimer = 0f;
        private float leapCooldownTimer = 0f;
        private float collisionRefreshTimer = 0f;
        private bool lastPoiseHitFromPlayer = false;
        private int chainDepth = 0;
        private DetonationCause detonationCause = DetonationCause.None;
        private KamikazeState currentState = KamikazeState.Idle;
        private MaterialPropertyBlock propBlock;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        public float CurrentHealth => currentHealth;
        public float MaxHealth => maxHealth;
        public bool IsAlive => isAlive && currentState != KamikazeState.Dead;
        public bool IsStaggered => currentState == KamikazeState.CriticalFuse;
        public Transform Target => target;
        public PoiseSystem PoiseSystem => poiseSystem;
        public KamikazeState CurrentState => currentState;
        public DetonationCause CurrentDetonationCause => detonationCause;
        public bool HasDetonated => hasDetonated;
        public float ChainReactionDelay => chainReactionDelay;
        public int MaxChainDepth => maxChainDepth;
        public float ExplosionRadius => explosionRadius;

        public event Action<float, float> OnHealthChanged;
        public event Action OnDeath;
        public event Action<bool> OnStaggerStateChanged;

        public void EnsureInitialized()
        {
            if (isInitialized) return;
            isInitialized = true;

            currentHealth = maxHealth;
            isAlive = true;
            hasDetonated = false;
            hasDroppedDeathSignals = false;
            detonationCause = DetonationCause.None;
            chainDepth = 0;
            lastPoiseHitFromPlayer = false;
            activeFuseDuration = criticalFuseDuration;
            zLock = 0f;
            propBlock = new MaterialPropertyBlock();

            Vector3 p = transform.position;
            p.z = zLock;
            transform.position = p;

            if (rb == null) rb = GetComponent<Rigidbody>();
            if (kinematicMotor == null) kinematicMotor = GetComponent<UnpushableKinematicMotor25D>();
            if (kinematicMotor != null)
            {
                kinematicMotor.EnsureInitialized();
            }
            else if (rb != null)
            {
                rb.constraints = RigidbodyConstraints.FreezePositionZ |
                                 RigidbodyConstraints.FreezeRotationX |
                                 RigidbodyConstraints.FreezeRotationY |
                                 RigidbodyConstraints.FreezeRotationZ;
                rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
                rb.linearDamping = 0.25f;
            }

            if (rootCollider == null) rootCollider = GetComponent<Collider>();
            if (rootCollider != null && rootCollider.sharedMaterial == null)
            {
                PhysicsMaterial zeroFric = new PhysicsMaterial("KamikazeRuntimeZeroFriction");
                zeroFric.dynamicFriction = 0f;
                zeroFric.staticFriction = 0f;
                zeroFric.bounciness = 0f;
                zeroFric.frictionCombine = PhysicsMaterialCombine.Minimum;
                zeroFric.bounceCombine = PhysicsMaterialCombine.Minimum;
                rootCollider.sharedMaterial = zeroFric;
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

            if (fuseLight == null) fuseLight = GetComponentInChildren<Light>(true);
            if (sprintTrail == null) sprintTrail = GetComponentInChildren<TrailRenderer>(true);
            if (sprintTrail != null) sprintTrail.emitting = false;
            if (proceduralRig == null) proceduralRig = GetComponent<EnemyProceduralRig>();
            if (proceduralRig != null) proceduralRig.EnsureInitialized();

            if (blastWarningRing == null)
            {
                GameObject ringObj = new GameObject("BlastWarningRing");
                ringObj.transform.SetParent(transform, false);
                ringObj.transform.localPosition = new Vector3(0f, 0.34f, 0f);
                blastWarningRing = ringObj.AddComponent<LineRenderer>();
                blastWarningRing.useWorldSpace = false;
                blastWarningRing.loop = true;
                blastWarningRing.startWidth = 0.08f;
                blastWarningRing.endWidth = 0.08f;
                blastWarningRing.material = new Material(Shader.Find("Sprites/Default"));
                blastWarningRing.startColor = new Color(1.0f, 0.25f, 0.06f, 0.9f);
                blastWarningRing.endColor = new Color(1.0f, 0.65f, 0.10f, 0.9f);
                int segs = 32;
                blastWarningRing.positionCount = segs;
                for (int i = 0; i < segs; i++)
                {
                    float a = (i / (float)segs) * Mathf.PI * 2f;
                    blastWarningRing.SetPosition(i, new Vector3(Mathf.Cos(a) * explosionRadius, Mathf.Sin(a) * explosionRadius, 0f));
                }
                blastWarningRing.enabled = false;
            }

            GroundEnemyProjectileBridge bridge = GetComponent<GroundEnemyProjectileBridge>();
            if (bridge == null) bridge = gameObject.AddComponent<GroundEnemyProjectileBridge>();
            bridge.Configure(gameObject, 18f, 16f);

            IgnoreEntityCollisions();
            ApplyCoreAndEyeVisuals(
                new Color(1.0f, 0.34f, 0.06f, 1f), 1.6f,
                new Color(1.0f, 0.08f, 0.05f, 1f), 2.4f,
                false);
        }

        private void Awake()
        {
            EnsureInitialized();
        }

        private void OnEnable()
        {
            EnsureInitialized();
            IgnoreEntityCollisions();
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
            IgnoreEntityCollisions();
        }

        private void ResolveTarget()
        {
            GameObject p = GameObject.FindGameObjectWithTag("Player");
            if (p != null) target = p.transform;
        }

        public void IgnoreEntityCollisions()
        {
            if (rootCollider == null || rootCollider.isTrigger) return;

            GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
            if (playerObj != null)
            {
                Collider[] pCols = playerObj.GetComponentsInChildren<Collider>(true);
                for (int i = 0; i < pCols.Length; i++)
                {
                    if (pCols[i] != null && pCols[i] != rootCollider)
                    {
                        Physics.IgnoreCollision(rootCollider, pCols[i], true);
                    }
                }
            }

            MonoBehaviour[] allBehaviours = FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < allBehaviours.Length; i++)
            {
                if (!(allBehaviours[i] is IDamageable)) continue;
                GameObject go = allBehaviours[i].gameObject;
                if (go == null || go.transform.IsChildOf(transform) || transform.IsChildOf(go.transform)) continue;
                Collider[] eCols = go.GetComponentsInChildren<Collider>(true);
                for (int k = 0; k < eCols.Length; k++)
                {
                    if (eCols[k] != null && !eCols[k].isTrigger && eCols[k] != rootCollider)
                    {
                        Physics.IgnoreCollision(rootCollider, eCols[k], true);
                    }
                }
            }
        }

        private float GetDistance2DToTarget()
        {
            if (target == null) return float.MaxValue;
            Vector2 myCenter = new Vector2(transform.position.x, transform.position.y + 0.35f);
            Vector2 targetCenter = new Vector2(target.position.x, target.position.y + 0.90f);
            return Vector2.Distance(myCenter, targetCenter);
        }

        private bool CheckImmediateDetonationProximity()
        {
            if (currentState == KamikazeState.CriticalFuse || currentState == KamikazeState.Dead) return false;
            if (target == null) return false;
            if (GetDistance2DToTarget() <= detonateContactRadius)
            {
                BeginCriticalFuse();
                return true;
            }
            return false;
        }

        private void OnTriggerEnter(Collider other)
        {
            if (currentState == KamikazeState.CriticalFuse || currentState == KamikazeState.Dead || other == null) return;
            if (other.transform.root != null && other.transform.root.CompareTag("Player"))
            {
                BeginCriticalFuse();
            }
        }

        private void OnTriggerStay(Collider other)
        {
            if (currentState == KamikazeState.CriticalFuse || currentState == KamikazeState.Dead || other == null) return;
            if (other.transform.root != null && other.transform.root.CompareTag("Player"))
            {
                BeginCriticalFuse();
            }
        }

        private void Update()
        {
            if (currentState == KamikazeState.Dead) return;
            if (target == null || !target.gameObject.activeInHierarchy) ResolveTarget();

            if (leapCooldownTimer > 0f) leapCooldownTimer -= Time.deltaTime;

            collisionRefreshTimer -= Time.deltaTime;
            if (collisionRefreshTimer <= 0f)
            {
                collisionRefreshTimer = 1.5f;
                IgnoreEntityCollisions();
            }

            if (CheckImmediateDetonationProximity())
            {
                LockZ();
                return;
            }

            float dist = GetDistance2DToTarget();

            switch (currentState)
            {
                case KamikazeState.Idle:
                    {
                        float idlePulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 3.5f);
                        ApplyCoreAndEyeVisuals(
                            new Color(1.0f, 0.34f, 0.06f, 1f), 1.35f + idlePulse * 0.55f,
                            new Color(1.0f, 0.08f, 0.05f, 1f), 2.4f,
                            false);
                    }
                    if (EnemyDetectionHelper.CanAcquireTarget(transform, target, detectionRadius, maxVerticalDetectionDiff, requireVisibleInCamera, cameraViewportMargin, requireLineOfSight, 0.35f))
                    {
                        ChangeState(KamikazeState.Stalk);
                    }
                    break;

                case KamikazeState.Stalk:
                    {
                        float stalkPulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 4.5f);
                        ApplyCoreAndEyeVisuals(
                            new Color(1.0f, 0.36f, 0.07f, 1f), 1.55f + stalkPulse * 0.70f,
                            new Color(1.0f, 0.08f, 0.05f, 1f), 2.6f,
                            true);
                    }
                    if (target == null || dist > loseAggroRadius)
                    {
                        ChangeState(KamikazeState.Idle);
                        break;
                    }
                    FaceTarget();
                    if (dist <= fuseTriggerRadius)
                    {
                        IgniteOverloadRush();
                        break;
                    }
                    if (IsPlayerAimingAtMe())
                    {
                        aimTimer += Time.deltaTime;
                        if (aimTimer >= aimIgniteDuration)
                        {
                            IgniteOverloadRush();
                        }
                    }
                    else
                    {
                        aimTimer = Mathf.Max(0f, aimTimer - Time.deltaTime * 2f);
                    }
                    break;

                case KamikazeState.OverloadRush:
                    FaceTarget();
                    if (proceduralRig != null) proceduralRig.SetPose(EnemyRigPose.Rush);
                    sparkTimer -= Time.deltaTime;
                    if (sparkTimer <= 0f)
                    {
                        sparkTimer = 0.08f;
                        if (CombatFeedbackController.HasInstance)
                        {
                            Vector3 sparkPos = thrusterPoint != null ? thrusterPoint.position : (transform.position + Vector3.up * 0.35f - transform.forward * 0.35f);
                            CombatFeedbackController.Instance.SpawnImpactSparks(sparkPos, -transform.forward + Vector3.up * 0.25f);
                        }
                    }
                    float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 24f);
                    ApplyCoreAndEyeVisuals(
                        Color.Lerp(new Color(1.0f, 0.38f, 0.05f, 1f), new Color(1.0f, 0.68f, 0.14f, 1f), pulse), 3.2f + pulse * 2.0f,
                        new Color(1.0f, 0.10f, 0.04f, 1f), 3.6f + pulse * 1.2f,
                        true);
                    break;

                case KamikazeState.CriticalFuse:
                    fuseTimer -= Time.deltaTime;
                    float p01 = 1f - Mathf.Clamp01(fuseTimer / Mathf.Max(0.03f, activeFuseDuration));
                    float flash = 0.5f + 0.5f * Mathf.Sin(Time.time * 46f);
                    if (proceduralRig != null) proceduralRig.SetPose(EnemyRigPose.Telegraph, p01);
                    if (blastWarningRing != null)
                    {
                        blastWarningRing.enabled = true;
                        float s = Mathf.Lerp(0.35f, 1.0f, p01);
                        blastWarningRing.transform.localScale = new Vector3(s, s, 1f);
                    }
                    Color critCol = Color.Lerp(new Color(1.0f, 0.16f, 0.04f, 1f), Color.white, flash * Mathf.Lerp(0.45f, 1f, p01));
                    ApplyCoreAndEyeVisuals(critCol, 5.0f + flash * 5.0f, critCol, 5.2f + flash * 5.0f, true);
                    if (fuseTimer <= 0f)
                    {
                        Detonate();
                    }
                    break;
            }

            if (proceduralRig != null && (currentState == KamikazeState.Idle || currentState == KamikazeState.Stalk))
            {
                float curVx = kinematicMotor != null ? kinematicMotor.CurrentVelocityX : (rb != null && !rb.isKinematic ? rb.linearVelocity.x : 0f);
                bool moving = Mathf.Abs(curVx) > 0.25f;
                proceduralRig.SetPose(moving ? EnemyRigPose.Move : EnemyRigPose.Idle);
            }

            LockZ();
        }

        private void FixedUpdate()
        {
            if (currentState == KamikazeState.Dead || rb == null) return;

            CheckImmediateDetonationProximity();

            if (currentState == KamikazeState.CriticalFuse)
            {
                if (kinematicMotor != null)
                {
                    kinematicMotor.MoveHorizontal(Mathf.Lerp(kinematicMotor.CurrentVelocityX, 0f, Time.fixedDeltaTime * 8f), Time.fixedDeltaTime);
                }
                else if (rb != null && !rb.isKinematic)
                {
                    rb.linearVelocity = new Vector3(Mathf.Lerp(rb.linearVelocity.x, 0f, Time.fixedDeltaTime * 8f), rb.linearVelocity.y, 0f);
                }
                LockZ();
                return;
            }

            float vx = 0f;
            float vy = kinematicMotor != null ? kinematicMotor.CurrentVelocityY : (rb != null && !rb.isKinematic ? rb.linearVelocity.y : 0f);

            if ((currentState == KamikazeState.Stalk || currentState == KamikazeState.OverloadRush) && target != null)
            {
                float dx = target.position.x - transform.position.x;
                float dy = (target.position.y + 0.5f) - transform.position.y;
                float absDx = Mathf.Abs(dx);
                float dirX = absDx > 0.05f ? Mathf.Sign(dx) : 1f;
                float spd = currentState == KamikazeState.OverloadRush ? rushSpeed : walkSpeed;
                bool grounded = IsGrounded();

                bool wallAhead = EnemyEnvironmentHelper.HasWallAhead(transform, dirX, 0.70f);
                bool lowStepAhead = HasLowStepAhead(dirX);
                bool groundAhead = EnemyEnvironmentHelper.HasWalkableGroundAhead(transform, dirX, 0.60f, 3.0f);

                if (grounded)
                {
                    if (lowStepAhead && !wallAhead)
                    {
                        vy = Mathf.Max(vy, 4.6f);
                        vx = dirX * spd;
                    }
                    else if (leapCooldownTimer <= 0f && ((dy > 0.75f && absDx <= 8.0f) || wallAhead || (!groundAhead && currentState == KamikazeState.OverloadRush && dy >= -2.5f)))
                    {
                        float neededJump = Mathf.Clamp(Mathf.Sqrt(2f * 9.81f * Mathf.Max(1.4f, dy + 1.4f)), 7.2f, leapVerticalSpeed + 2.5f);
                        vy = neededJump;
                        vx = dirX * Mathf.Max(spd, rushSpeed * 0.92f);
                        leapCooldownTimer = leapCooldown;
                    }
                    else if (groundAhead && !wallAhead)
                    {
                        vx = dirX * spd;
                    }
                    else
                    {
                        vx = 0f;
                    }
                }
                else
                {
                    Vector2 toTarget = new Vector2(dx, (target.position.y + 0.8f) - (transform.position.y + 0.65f));
                    if (toTarget.sqrMagnitude > 0.01f)
                    {
                        Vector2 desired = toTarget.normalized * airSteerSpeed;
                        float prevVx = kinematicMotor != null ? kinematicMotor.CurrentVelocityX : (rb != null && !rb.isKinematic ? rb.linearVelocity.x : 0f);
                        vx = Mathf.MoveTowards(prevVx, desired.x, Time.fixedDeltaTime * 22f);
                        if (currentState == KamikazeState.OverloadRush && toTarget.y < -0.2f)
                        {
                            vy = Mathf.MoveTowards(vy, Mathf.Max(-12f, desired.y), Time.fixedDeltaTime * 18f);
                        }
                    }
                }
            }

            if (kinematicMotor != null)
            {
                kinematicMotor.MoveXY(vx, vy, true, Time.fixedDeltaTime);
            }
            else if (rb != null && !rb.isKinematic)
            {
                rb.linearVelocity = new Vector3(vx, vy, 0f);
            }
            LockZ();
        }

        private void LateUpdate()
        {
            LockZ();
        }

        private bool IsGrounded()
        {
            Vector3 origin = transform.position + Vector3.up * 0.35f;
            origin.z = zLock;
            RaycastHit[] hits = Physics.SphereCastAll(origin, 0.28f, Vector3.down, 0.42f, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < hits.Length; i++)
            {
                if (EnemyEnvironmentHelper.IsHazardOrEntity(hits[i].collider, transform)) continue;
                if (hits[i].normal.y > 0.45f) return true;
            }
            return false;
        }

        private bool HasLowStepAhead(float dirX)
        {
            Vector3 lowOrigin = transform.position + Vector3.up * 0.22f;
            lowOrigin.z = zLock;
            Vector3 dir = new Vector3(Mathf.Sign(dirX), 0f, 0f);
            RaycastHit[] hits = Physics.RaycastAll(lowOrigin, dir, 0.72f, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < hits.Length; i++)
            {
                if (EnemyEnvironmentHelper.IsHazardOrEntity(hits[i].collider, transform)) continue;
                return true;
            }
            return false;
        }

        public void IgniteOverloadRush()
        {
            if (currentState == KamikazeState.OverloadRush || currentState == KamikazeState.CriticalFuse || currentState == KamikazeState.Dead) return;
            ChangeState(KamikazeState.OverloadRush);
        }

        public void BeginCriticalFuse()
        {
            BeginCriticalFuse(DetonationCause.SelfOrEnvironment, criticalFuseDuration);
        }

        public void BeginCriticalFuse(DetonationCause cause, float duration)
        {
            if (hasDetonated || currentState == KamikazeState.Dead) return;

            if (cause == DetonationCause.PlayerDirect)
            {
                detonationCause = DetonationCause.PlayerDirect;
            }
            else if (cause == DetonationCause.PlayerChain && detonationCause != DetonationCause.PlayerDirect)
            {
                detonationCause = DetonationCause.PlayerChain;
            }
            else if (detonationCause == DetonationCause.None)
            {
                detonationCause = cause == DetonationCause.None ? DetonationCause.SelfOrEnvironment : cause;
            }

            float safeDuration = Mathf.Max(0.03f, duration);
            if (currentState == KamikazeState.CriticalFuse)
            {
                if (safeDuration < fuseTimer)
                {
                    fuseTimer = safeDuration;
                    activeFuseDuration = Mathf.Max(0.03f, safeDuration);
                }
                return;
            }

            activeFuseDuration = safeDuration;
            ChangeState(KamikazeState.CriticalFuse);
            fuseTimer = safeDuration;
        }

        public void TriggerChainDetonation(DetonationCause cause, int nextDepth = 1)
        {
            if (hasDetonated || currentState == KamikazeState.Dead) return;
            if (cause != DetonationCause.PlayerChain) return;
            if (maxChainDepth > 0 && nextDepth > maxChainDepth) return;

            chainDepth = Mathf.Max(chainDepth, nextDepth);
            if (proceduralRig != null) proceduralRig.TriggerHitFlash();
            BeginCriticalFuse(DetonationCause.PlayerChain, chainReactionDelay);
        }

        private bool IsPlayerInstigator(GameObject instigator)
        {
            if (instigator == null) return false;
            if (instigator.CompareTag("Player")) return true;
            if (instigator.transform.root != null && instigator.transform.root.CompareTag("Player")) return true;
            if (instigator.GetComponent<PlasmaBullet>() != null || instigator.GetComponentInParent<PlasmaBullet>() != null) return true;
            return false;
        }

        private void ChangeState(KamikazeState next)
        {
            currentState = next;

            if (sprintTrail != null)
            {
                sprintTrail.emitting = next == KamikazeState.OverloadRush;
            }

            if (next == KamikazeState.CriticalFuse)
            {
                fuseTimer = criticalFuseDuration;
                OnStaggerStateChanged?.Invoke(true);
            }
            else if (next == KamikazeState.Idle || next == KamikazeState.Stalk)
            {
                ApplyCoreAndEyeVisuals(
                    new Color(1.0f, 0.34f, 0.06f, 1f), 1.6f,
                    new Color(1.0f, 0.08f, 0.05f, 1f), 2.5f,
                    next == KamikazeState.Stalk);
            }
        }

        public void Detonate()
        {
            if (hasDetonated) return;
            hasDetonated = true;
            isAlive = false;
            currentState = KamikazeState.Dead;
            if (detonationCause == DetonationCause.None)
            {
                detonationCause = DetonationCause.SelfOrEnvironment;
            }
            if (sprintTrail != null) sprintTrail.emitting = false;
            if (blastWarningRing != null) blastWarningRing.enabled = false;

            EmitDeathSignals();

            bool allowFriendlyFireAndChain = detonationCause == DetonationCause.PlayerDirect || detonationCause == DetonationCause.PlayerChain;

            Vector3 center = new Vector3(transform.position.x, transform.position.y + 0.35f, zLock);
            Collider[] hits = Physics.OverlapSphere(center, explosionRadius, ~0, QueryTriggerInteraction.Collide);
            var hitRoots = new System.Collections.Generic.HashSet<int>();

            for (int i = 0; i < hits.Length; i++)
            {
                Collider col = hits[i];
                if (col == null || col.transform.IsChildOf(transform)) continue;

                GameObject rootObj = col.transform.root != null ? col.transform.root.gameObject : col.gameObject;
                int rootId = rootObj.GetInstanceID();
                if (!hitRoots.Add(rootId)) continue;

                bool isPlayer = rootObj.CompareTag("Player");
                if (!isPlayer && !allowFriendlyFireAndChain) continue;

                if (!isPlayer)
                {
                    KamikazeBrain otherKamikaze = rootObj.GetComponent<KamikazeBrain>() ?? col.GetComponentInParent<KamikazeBrain>();
                    if (otherKamikaze != null && otherKamikaze != this)
                    {
                        if (!otherKamikaze.HasDetonated)
                        {
                            otherKamikaze.TriggerChainDetonation(DetonationCause.PlayerChain, chainDepth + 1);
                        }
                        continue;
                    }
                }

                IDamageable damageable = col.GetComponent<IDamageable>() ?? col.GetComponentInParent<IDamageable>();
                if (damageable == null || !damageable.IsAlive) continue;

                Vector3 push = rootObj.transform.position - transform.position;
                push.z = 0f;
                if (push.sqrMagnitude < 0.001f) push = Vector3.up;
                push.Normalize();

                DamageData dmg = new DamageData
                {
                    Amount = isPlayer ? playerExplosionDamage : friendlyFireDamage,
                    PoiseDamage = isPlayer ? 20f : friendlyFirePoise,
                    HitPoint = col.ClosestPoint(center),
                    HitDirection = push,
                    Instigator = gameObject,
                    IsParryable = false,
                    OverrideKnockback = true,
                    KnockbackForce = isPlayer ? 6.5f : 4.5f
                };

                damageable.TakeDamage(dmg);

                if (!isPlayer)
                {
                    if (CombatFeedbackController.HasInstance)
                    {
                        CombatFeedbackController.Instance.TriggerEnemyHitFeedback(rootObj, dmg.HitPoint, push);
                    }
                    if (!(damageable is Hurtbox))
                    {
                        IPoiseDamageable poiseTarget = col.GetComponent<IPoiseDamageable>() ?? col.GetComponentInParent<IPoiseDamageable>();
                        if (poiseTarget != null) poiseTarget.TakePoiseDamage(friendlyFirePoise);
                    }
                }
            }

            SpawnExplosionVFX(center, allowFriendlyFireAndChain);
            if (CombatFeedbackController.HasInstance)
            {
                CombatFeedbackController.Instance.TriggerPoiseBreakFeedback(center);
            }

            gameObject.SetActive(false);
            Destroy(gameObject, 0.05f);
        }

        private void EmitDeathSignals()
        {
            if (hasDroppedDeathSignals) return;
            hasDroppedDeathSignals = true;
            OnDeath?.Invoke();
            if (lootDropper != null && !lootDropper.HasDropped)
            {
                lootDropper.DropLoot();
            }
        }

        private void SpawnExplosionVFX(Vector3 center, bool isPlayerTriggered)
        {
            if (explosionVfxPrefab != null)
            {
                GameObject instance = Instantiate(explosionVfxPrefab, center, Quaternion.identity);
                HUMAN.VFX.RealisticExplosionVFXController ctrl = instance.GetComponent<HUMAN.VFX.RealisticExplosionVFXController>();
                if (ctrl != null)
                {
                    ctrl.PlayExplosion(isPlayerTriggered);
                }
                else
                {
                    Destroy(instance, 2.8f);
                }
                return;
            }

            GameObject vfx = new GameObject("KamikazeExplosionVFX");
            vfx.transform.position = center;
            Destroy(vfx, 0.5f);
        }

        private bool IsPlayerAimingAtMe()
        {
            if (Camera.main == null || Mouse.current == null || target == null) return false;
            if (!Mouse.current.rightButton.isPressed) return false;

            Vector2 screenPos = Mouse.current.position.ReadValue();
            Ray ray = Camera.main.ScreenPointToRay(new Vector3(screenPos.x, screenPos.y, 0f));
            Plane plane = new Plane(Vector3.forward, new Vector3(0f, 0f, zLock));
            if (!plane.Raycast(ray, out float enter) || enter <= 0f) return false;

            Vector3 cursorWorld = ray.GetPoint(enter);
            Vector2 playerToCursor = new Vector2(cursorWorld.x - target.position.x, cursorWorld.y - target.position.y);
            Vector2 playerToMe = new Vector2(transform.position.x - target.position.x, (transform.position.y + 0.38f) - target.position.y);
            if (playerToCursor.sqrMagnitude < 0.1f || playerToMe.sqrMagnitude < 0.1f) return false;

            return Vector2.Dot(playerToCursor.normalized, playerToMe.normalized) >= 0.88f;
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

        private void ApplyCoreAndEyeVisuals(Color coreColor, float coreEmission, Color eyeColor, float eyeEmission, bool lightOn)
        {
            if (coreRenderers != null && propBlock != null)
            {
                for (int i = 0; i < coreRenderers.Length; i++)
                {
                    if (coreRenderers[i] == null) continue;
                    coreRenderers[i].GetPropertyBlock(propBlock);
                    propBlock.SetColor(BaseColorId, coreColor);
                    propBlock.SetColor(ColorId, coreColor);
                    propBlock.SetColor(EmissionColorId, coreColor * coreEmission);
                    coreRenderers[i].SetPropertyBlock(propBlock);
                }
            }
            if (eyeRenderers != null && propBlock != null)
            {
                for (int i = 0; i < eyeRenderers.Length; i++)
                {
                    if (eyeRenderers[i] == null) continue;
                    eyeRenderers[i].GetPropertyBlock(propBlock);
                    propBlock.SetColor(BaseColorId, eyeColor);
                    propBlock.SetColor(ColorId, eyeColor);
                    propBlock.SetColor(EmissionColorId, eyeColor * eyeEmission);
                    eyeRenderers[i].SetPropertyBlock(propBlock);
                }
            }
            if (fuseLight != null)
            {
                fuseLight.enabled = lightOn;
                fuseLight.color = coreColor;
                fuseLight.intensity = lightOn ? Mathf.Clamp(coreEmission * 0.95f, 0.8f, 9f) : 0f;
            }
        }

        public void TakeDamage(DamageData damage)
        {
            if (hasDetonated || currentState == KamikazeState.Dead) return;

            bool fromPlayer = IsPlayerInstigator(damage.Instigator);
            if (damage.PoiseDamage > 0f)
            {
                lastPoiseHitFromPlayer = fromPlayer;
            }

            currentHealth = Mathf.Max(0f, currentHealth - damage.Amount);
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
                isAlive = false;
                EmitDeathSignals();
                DetonationCause killCause = fromPlayer ? DetonationCause.PlayerDirect : DetonationCause.SelfOrEnvironment;
                BeginCriticalFuse(killCause, criticalFuseDuration);
            }
            else if (currentState == KamikazeState.Idle || currentState == KamikazeState.Stalk)
            {
                IgniteOverloadRush();
            }
        }

        public void TakePoiseDamage(float poiseDamage)
        {
            if (hasDetonated || currentState == KamikazeState.Dead || poiseSystem == null) return;
            poiseSystem.TakePoiseDamage(poiseDamage);
        }

        public void TriggerParried()
        {
            if (hasDetonated || currentState == KamikazeState.Dead) return;
            BeginCriticalFuse(DetonationCause.PlayerDirect, criticalFuseDuration);
        }

        private void HandlePoiseBroken()
        {
            if (hasDetonated || currentState == KamikazeState.Dead) return;
            DetonationCause poiseCause = lastPoiseHitFromPlayer ? DetonationCause.PlayerDirect : DetonationCause.SelfOrEnvironment;
            BeginCriticalFuse(poiseCause, criticalFuseDuration);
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
