using System;
using UnityEngine;
using HUMAN.Core;
using HUMAN.Combat;
using HUMAN.Enemy;
using HUMAN.Enemies.Common;

namespace HUMAN.Enemies.Grenadier
{
    [SelectionBase]
    public class GrenadierBrain : MonoBehaviour, IDamageable, IPoiseDamageable, IEnemyStatusProvider, IParryReactable
    {
        public enum GrenadierState
        {
            Patrol,
            Positioning,
            ChargingLob,
            Staggered,
            Dead
        }

        public enum PositioningIntent
        {
            Hold,
            Approach,
            Retreat,
            RepositionForShot
        }

        public enum GrenadierBombType
        {
            RicochetCapsule,
            PhaseBomb
        }

        [Header("Health & Poise")]
        [SerializeField] private float maxHealth = 110f;
        [SerializeField] private PoiseSystem poiseSystem;

        [Header("Perception & Movement")]
        [SerializeField] private Transform target;
        [SerializeField] private float detectionRadius = 6.8f;
        [SerializeField] private float loseAggroRadius = 9.5f;
        [SerializeField] private float maxVerticalDetectionDiff = 5.5f;
        [SerializeField] private bool requireVisibleInCamera = true;
        [SerializeField, Range(0f, 0.25f)] private float cameraViewportMargin = 0.05f;
        [SerializeField] private float minSafeRange = 3.5f;
        [SerializeField] private float preferredMinRange = 4.6f;
        [SerializeField] private float preferredMaxRange = 6.6f;
        [SerializeField] private float maxAttackRange = 8.8f;
        [SerializeField] private float rangeHysteresis = 0.85f;
        [SerializeField] private float verticalPlatformThreshold = 1.8f;
        [SerializeField] private float moveSpeed = 3.6f;
        [SerializeField] private float patrolRange = 3.2f;

        [Header("Ricochet Gravity Capsule")]
        [SerializeField] private Transform muzzlePoint;
        [SerializeField] private float lobCooldown = 2.4f;
        [SerializeField] private float lobChargeDuration = 0.55f;
        [SerializeField, Range(0, 2)] private int capsuleBounces = 2;
        [SerializeField, Range(0.50f, 0.90f)] private float bounceRestitution = GrenadierCapsule.DefaultBounceRestitution;
        [SerializeField] private float linearDamping = GrenadierCapsule.DefaultLinearDamping;
        [SerializeField] private float vacuumDuration = 0.55f;
        [SerializeField] private float pullRadius = 6.2f;
        [SerializeField] private float explosionDamage = 18f;
        [SerializeField] private float staggerDuration = 1.15f;

        [Header("Phase Bomb (Platform-Piercing)")]
        [SerializeField] private GrenadierPhaseBomb phaseBombPrefab;
        [SerializeField] private float phaseBombCooldown = 4.2f;
        [SerializeField] private float phaseBombDamage = 16f;
        [SerializeField] private float phaseBombExplosionRadius = 3.1f;
        [SerializeField] private float postFireRecoveryDuration = 0.35f;

        [Header("Smart Bank-Shot Solver")]
        [SerializeField] private float solveCooldown = 0.30f;
        [SerializeField] private float maxLeadTime = 0.22f;
        [SerializeField] private float minSelfClearance = 1.65f;
        [SerializeField] private bool showBankShotTelegraph = true;

        [Header("References")]
        [SerializeField] private Renderer[] glowRenderers;
        [SerializeField] private Light chargeLight;
        [SerializeField] private EnemyLootDropper lootDropper;
        [SerializeField] private EnemyProceduralRig proceduralRig;

        private Rigidbody rb;
        private UnpushableKinematicMotor25D kinematicMotor;
        private Animator bodyAnimator;
        private Transform mortarTransform;
        private Quaternion mortarBaseLocalRot = Quaternion.identity;
        private float mortarAimBlend = 0f;
        private bool hasMortarBaseRot = false;
        private LineRenderer arcPreview;
        private float currentHealth;
        private bool isAlive = true;
        private bool isInitialized = false;
        private float zLock = 0f;
        private Vector3 spawnPosition;
        private int patrolDir = 1;
        private float cooldownTimer = 0f;
        private float phaseBombCooldownTimer = 0f;
        private float postFireRecoveryTimer = 0f;
        private float stateTimer = 0f;
        private float solveTimer = 0f;
        private GrenadierState currentState = GrenadierState.Patrol;
        private PositioningIntent currentIntent = PositioningIntent.Hold;
        private GrenadierBombType selectedBombType = GrenadierBombType.RicochetCapsule;
        private Vector3 phaseBombTargetPoint = Vector3.zero;
        private float phaseBombFuseTime = 1.4f;
        private float repositionTargetX = 0f;
        private bool hasRepositionTarget = false;
        private float repositionTimeout = 0f;
        private Vector3 lastTargetPos = Vector3.zero;
        private Vector3 estimatedTargetVel = Vector3.zero;
        private bool hasLastTargetPos = false;
        private GrenadierTrajectorySolution currentSolution;
        private MaterialPropertyBlock propBlock;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
        private static readonly int AnimSpeedId = Animator.StringToHash("Speed");
        private static readonly int AnimIsMovingId = Animator.StringToHash("IsMoving");
        private static readonly int AnimIsChargingId = Animator.StringToHash("IsCharging");
        private static readonly int AnimIsStaggeredId = Animator.StringToHash("IsStaggered");

        public float CurrentHealth => currentHealth;
        public float MaxHealth => maxHealth;
        public bool IsAlive => isAlive;
        public bool IsStaggered => currentState == GrenadierState.Staggered;
        public Transform Target => target;
        public PoiseSystem PoiseSystem => poiseSystem;
        public GrenadierState CurrentState => currentState;
        public PositioningIntent CurrentIntent => currentIntent;
        public GrenadierBombType SelectedBombType => selectedBombType;
        public GrenadierTrajectorySolution LastSolution => currentSolution;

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
            spawnPosition = transform.position;
            spawnPosition.z = zLock;
            transform.position = spawnPosition;
            propBlock = new MaterialPropertyBlock();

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
            if (bodyAnimator == null) bodyAnimator = GetComponentInChildren<Animator>(true);
            if (bodyAnimator != null) bodyAnimator.applyRootMotion = false;

            if (mortarTransform == null)
            {
                Transform[] allT = GetComponentsInChildren<Transform>(true);
                for (int i = 0; i < allT.Length; i++)
                {
                    if (allT[i].name == "ShoulderMortar")
                    {
                        mortarTransform = allT[i];
                        mortarBaseLocalRot = mortarTransform.localRotation;
                        hasMortarBaseRot = true;
                        break;
                    }
                }
            }

            if (arcPreview == null && muzzlePoint != null)
            {
                arcPreview = muzzlePoint.GetComponent<LineRenderer>();
                if (arcPreview == null) arcPreview = muzzlePoint.gameObject.AddComponent<LineRenderer>();
                arcPreview.useWorldSpace = true;
                arcPreview.positionCount = 12;
                arcPreview.startWidth = 0.055f;
                arcPreview.endWidth = 0.02f;
                arcPreview.material = new Material(Shader.Find("Sprites/Default"));
                arcPreview.startColor = new Color(0.85f, 0.35f, 1.0f, 0.72f);
                arcPreview.endColor = new Color(0.45f, 0.85f, 1.0f, 0.14f);
                arcPreview.enabled = false;
            }

            GroundEnemyProjectileBridge bridge = GetComponent<GroundEnemyProjectileBridge>();
            if (bridge == null) bridge = gameObject.AddComponent<GroundEnemyProjectileBridge>();
            bridge.Configure(gameObject, 18f, 16f);

            cooldownTimer = UnityEngine.Random.Range(0.5f, 1.1f);
            solveTimer = 0f;
            SetGlow(new Color(0.65f, 0.20f, 1.0f, 1f), 1.0f, false);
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
            if (target == null) ResolveTarget();
        }

        private void ResolveTarget()
        {
            GameObject p = GameObject.FindGameObjectWithTag("Player");
            if (p != null) target = p.transform;
        }

        public void ForceSetTarget(Transform newTarget)
        {
            target = newTarget;
            hasLastTargetPos = false;
            estimatedTargetVel = Vector3.zero;
        }

        private void UpdateTargetVelocity(float dt)
        {
            if (target == null || dt <= 0.0001f)
            {
                hasLastTargetPos = false;
                estimatedTargetVel = Vector3.zero;
                return;
            }
            Vector3 p = target.position;
            p.z = zLock;
            if (hasLastTargetPos)
            {
                Vector3 rawVel = (p - lastTargetPos) / dt;
                rawVel.z = 0f;
                if (rawVel.sqrMagnitude > 400f) rawVel = Vector3.zero;
                estimatedTargetVel = Vector3.Lerp(estimatedTargetVel, rawVel, Mathf.Clamp01(dt * 8f));
            }
            lastTargetPos = p;
            hasLastTargetPos = true;
        }

        private void Update()
        {
            if (!isAlive) return;
            if (target == null || !target.gameObject.activeInHierarchy) ResolveTarget();

            float dt = Time.deltaTime;
            UpdateTargetVelocity(dt);

            if (cooldownTimer > 0f) cooldownTimer -= dt;
            if (phaseBombCooldownTimer > 0f) phaseBombCooldownTimer -= dt;
            if (postFireRecoveryTimer > 0f) postFireRecoveryTimer -= dt;
            if (solveTimer > 0f) solveTimer -= dt;
            if (repositionTimeout > 0f)
            {
                repositionTimeout -= dt;
                if (repositionTimeout <= 0f) hasRepositionTarget = false;
            }

            float dist = target != null ? Vector2.Distance(transform.position, target.position) : float.MaxValue;

            switch (currentState)
            {
                case GrenadierState.Patrol:
                    currentIntent = PositioningIntent.Hold;
                    if (EnemyDetectionHelper.CanAcquireTarget(transform, target, detectionRadius, maxVerticalDetectionDiff, requireVisibleInCamera, cameraViewportMargin, false, 0.9f))
                    {
                        ChangeState(GrenadierState.Positioning);
                    }
                    break;

                case GrenadierState.Positioning:
                    if (target == null || dist > loseAggroRadius)
                    {
                        hasRepositionTarget = false;
                        ChangeState(GrenadierState.Patrol);
                        break;
                    }
                    FaceTarget();
                    UpdatePositioningIntent();

                    if (cooldownTimer <= 0f && postFireRecoveryTimer <= 0f && dist <= maxAttackRange && solveTimer <= 0f)
                    {
                        solveTimer = solveCooldown;
                        if (DecideShotForCurrentTarget())
                        {
                            hasRepositionTarget = false;
                            ChangeState(GrenadierState.ChargingLob);
                        }
                        else
                        {
                            TrySelectRepositionOffset();
                        }
                    }
                    break;

                case GrenadierState.ChargingLob:
                    FaceTarget();
                    stateTimer -= dt;
                    float prog = 1f - Mathf.Clamp01(stateTimer / Mathf.Max(0.05f, lobChargeDuration));
                    if (selectedBombType == GrenadierBombType.PhaseBomb)
                    {
                        SetGlow(Color.Lerp(new Color(0.10f, 0.78f, 1.0f, 1f), new Color(0.55f, 1.0f, 1.0f, 1f), prog), Mathf.Lerp(1.8f, 4.8f, prog), true);
                    }
                    else
                    {
                        SetGlow(Color.Lerp(new Color(0.65f, 0.20f, 1.0f, 1f), new Color(1.0f, 0.35f, 0.85f, 1f), prog), Mathf.Lerp(1.5f, 4.5f, prog), true);
                    }
                    if (proceduralRig != null) proceduralRig.SetPose(EnemyRigPose.Telegraph, prog);
                    UpdateArcPreview(true);
                    if (stateTimer <= 0f)
                    {
                        UpdateArcPreview(false);
                        if (selectedBombType == GrenadierBombType.PhaseBomb)
                        {
                            FirePhaseBomb();
                            phaseBombCooldownTimer = phaseBombCooldown;
                        }
                        else
                        {
                            FireGrenadierCapsule();
                        }
                        if (proceduralRig != null) proceduralRig.TriggerRecoil(0.45f);
                        cooldownTimer = lobCooldown;
                        postFireRecoveryTimer = postFireRecoveryDuration;
                        ChangeState(GrenadierState.Positioning);
                    }
                    break;

                case GrenadierState.Staggered:
                    UpdateArcPreview(false);
                    if (proceduralRig != null) proceduralRig.SetPose(EnemyRigPose.Staggered);
                    stateTimer -= dt;
                    if (stateTimer <= 0f)
                    {
                        ChangeState(GrenadierState.Positioning);
                    }
                    break;
            }

            float curVx = kinematicMotor != null ? kinematicMotor.CurrentVelocityX : (rb != null && !rb.isKinematic ? rb.linearVelocity.x : 0f);
            bool moving = Mathf.Abs(curVx) > 0.25f;

            if (proceduralRig != null && (currentState == GrenadierState.Patrol || currentState == GrenadierState.Positioning))
            {
                proceduralRig.SetPose(moving ? EnemyRigPose.Move : EnemyRigPose.Idle);
            }

            if (bodyAnimator != null && bodyAnimator.isActiveAndEnabled && bodyAnimator.runtimeAnimatorController != null)
            {
                bool isCharging = currentState == GrenadierState.ChargingLob;
                bool isStaggered = currentState == GrenadierState.Staggered;
                bool animMoving = moving && !isCharging && !isStaggered;
                bodyAnimator.SetFloat(AnimSpeedId, animMoving ? Mathf.Abs(curVx) : 0f);
                bodyAnimator.SetBool(AnimIsMovingId, animMoving);
                bodyAnimator.SetBool(AnimIsChargingId, isCharging);
                bodyAnimator.SetBool(AnimIsStaggeredId, isStaggered);
            }

            LockZ();
        }

        private void UpdatePositioningIntent()
        {
            if (target == null)
            {
                currentIntent = PositioningIntent.Hold;
                return;
            }

            float dx = target.position.x - transform.position.x;
            float absDx = Mathf.Abs(dx);
            float absDy = Mathf.Abs(target.position.y - transform.position.y);
            float dirToPlayer = dx >= 0f ? 1f : -1f;
            float awayDir = -dirToPlayer;

            if (hasRepositionTarget)
            {
                if (Mathf.Abs(repositionTargetX - transform.position.x) <= 0.35f)
                {
                    hasRepositionTarget = false;
                    currentIntent = PositioningIntent.Hold;
                }
                else
                {
                    float repDir = Mathf.Sign(repositionTargetX - transform.position.x);
                    if (HasGroundAhead(repDir))
                    {
                        currentIntent = PositioningIntent.RepositionForShot;
                        return;
                    }
                    hasRepositionTarget = false;
                }
            }

            bool differentPlatform = absDy > verticalPlatformThreshold;
            float minBand = differentPlatform ? Mathf.Max(minSafeRange, preferredMinRange * 0.85f) : minSafeRange;
            float maxBand = preferredMaxRange;
            float halfHyst = rangeHysteresis * 0.5f;

            if (currentIntent == PositioningIntent.Retreat)
            {
                if (absDx >= minBand + rangeHysteresis || !HasGroundAhead(awayDir))
                {
                    currentIntent = PositioningIntent.Hold;
                }
                return;
            }

            if (currentIntent == PositioningIntent.Approach)
            {
                if (absDx <= maxBand - halfHyst || !HasGroundAhead(dirToPlayer))
                {
                    currentIntent = PositioningIntent.Hold;
                }
                return;
            }

            if (absDx < minBand)
            {
                currentIntent = HasGroundAhead(awayDir) ? PositioningIntent.Retreat : PositioningIntent.Hold;
            }
            else if (absDx > maxBand)
            {
                if (currentSolution.IsValid && Vector2.Distance(transform.position, target.position) <= maxAttackRange)
                {
                    currentIntent = PositioningIntent.Hold;
                }
                else
                {
                    currentIntent = HasGroundAhead(dirToPlayer) ? PositioningIntent.Approach : PositioningIntent.Hold;
                }
            }
            else
            {
                currentIntent = PositioningIntent.Hold;
            }
        }

        private void FixedUpdate()
        {
            if (!isAlive || rb == null) return;

            float vx = 0f;

            if (currentState == GrenadierState.Patrol)
            {
                float dx = transform.position.x - spawnPosition.x;
                if (dx > patrolRange) patrolDir = -1;
                else if (dx < -patrolRange) patrolDir = 1;
                if (!HasGroundAhead(patrolDir)) patrolDir = -patrolDir;
                vx = patrolDir * (moveSpeed * 0.6f);
                FaceX(patrolDir);
            }
            else if (currentState == GrenadierState.Positioning && target != null)
            {
                float dx = target.position.x - transform.position.x;
                float dirToPlayer = dx >= 0f ? 1f : -1f;

                if (currentIntent == PositioningIntent.Retreat)
                {
                    float away = -dirToPlayer;
                    if (HasGroundAhead(away)) vx = away * moveSpeed;
                    else currentIntent = PositioningIntent.Hold;
                }
                else if (currentIntent == PositioningIntent.Approach)
                {
                    if (HasGroundAhead(dirToPlayer)) vx = dirToPlayer * (moveSpeed * 0.9f);
                    else currentIntent = PositioningIntent.Hold;
                }
                else if (currentIntent == PositioningIntent.RepositionForShot && hasRepositionTarget)
                {
                    float repDx = repositionTargetX - transform.position.x;
                    if (Mathf.Abs(repDx) > 0.25f)
                    {
                        float repDir = Mathf.Sign(repDx);
                        if (HasGroundAhead(repDir)) vx = repDir * moveSpeed;
                        else
                        {
                            hasRepositionTarget = false;
                            currentIntent = PositioningIntent.Hold;
                        }
                    }
                    else
                    {
                        hasRepositionTarget = false;
                        currentIntent = PositioningIntent.Hold;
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
            ApplyMortarAimLateUpdate(Time.deltaTime);
            LockZ();
        }

        private void ChangeState(GrenadierState next)
        {
            bool wasStaggered = currentState == GrenadierState.Staggered;
            currentState = next;
            bool isNowStaggered = next == GrenadierState.Staggered;

            if (wasStaggered != isNowStaggered)
            {
                OnStaggerStateChanged?.Invoke(isNowStaggered);
            }

            if (next == GrenadierState.ChargingLob)
            {
                stateTimer = lobChargeDuration;
            }
            else if (next == GrenadierState.Staggered)
            {
                stateTimer = staggerDuration;
                SetGlow(new Color(0.25f, 0.75f, 1.0f, 1f), 0.5f, false);
            }
            else
            {
                SetGlow(new Color(0.65f, 0.20f, 1.0f, 1f), 1.0f, false);
            }
        }

        private Vector3 GetMuzzleOrigin()
        {
            Vector3 origin = muzzlePoint != null ? muzzlePoint.position : (transform.position + Vector3.up * 1.9f + transform.forward * 0.32f);
            origin.z = zLock;
            return origin;
        }

        private Vector3 GetPredictedTargetPoint()
        {
            if (target == null)
            {
                Vector3 fallback = transform.position + transform.forward * 6f;
                fallback.z = zLock;
                return fallback;
            }
            Vector3 basePt = target.position + Vector3.up * 0.75f;
            float dist = Vector2.Distance(transform.position, target.position);
            float leadT = Mathf.Clamp(dist * 0.03f, 0f, maxLeadTime);
            Vector3 lead = estimatedTargetVel * leadT;
            lead.z = 0f;
            lead.y = Mathf.Clamp(lead.y, -0.6f, 0.6f);
            Vector3 predicted = basePt + lead;
            predicted.z = zLock;
            return predicted;
        }

        public bool DecideShotForCurrentTarget()
        {
            Vector3 origin = GetMuzzleOrigin();
            Vector3 targetPos = GetPredictedTargetPoint();
            GrenadierTrajectorySolution ricochetSol = SolveShotForCurrentTarget();
            bool platformBlocked = IsPlatformBlockingDirectLine(origin, targetPos);
            bool heightDiff = target != null && Mathf.Abs(target.position.y - transform.position.y) > 1.35f;

            if (ricochetSol.IsValid && !ricochetSol.IsBankShot && !platformBlocked)
            {
                selectedBombType = GrenadierBombType.RicochetCapsule;
                currentSolution = ricochetSol;
                return true;
            }

            bool preferPhase = (platformBlocked || heightDiff) && (phaseBombCooldownTimer <= 0f || !ricochetSol.IsValid);
            if (preferPhase || !ricochetSol.IsValid)
            {
                GrenadierTrajectorySolution phaseSol;
                if (TrySolvePhaseBombSolution(origin, targetPos, out phaseSol))
                {
                    selectedBombType = GrenadierBombType.PhaseBomb;
                    currentSolution = phaseSol;
                    phaseBombTargetPoint = targetPos;
                    phaseBombFuseTime = Mathf.Clamp(phaseSol.FlightTime + 0.14f, 0.65f, 2.20f);
                    return true;
                }
            }

            if (ricochetSol.IsValid)
            {
                selectedBombType = GrenadierBombType.RicochetCapsule;
                currentSolution = ricochetSol;
                return true;
            }

            return false;
        }

        private bool IsPlatformBlockingDirectLine(Vector3 origin, Vector3 targetPos)
        {
            Vector3 delta = targetPos - origin;
            delta.z = 0f;
            float dist = delta.magnitude;
            if (dist < 0.5f) return false;
            RaycastHit[] hits = Physics.RaycastAll(origin, delta / dist, dist, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < hits.Length; i++)
            {
                Collider col = hits[i].collider;
                if (col == null || col.isTrigger) continue;
                if (col.transform.IsChildOf(transform)) continue;
                if (col.transform.root != null && col.transform.root.CompareTag("Player")) continue;
                if (col.GetComponentInParent<IDamageable>() != null) continue;
                Vector3 n = hits[i].normal;
                if (Mathf.Abs(n.y) > 0.55f || col.bounds.size.x > col.bounds.size.y * 1.1f)
                {
                    return true;
                }
            }
            return false;
        }

        public bool TrySolvePhaseBombSolution(Vector3 origin, Vector3 targetPos, out GrenadierTrajectorySolution sol)
        {
            origin.z = zLock;
            targetPos.z = zLock;
            float g = GrenadierPhaseBomb.DefaultGravity;
            float dx = targetPos.x - origin.x;
            float dy = targetPos.y - origin.y;
            float flightT = Mathf.Clamp(Mathf.Abs(dx) / 8.5f + Mathf.Max(0f, dy) * 0.08f, 0.58f, 1.35f);
            float vx = dx / flightT;
            float vy = (dy + 0.5f * g * flightT * flightT) / flightT;
            Vector3 v0 = new Vector3(vx, vy, 0f);
            if (v0.magnitude < 4.5f || v0.magnitude > 21.0f)
            {
                sol = new GrenadierTrajectorySolution { IsValid = false };
                return false;
            }

            int steps = 20;
            Vector3[] samples = new Vector3[steps + 1];
            Vector3 prevPt = origin;
            samples[0] = origin;
            for (int i = 1; i <= steps; i++)
            {
                float t = (i / (float)steps) * flightT;
                Vector3 pt = origin + v0 * t + new Vector3(0f, -0.5f * g * t * t, 0f);
                pt.z = zLock;
                Vector3 seg = pt - prevPt;
                float segD = seg.magnitude;
                if (segD > 0.01f)
                {
                    RaycastHit[] hits = Physics.SphereCastAll(prevPt, GrenadierPhaseBomb.DefaultRadius * 0.9f, seg / segD, segD, ~0, QueryTriggerInteraction.Ignore);
                    for (int h = 0; h < hits.Length; h++)
                    {
                        Collider c = hits[h].collider;
                        if (c == null || c.isTrigger || c.transform.IsChildOf(transform)) continue;
                        if (c.transform.root != null && c.transform.root.CompareTag("Player")) continue;
                        if (c.GetComponentInParent<IDamageable>() != null) continue;
                        Vector3 n = hits[h].normal;
                        bool isOuterWall = Mathf.Abs(n.x) > 0.72f && Mathf.Abs(n.y) < 0.45f && c.bounds.size.y >= 3.0f && c.bounds.size.y > c.bounds.size.x * 1.4f;
                        if (isOuterWall)
                        {
                            sol = new GrenadierTrajectorySolution { IsValid = false };
                            return false;
                        }
                    }
                }
                samples[i] = pt;
                prevPt = pt;
            }

            sol = new GrenadierTrajectorySolution
            {
                IsValid = true,
                LaunchVelocity = v0,
                BouncesUsed = 0,
                IsBankShot = false,
                FirstBouncePoint = Vector3.zero,
                PredictedImpactPoint = targetPos,
                ClosestDistanceToTarget = 0f,
                FlightTime = flightT,
                Score = flightT,
                SamplePoints = samples
            };
            return true;
        }

        public GrenadierPhaseBomb FirePhaseBomb()
        {
            Vector3 origin = GetMuzzleOrigin();
            Vector3 targetPos = phaseBombTargetPoint != Vector3.zero ? phaseBombTargetPoint : GetPredictedTargetPoint();
            Vector3 launchVel;
            float fuse = phaseBombFuseTime;
            if (currentSolution.IsValid)
            {
                launchVel = currentSolution.LaunchVelocity;
            }
            else
            {
                GrenadierTrajectorySolution sol;
                if (!TrySolvePhaseBombSolution(origin, targetPos, out sol)) return null;
                currentSolution = sol;
                launchVel = sol.LaunchVelocity;
                fuse = Mathf.Clamp(sol.FlightTime + 0.14f, 0.65f, 2.20f);
            }
            launchVel.z = 0f;
            return GrenadierPhaseBomb.Spawn(
                phaseBombPrefab,
                origin,
                launchVel,
                targetPos,
                gameObject,
                zLock,
                fuse,
                phaseBombDamage,
                phaseBombExplosionRadius);
        }

        public GrenadierTrajectorySolution SolveShotForCurrentTarget()
        {
            Vector3 origin = GetMuzzleOrigin();
            Vector3 targetPos = GetPredictedTargetPoint();
            float expRad = Mathf.Clamp(pullRadius * 0.65f, 3.0f, 4.2f);
            float hitTol = Mathf.Clamp(expRad * 0.78f, 1.8f, 3.0f);

            return GrenadierTrajectorySolver.Solve(
                origin,
                targetPos,
                gameObject,
                capsuleBounces,
                hitTol,
                minSelfClearance,
                GrenadierCapsule.DefaultGravity,
                GrenadierCapsule.DefaultCapsuleRadius,
                bounceRestitution,
                linearDamping,
                zLock);
        }

        private void TrySelectRepositionOffset()
        {
            if (target == null) return;
            float dirToPlayer = target.position.x >= transform.position.x ? 1f : -1f;
            float[] offsets = { -dirToPlayer * 2.2f, dirToPlayer * 2.2f, -dirToPlayer * 3.4f, dirToPlayer * 3.4f };

            Vector3 muzzleLocalOffset = GetMuzzleOrigin() - transform.position;
            Vector3 targetPos = GetPredictedTargetPoint();
            float expRad = Mathf.Clamp(pullRadius * 0.65f, 3.0f, 4.2f);
            float hitTol = Mathf.Clamp(expRad * 0.80f, 1.8f, 3.1f);

            for (int i = 0; i < offsets.Length; i++)
            {
                float off = offsets[i];
                float dir = Mathf.Sign(off);
                if (!HasGroundAhead(dir)) continue;

                Vector3 testOrigin = transform.position + new Vector3(off, 0f, 0f) + muzzleLocalOffset;
                testOrigin.z = zLock;
                GrenadierTrajectorySolution cand = GrenadierTrajectorySolver.Solve(
                    testOrigin,
                    targetPos,
                    gameObject,
                    capsuleBounces,
                    hitTol,
                    minSelfClearance,
                    GrenadierCapsule.DefaultGravity,
                    GrenadierCapsule.DefaultCapsuleRadius,
                    bounceRestitution,
                    linearDamping,
                    zLock);
                if (cand.IsValid)
                {
                    repositionTargetX = transform.position.x + off;
                    hasRepositionTarget = true;
                    repositionTimeout = 1.6f;
                    currentIntent = PositioningIntent.RepositionForShot;
                    return;
                }
            }

            float fallbackDir = HasGroundAhead(-dirToPlayer) ? -dirToPlayer : (HasGroundAhead(dirToPlayer) ? dirToPlayer : 0f);
            if (Mathf.Abs(fallbackDir) > 0.5f)
            {
                repositionTargetX = transform.position.x + fallbackDir * 2.0f;
                hasRepositionTarget = true;
                repositionTimeout = 1.1f;
                currentIntent = PositioningIntent.RepositionForShot;
            }
        }

        public GrenadierCapsule FireGrenadierCapsule()
        {
            Vector3 origin = GetMuzzleOrigin();
            Vector3 launchVel;
            if (currentSolution.IsValid)
            {
                launchVel = currentSolution.LaunchVelocity;
            }
            else
            {
                GrenadierTrajectorySolution sol = SolveShotForCurrentTarget();
                if (!sol.IsValid) return null;
                currentSolution = sol;
                launchVel = sol.LaunchVelocity;
            }

            launchVel.z = 0f;
            return GrenadierCapsule.Spawn(
                origin,
                launchVel,
                gameObject,
                zLock,
                capsuleBounces,
                vacuumDuration,
                pullRadius,
                explosionDamage,
                bounceRestitution,
                linearDamping);
        }

        private void ApplyMortarAimLateUpdate(float dt)
        {
            if (mortarTransform == null || !hasMortarBaseRot) return;
            bool aiming = currentState == GrenadierState.ChargingLob && currentSolution.IsValid && currentSolution.LaunchVelocity.sqrMagnitude > 0.01f;
            mortarAimBlend = Mathf.MoveTowards(mortarAimBlend, aiming ? 1f : 0f, dt * 6f);
            if (mortarAimBlend <= 0.001f)
            {
                mortarTransform.localRotation = mortarBaseLocalRot;
                return;
            }

            Vector3 lv = currentSolution.LaunchVelocity;
            float horiz = Mathf.Max(0.1f, Mathf.Abs(lv.x));
            float elevDeg = Mathf.Clamp(Mathf.Atan2(lv.y, horiz) * Mathf.Rad2Deg, 26f, 68f);
            float rad = elevDeg * Mathf.Deg2Rad;
            Vector3 desiredBarrelUp = (transform.forward * Mathf.Cos(rad) + Vector3.up * Mathf.Sin(rad)).normalized;
            Vector3 desiredBarrelRight = transform.right;
            Vector3 desiredBarrelFwd = Vector3.Cross(desiredBarrelRight, desiredBarrelUp).normalized;
            Quaternion worldTargetRot = Quaternion.LookRotation(desiredBarrelFwd, desiredBarrelUp);
            Quaternion localTargetRot = mortarTransform.parent != null
                ? Quaternion.Inverse(mortarTransform.parent.rotation) * worldTargetRot
                : worldTargetRot;
            mortarTransform.localRotation = Quaternion.Slerp(mortarBaseLocalRot, localTargetRot, mortarAimBlend);
        }

        private bool HasGroundAhead(float dirX)
        {
            return EnemyEnvironmentHelper.HasWalkableGroundAhead(transform, dirX, 0.85f, 2.2f)
                && !EnemyEnvironmentHelper.HasWallAhead(transform, dirX, 0.85f);
        }

        private void UpdateArcPreview(bool active)
        {
            if (arcPreview == null) return;
            bool shouldShow = active && showBankShotTelegraph && currentSolution.IsValid && currentSolution.SamplePoints != null && currentSolution.SamplePoints.Length >= 2;
            arcPreview.enabled = shouldShow;
            if (!shouldShow) return;

            Vector3[] pts = currentSolution.SamplePoints;
            int count = pts.Length;
            if (selectedBombType == GrenadierBombType.PhaseBomb)
            {
                arcPreview.startColor = new Color(0.15f, 0.95f, 1.0f, 0.85f);
                arcPreview.endColor = new Color(0.60f, 1.0f, 1.0f, 0.20f);
            }
            else if (currentSolution.IsBankShot)
            {
                arcPreview.startColor = new Color(0.92f, 0.30f, 1.0f, 0.78f);
                arcPreview.endColor = new Color(0.95f, 0.55f, 1.0f, 0.16f);
            }
            else
            {
                arcPreview.startColor = new Color(0.80f, 0.35f, 1.0f, 0.65f);
                arcPreview.endColor = new Color(0.35f, 0.85f, 1.0f, 0.14f);
            }

            arcPreview.positionCount = count;
            for (int i = 0; i < count; i++)
            {
                Vector3 pt = pts[i];
                pt.z = zLock;
                arcPreview.SetPosition(i, pt);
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

        private void SetGlow(Color c, float emission, bool lightOn)
        {
            if (glowRenderers != null && propBlock != null)
            {
                for (int i = 0; i < glowRenderers.Length; i++)
                {
                    if (glowRenderers[i] == null) continue;
                    glowRenderers[i].GetPropertyBlock(propBlock);
                    propBlock.SetColor(BaseColorId, c);
                    propBlock.SetColor(ColorId, c);
                    propBlock.SetColor(EmissionColorId, c * emission);
                    glowRenderers[i].SetPropertyBlock(propBlock);
                }
            }
            if (chargeLight != null)
            {
                chargeLight.enabled = lightOn;
                chargeLight.color = c;
                chargeLight.intensity = lightOn ? emission * 1.4f : 0f;
            }
        }

        public void TakeDamage(DamageData damage)
        {
            if (!isAlive) return;
            currentHealth = Mathf.Max(0f, currentHealth - damage.Amount);
            OnHealthChanged?.Invoke(currentHealth, maxHealth);
            if (currentHealth > 0f && currentState == GrenadierState.Patrol)
            {
                ChangeState(GrenadierState.Positioning);
            }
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
            ChangeState(GrenadierState.Staggered);
        }

        private void HandlePoiseBroken()
        {
            if (!isAlive) return;
            if (CombatFeedbackController.HasInstance)
            {
                CombatFeedbackController.Instance.TriggerPoiseBreakFeedback(transform.position);
            }
            ChangeState(GrenadierState.Staggered);
        }

        private void Die()
        {
            if (!isAlive) return;
            isAlive = false;
            currentState = GrenadierState.Dead;
            UpdateArcPreview(false);
            OnDeath?.Invoke();
            if (lootDropper != null && !lootDropper.HasDropped) lootDropper.DropLoot();
            EnemyProceduralRig.SpawnDeathBurst(transform.position + Vector3.up * 0.9f, new Color(0.82f, 0.28f, 1.0f, 1f), new Color(0.28f, 0.85f, 1.0f, 1f));
            gameObject.SetActive(false);
            Destroy(gameObject, 0.05f);
        }

#if UNITY_EDITOR
        private void OnDrawGizmosSelected()
        {
            Vector3 c = transform.position;
            Gizmos.color = Color.red;
            Gizmos.DrawWireSphere(c, minSafeRange);
            Gizmos.color = Color.green;
            Gizmos.DrawWireSphere(c, preferredMinRange);
            Gizmos.DrawWireSphere(c, preferredMaxRange);
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireSphere(c, maxAttackRange);
            Gizmos.color = Color.cyan;
            Gizmos.DrawWireSphere(c, loseAggroRadius);

            if (currentSolution.IsValid && currentSolution.SamplePoints != null && currentSolution.SamplePoints.Length >= 2)
            {
                Gizmos.color = currentSolution.IsBankShot ? Color.magenta : new Color(0.4f, 0.9f, 1f, 1f);
                for (int i = 0; i < currentSolution.SamplePoints.Length - 1; i++)
                {
                    Gizmos.DrawLine(currentSolution.SamplePoints[i], currentSolution.SamplePoints[i + 1]);
                }
                if (currentSolution.IsBankShot)
                {
                    Gizmos.color = Color.yellow;
                    Gizmos.DrawWireSphere(currentSolution.FirstBouncePoint, 0.26f);
                }
                Gizmos.color = Color.red;
                Gizmos.DrawWireSphere(currentSolution.PredictedImpactPoint, 0.22f);
            }
        }
#endif
    }
}
