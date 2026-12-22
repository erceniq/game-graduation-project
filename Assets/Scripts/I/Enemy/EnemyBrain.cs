using System;
using UnityEngine;
using HUMAN.Core;
using HUMAN.Combat;
using HUMAN.Enemy.StateMachine;
using HUMAN.Enemy.StateMachine.States;

namespace HUMAN.Enemy
{

    [SelectionBase]
    public class EnemyBrain : MonoBehaviour, IDamageable, IPoiseDamageable, IEnemyStatusProvider, IParryReactable
    {
        [Header("Health & Poise")]
        [SerializeField] private float maxHealth = 100f;
        [SerializeField] private PoiseSystem poiseSystem;

        [Header("Perception & Detection")]
        [Tooltip("Düşmanın hedefi (Genellikle Oyuncu)")]
        [SerializeField] private Transform target;
        [Tooltip("Oyuncuyu algılama yarıçapı")]
        [SerializeField] private float detectionRadius = 4.4f;
        [Tooltip("Saldırı mesafesi")]
        [SerializeField] private float attackRadius = 1.75f;
        [Tooltip("Hedefi tamamen kaybetme mesafesi")]
        [SerializeField] private float loseTargetRadius = 6.4f;
        [SerializeField] private float maxVerticalDetectionDiff = 3.2f;
        [SerializeField] private bool requireVisibleInCamera = true;
        [SerializeField, Range(0f, 0.25f)] private float cameraViewportMargin = 0.05f;
        [SerializeField] private bool requireLineOfSight = true;

        [Header("Movement Settings")]
        [SerializeField] private float chaseSpeed = 3.5f;
        [SerializeField] private float patrolSpeed = 1.8f;
        [Tooltip("Devriye noktaları (Opsiyonel)")]
        [SerializeField] private Transform[] patrolWaypoints;

        [Header("Spacing & Anti-Overlap (2.5D)")]
        [Tooltip("Düşmanın kovalarken oyuncudan ne kadar uzakta durup saldıracağı (X ekseni mesafesi)")]
        [SerializeField] private float stoppingDistance = 1.35f;
        [Tooltip("Karakterlerin silüetlerinin iç içe geçmemesi için izin verilen minimum mesafe")]
        [SerializeField] private float minSeparationDistance = 1.15f;
        [Tooltip("İç içe geçildiğinde karakteri dışa itme kuvveti")]
        [SerializeField] private float antiOverlapPushForce = 4.0f;

        [Header("2.5D Knockback Settings")]
        [SerializeField] private bool disablePhysicalKnockback = false;
        [Tooltip("Normal vuruşlarda geri tepme kuvveti")]
        [SerializeField] private float normalHitKnockback = 3.5f;
        [Tooltip("Finisher darbesi, sersemleme veya parry anında geri tepme kuvveti")]
        [SerializeField] private float heavyHitKnockback = 7.5f;
        [Tooltip("Geri tepme sönümlenme hızı")]
        [SerializeField] private float knockbackDecay = 12.0f;

        [Header("Combat Timers (Soulslike Game-Feel)")]
        [Tooltip("Duruş kırıldığında (Poise Broken) veya parry edildiğinde sersem kalma süresi")]
        [SerializeField] private float staggerDuration = 2.5f;

        [Header("Combo Attack Settings")]
        [Tooltip("Düşmanın oyuncu menzilde kaldığı sürece yapabileceği maksimum ardışık vuruş sayısı (1-3)")]
        [SerializeField] private int maxComboHits = 3;

        [Header("Combo 1 Timings (Attack 1 - Right Hook)")]
        [Tooltip("Yumruk ileri fırlayana kadar hazırlık süresi (Mixamo attack1 vuruş karesiyle senkronize)")]
        [SerializeField] private float combo1Telegraph = 0.60f;
        [Tooltip("Yumruğun en ileri uzandığı ve hasar verdiği pencere süresi")]
        [SerializeField] private float combo1Active = 0.20f;
        [Tooltip("Yumruğun geri çekilme toparlanma süresi")]
        [SerializeField] private float combo1Recovery = 0.45f;

        [Header("Combo 2 Timings (Attack 2 - Cross Strike)")]
        [SerializeField] private float combo2Telegraph = 0.50f;
        [SerializeField] private float combo2Active = 0.20f;
        [SerializeField] private float combo2Recovery = 0.40f;

        [Header("Combo 3 Timings (Attack 3 - Heavy Finisher)")]
        [SerializeField] private float combo3Telegraph = 0.70f;
        [SerializeField] private float combo3Active = 0.28f;
        [SerializeField] private float combo3Recovery = 0.60f;

        [Header("Combo Lunge & Graduated Knockback")]
        [Tooltip("1. ara kombo vuruşunun oyuncuya uyguladığı minimum yatay geri itme")]
        [SerializeField] private float combo1Knockback = 0.85f;
        [Tooltip("2. ara kombo vuruşunun oyuncuya uyguladığı minimum yatay geri itme")]
        [SerializeField] private float combo2Knockback = 1.05f;
        [Tooltip("3. bitirici (finisher) vuruşunun oyuncuya uyguladığı güçlü yatay geri itme")]
        [SerializeField] private float combo3FinisherKnockback = 6.50f;
        [Tooltip("1. kombo aktif vuruş başlangıcında ileri atılım hızı")]
        [SerializeField] private float combo1LungeSpeed = 4.00f;
        [Tooltip("2. kombo aktif vuruş başlangıcında ileri atılım hızı")]
        [SerializeField] private float combo2LungeSpeed = 4.20f;
        [Tooltip("3. kombo aktif vuruş başlangıcında ileri atılım hızı")]
        [SerializeField] private float combo3LungeSpeed = 4.80f;
        [Tooltip("Her kombo adımındaki kontrollü ileri atılım süresi (sn)")]
        [SerializeField] private float comboLungeDuration = 0.18f;
        [Tooltip("İleri atılım sırasında duvar kontrolü için ışın mesafesi")]
        [SerializeField] private float lungeWallCheckDistance = 0.65f;

        [Header("Parry & Riposte Settings")]
        [Tooltip("Düşmanın gelen oyuncu saldırısını savuşturma olasılığı (0-1)")]
        [SerializeField] private float parryChance = 0.35f;
        [Tooltip("Parry denemeleri arasındaki bekleme süresi")]
        [SerializeField] private float parryCooldown = 3.5f;
        [Tooltip("Düşmanın savunma duruşunda kalma süresi")]
        [SerializeField] private float parryStanceDuration = 0.65f;

        [Header("Combat Components")]
        [SerializeField] private Hitbox weaponHitbox;
        [SerializeField] private Hurtbox hurtbox;
        [SerializeField] private EnemyRagdollController ragdollController;
        [SerializeField] private EnemyAttackTrailController trailController;
        [SerializeField] private EnemyLootDropper lootDropper;

        private float currentHealth;
        private bool isAlive = true;
        private Rigidbody rb;
        private HUMAN.Enemies.Common.UnpushableKinematicMotor25D kinematicMotor;
        private float pendingKinematicVx = 0f;
        private float zPositionLock;
        private float knockbackVelocityX = 0f;
        private float parryCooldownTimer = 0f;
        private bool isParryStanceActive = false;
        private RealPlayerCombatAdapter cachedPlayerCombatAdapter;
        private PlayerMovement cachedNewPlayerMovement;
        private CharacterController cachedPlayerController;
        private float lungeVelocityX = 0f;
        private float lungeTimer = 0f;
        private bool provokedByPlayerDamage = false;
        public Vector3 LastHitDirection { get; private set; } = Vector3.left;

        public EnemyStateMachine StateMachine { get; private set; }
        public EnemyIdleState IdleState { get; private set; }
        public EnemyPatrolState PatrolState { get; private set; }
        public EnemyChaseState ChaseState { get; private set; }
        public EnemyAttackState AttackState { get; private set; }
        public EnemyParryState ParryState { get; private set; }
        public EnemyStaggerState StaggerState { get; private set; }
        public EnemyDeathState DeathState { get; private set; }

        public float CurrentHealth => currentHealth;
        public float MaxHealth => maxHealth;
        public bool IsAlive => isAlive;
        public bool IsStaggered => StateMachine != null && StateMachine.CurrentState is EnemyStaggerState;
        public Transform Target => target;
        public float DetectionRadius => detectionRadius;
        public float AttackRadius => attackRadius;
        public float LoseTargetRadius => loseTargetRadius;
        public float ChaseSpeed => chaseSpeed;
        public float PatrolSpeed => patrolSpeed;
        public float TelegraphDuration => combo1Telegraph;
        public float AttackActiveDuration => combo1Active;
        public float AttackRecoveryDuration => combo1Recovery;
        public float StaggerDuration => staggerDuration;
        public int MaxComboHits => maxComboHits;
        public PoiseSystem PoiseSystem => poiseSystem;
        public Transform[] PatrolWaypoints => patrolWaypoints;
        public Hitbox WeaponHitbox => weaponHitbox;
        public EnemyRagdollController RagdollController => ragdollController;
        public EnemyAttackTrailController TrailController => trailController;
        public EnemyLootDropper LootDropper => lootDropper;
        public float StoppingDistance => stoppingDistance;
        public float MinSeparationDistance => minSeparationDistance;
        public float NormalHitKnockback => normalHitKnockback;
        public float HeavyHitKnockback => heavyHitKnockback;
        public float ParryChance => parryChance;
        public float ParryCooldown => parryCooldown;
        public float ParryStanceDuration => parryStanceDuration;
        public bool IsParryStanceActive => isParryStanceActive;
        public float ComboLungeDuration => comboLungeDuration;
        public float Combo3FinisherKnockback => combo3FinisherKnockback;
        public bool IsProvokedByPlayerDamage => provokedByPlayerDamage;
        public void ClearProvokedAggro() => provokedByPlayerDamage = false;
        public void SetParryStanceActive(bool active) => isParryStanceActive = active;

        public void GetComboHitProfile(int step, out float knockbackForce, out float lungeSpeed)
        {
            switch (step)
            {
                case 2:
                    knockbackForce = combo2Knockback;
                    lungeSpeed = combo2LungeSpeed;
                    break;
                case 3:
                    knockbackForce = combo3FinisherKnockback;
                    lungeSpeed = combo3LungeSpeed;
                    break;
                default:
                    knockbackForce = combo1Knockback;
                    lungeSpeed = combo1LungeSpeed;
                    break;
            }
        }

        public event Action<float, float> OnHealthChanged;
        public event Action OnDeath;
        public event Action<bool> OnStaggerStateChanged;
        public event Action<bool> OnAttackActive;
        public event Action<int> OnAttackComboStep;

        public void NotifyAttackActive(bool isActive) => OnAttackActive?.Invoke(isActive);
        public void NotifyAttackComboStep(int step) => OnAttackComboStep?.Invoke(step);
        private void HandleInternalStateChanged(IEnemyState state) => OnStaggerStateChanged?.Invoke(state is EnemyStaggerState);

        public void GetComboTimers(int step, out float telegraph, out float active, out float recovery, out float damage, out float poiseDamage)
        {
            switch (step)
            {
                case 2:
                    telegraph = combo2Telegraph;
                    active = combo2Active;
                    recovery = combo2Recovery;
                    damage = 20f;
                    poiseDamage = 20f;
                    break;
                case 3:
                    telegraph = combo3Telegraph;
                    active = combo3Active;
                    recovery = combo3Recovery;
                    damage = 30f;
                    poiseDamage = 35f;
                    break;
                default:
                    telegraph = combo1Telegraph;
                    active = combo1Active;
                    recovery = combo1Recovery;
                    damage = 15f;
                    poiseDamage = 15f;
                    break;
            }
        }

        public void EnsureInitialized()
        {
            if (StateMachine != null) return;

            currentHealth = maxHealth;
            isAlive = true;
            rb = GetComponent<Rigidbody>();
            kinematicMotor = GetComponent<HUMAN.Enemies.Common.UnpushableKinematicMotor25D>();
            if (kinematicMotor != null) kinematicMotor.EnsureInitialized();
            zPositionLock = transform.position.z;

            if (rb != null)
            {
                rb.constraints = RigidbodyConstraints.FreezePositionZ |
                                 RigidbodyConstraints.FreezeRotationX |
                                 RigidbodyConstraints.FreezeRotationY |
                                 RigidbodyConstraints.FreezeRotationZ;
            }

            if (poiseSystem == null)
            {
                poiseSystem = GetComponent<PoiseSystem>();
            }

            if (poiseSystem != null)
            {
                poiseSystem.EnsureInitialized();
                poiseSystem.OnPoiseBroken -= HandlePoiseBroken;
                poiseSystem.OnPoiseBroken += HandlePoiseBroken;
            }

            if (ragdollController == null)
            {
                ragdollController = GetComponent<EnemyRagdollController>();
            }

            if (trailController == null)
            {
                trailController = GetComponent<EnemyAttackTrailController>();
            }
            if (trailController != null)
            {
                trailController.EnsureInitialized();
            }

            if (lootDropper == null)
            {
                lootDropper = GetComponent<EnemyLootDropper>();
            }
            if (lootDropper != null)
            {
                lootDropper.EnsureInitialized();
            }

            StateMachine = new EnemyStateMachine();
            StateMachine.OnStateChanged += HandleInternalStateChanged;
            IdleState = new EnemyIdleState(this, StateMachine);
            PatrolState = new EnemyPatrolState(this, StateMachine);
            ChaseState = new EnemyChaseState(this, StateMachine);
            AttackState = new EnemyAttackState(this, StateMachine);
            ParryState = new EnemyParryState(this, StateMachine, parryStanceDuration);
            StaggerState = new EnemyStaggerState(this, StateMachine);
            DeathState = new EnemyDeathState(this, StateMachine);

            StateMachine.ChangeState(patrolWaypoints != null && patrolWaypoints.Length > 0 ? PatrolState : IdleState);
        }

        private void Awake()
        {
            EnsureInitialized();
        }

        private void OnEnable()
        {
            if (poiseSystem == null)
            {
                poiseSystem = GetComponent<PoiseSystem>();
            }

            if (poiseSystem != null)
            {
                poiseSystem.EnsureInitialized();
                poiseSystem.OnPoiseBroken -= HandlePoiseBroken;
                poiseSystem.OnPoiseBroken += HandlePoiseBroken;
            }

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

            if (target == null || !target.gameObject.activeInHierarchy)
            {
                GameObject player = GameObject.FindGameObjectWithTag("Player");
                if (player != null) target = player.transform;
            }

            StateMachine.ChangeState(patrolWaypoints != null && patrolWaypoints.Length > 0 ? PatrolState : IdleState);
        }

        private void Update()
        {
            if (!isAlive) return;
            if (StateMachine == null) EnsureInitialized();

            if (parryCooldownTimer > 0f)
            {
                parryCooldownTimer -= Time.deltaTime;
            }

            CheckPlayerAttackForParry();
            UpdateKnockback(Time.deltaTime);
            ResolveAntiOverlap(Time.deltaTime);
            StateMachine?.Tick(Time.deltaTime);
            LockZPosition();
        }

        private void CheckPlayerAttackForParry()
        {
            if (!isAlive || parryCooldownTimer > 0f || isParryStanceActive) return;

            if (StateMachine == null || StateMachine.CurrentState is EnemyStaggerState || StateMachine.CurrentState is EnemyDeathState)
            {
                return;
            }

            if (target == null) return;

            float dist = GetHorizontalDistanceToTarget();
            if (dist > attackRadius + 0.6f) return;

            if (cachedPlayerCombatAdapter == null)
            {
                cachedPlayerCombatAdapter = target.GetComponent<RealPlayerCombatAdapter>();
                if (cachedPlayerCombatAdapter == null)
                {
                    cachedPlayerCombatAdapter = target.GetComponentInParent<RealPlayerCombatAdapter>();
                }
            }

            bool playerIsAttacking = cachedPlayerCombatAdapter != null && cachedPlayerCombatAdapter.IsAttacking;

            if (playerIsAttacking)
            {
                parryCooldownTimer = parryCooldown;

                if (UnityEngine.Random.value <= parryChance)
                {
                    StateMachine.ChangeState(ParryState);
                }
            }
        }

        public void ShowParryStanceVisual(float duration)
        {
            if (CombatFeedbackController.HasInstance)
            {
                CombatFeedbackController.Instance.TriggerParryStanceGlow(gameObject, duration);
            }
        }

        private void FixedUpdate()
        {
            if (!isAlive) return;
            if (StateMachine == null) EnsureInitialized();
            StateMachine?.FixedTick(Time.fixedDeltaTime);
            UpdateAttackLunge(Time.fixedDeltaTime);
            if (kinematicMotor != null)
            {
                kinematicMotor.MoveHorizontal(pendingKinematicVx, Time.fixedDeltaTime);
                pendingKinematicVx = 0f;
            }
            LockZPosition();
        }

        private void LockZPosition()
        {
            Vector3 pos = transform.position;
            if (Mathf.Abs(pos.z - zPositionLock) > 0.001f)
            {
                pos.z = zPositionLock;
                transform.position = pos;
            }
        }

        #region 2.5D MOVEMENT & DISTANCE HELPERS

        public bool CanAcquireTarget()
        {
            return HUMAN.Enemies.Common.EnemyDetectionHelper.CanAcquireTarget(
                transform,
                target,
                detectionRadius,
                maxVerticalDetectionDiff,
                requireVisibleInCamera,
                cameraViewportMargin,
                requireLineOfSight,
                1.0f);
        }

        public float GetDistanceToTarget()
        {
            if (target == null) return float.MaxValue;
            Vector2 myPos2D = new Vector2(transform.position.x, transform.position.y);
            Vector2 targetPos2D = new Vector2(target.position.x, target.position.y);
            return Vector2.Distance(myPos2D, targetPos2D);
        }

        public float GetHorizontalDistanceToTarget()
        {
            if (target == null) return float.MaxValue;
            return Mathf.Abs(target.position.x - transform.position.x);
        }

        public bool IsTargetInFront()
        {
            if (target == null) return false;
            float deltaX = target.position.x - transform.position.x;
            float facingX = transform.forward.x >= 0f ? 1f : -1f;
            return (deltaX * facingX) >= -0.25f;
        }

        public bool IsTargetActivelyEscaping()
        {
            if (target == null) return false;

            if (cachedNewPlayerMovement == null)
            {
                cachedNewPlayerMovement = target.GetComponent<PlayerMovement>() ?? target.GetComponentInParent<PlayerMovement>();
            }
            if (cachedPlayerController == null)
            {
                cachedPlayerController = target.GetComponent<CharacterController>() ?? target.GetComponentInParent<CharacterController>();
            }

            float deltaX = target.position.x - transform.position.x;
            if (Mathf.Abs(deltaX) < 0.05f) return false;
            float awayDir = Mathf.Sign(deltaX);

            if (cachedPlayerController != null)
            {
                float awayVel = cachedPlayerController.velocity.x * awayDir;
                if (cachedNewPlayerMovement != null && cachedNewPlayerMovement.isSprinting && awayVel > 2.0f)
                {
                    return true;
                }
                if (awayVel > 6.5f)
                {
                    return true;
                }
            }

            return false;
        }

        public void StartAttackLunge(float forwardSpeed, float duration)
        {
            if (!isAlive || forwardSpeed <= 0.01f || duration <= 0.001f) return;
            float facingX = transform.forward.x >= 0f ? 1f : -1f;
            lungeVelocityX = facingX * forwardSpeed;
            lungeTimer = duration;
        }

        public void StopAttackLunge()
        {
            lungeTimer = 0f;
            lungeVelocityX = 0f;
            if (rb != null && !rb.isKinematic && Mathf.Abs(knockbackVelocityX) <= 0.05f)
            {
                rb.linearVelocity = new Vector3(0f, rb.linearVelocity.y, 0f);
            }
        }

        private void UpdateAttackLunge(float deltaTime)
        {
            if (lungeTimer <= 0f || Mathf.Abs(lungeVelocityX) <= 0.02f) return;

            if (Mathf.Abs(knockbackVelocityX) > 0.15f || (ragdollController != null && ragdollController.IsRagdollActive))
            {
                StopAttackLunge();
                return;
            }

            float lungeDir = Mathf.Sign(lungeVelocityX);

            if (target != null)
            {
                float deltaToTargetX = target.position.x - transform.position.x;
                if (deltaToTargetX * lungeDir > 0f && Mathf.Abs(deltaToTargetX) <= minSeparationDistance * 0.95f)
                {
                    StopAttackLunge();
                    return;
                }
            }

            Vector3 wallOrigin = transform.position + Vector3.up * 0.9f;
            RaycastHit[] wallHits = Physics.RaycastAll(wallOrigin, new Vector3(lungeDir, 0f, 0f), lungeWallCheckDistance, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < wallHits.Length; i++)
            {
                Transform hitRoot = wallHits[i].transform.root;
                if (hitRoot == transform.root) continue;
                if (target != null && hitRoot == target.root) continue;
                StopAttackLunge();
                return;
            }

            Vector3 groundCheckOrigin = transform.position + new Vector3(lungeDir * 0.55f, 0.5f, 0f);
            if (!Physics.Raycast(groundCheckOrigin, Vector3.down, 1.8f, ~0, QueryTriggerInteraction.Ignore))
            {
                StopAttackLunge();
                return;
            }

            if (kinematicMotor != null)
            {
                pendingKinematicVx = lungeVelocityX;
            }
            else if (rb != null && !rb.isKinematic && Application.isPlaying)
            {
                rb.linearVelocity = new Vector3(lungeVelocityX, rb.linearVelocity.y, 0f);
            }
            else
            {
                float newX = transform.position.x + lungeVelocityX * deltaTime;
                transform.position = new Vector3(newX, transform.position.y, zPositionLock);
            }

            lungeTimer -= deltaTime;
            if (lungeTimer <= 0f)
            {
                StopAttackLunge();
            }
        }

        public void MoveTowards(Vector3 destination, float speed)
        {

            if (Mathf.Abs(knockbackVelocityX) > 0.15f) return;

            if (target != null && Mathf.Abs(destination.x - target.position.x) < 0.2f)
            {
                float distToTarget = Mathf.Abs(target.position.x - transform.position.x);
                if (distToTarget <= minSeparationDistance)
                {
                    StopMovement();
                    return;
                }
            }

            float deltaX = destination.x - transform.position.x;

            if (Mathf.Abs(deltaX) > 0.05f)
            {

                float targetAngle = deltaX > 0 ? 90f : -90f;
                transform.rotation = Quaternion.Euler(0f, targetAngle, 0f);

                float moveDir = deltaX > 0 ? 1f : -1f;

                if (kinematicMotor != null)
                {
                    pendingKinematicVx = moveDir * speed;
                }
                else if (rb != null && !rb.isKinematic)
                {
                    Vector3 moveVelocity = new Vector3(moveDir * speed, rb.linearVelocity.y, 0f);
                    rb.linearVelocity = moveVelocity;
                }
                else
                {
                    float newX = Mathf.MoveTowards(transform.position.x, destination.x, speed * Time.deltaTime);
                    transform.position = new Vector3(newX, transform.position.y, zPositionLock);
                }
            }
            else
            {
                StopMovement();
            }

            LockZPosition();
        }

        public void StopMovement()
        {
            pendingKinematicVx = 0f;
            if (rb != null && !rb.isKinematic)
            {
                float xVel = Mathf.Abs(knockbackVelocityX) > 0.05f ? rb.linearVelocity.x : 0f;
                rb.linearVelocity = new Vector3(xVel, rb.linearVelocity.y, 0f);
            }
        }

        public void LookAtTarget()
        {
            if (target == null) return;
            float deltaX = target.position.x - transform.position.x;
            if (Mathf.Abs(deltaX) > 0.05f)
            {
                float targetAngle = deltaX > 0 ? 90f : -90f;
                transform.rotation = Quaternion.Euler(0f, targetAngle, 0f);
            }
        }
        #endregion

        #region COMBAT & DAMAGE
        public bool DisablePhysicalKnockback => disablePhysicalKnockback;

        public void ApplyKnockback(float directionX, float force)
        {
            if (disablePhysicalKnockback)
            {
                knockbackVelocityX = 0f;
                return;
            }
            if (!isAlive || (ragdollController != null && ragdollController.IsRagdollActive)) return;

            float dir = Mathf.Abs(directionX) > 0.01f ? Mathf.Sign(directionX) : (transform.eulerAngles.y > 0 ? -1f : 1f);
            knockbackVelocityX = dir * force;
        }

        private void UpdateKnockback(float deltaTime)
        {
            if (Mathf.Abs(knockbackVelocityX) > 0.02f)
            {
                if (rb != null && !rb.isKinematic && Application.isPlaying)
                {
                    Vector3 vel = rb.linearVelocity;
                    vel.x = knockbackVelocityX;
                    rb.linearVelocity = vel;
                }
                else
                {
                    float newX = transform.position.x + knockbackVelocityX * deltaTime;
                    transform.position = new Vector3(newX, transform.position.y, zPositionLock);
                }

                knockbackVelocityX = Mathf.Lerp(knockbackVelocityX, 0f, knockbackDecay * deltaTime);
                if (Mathf.Abs(knockbackVelocityX) < 0.04f) knockbackVelocityX = 0f;
            }
        }

        private void ResolveAntiOverlap(float deltaTime)
        {
            if (disablePhysicalKnockback) return;
            if (target == null || !isAlive || lungeTimer > 0f || (ragdollController != null && ragdollController.IsRagdollActive)) return;

            float deltaX = transform.position.x - target.position.x;
            float absDeltaX = Mathf.Abs(deltaX);

            if (absDeltaX < minSeparationDistance)
            {
                float pushDir = absDeltaX > 0.02f ? Mathf.Sign(deltaX) : (transform.eulerAngles.y > 0 ? 1f : -1f);
                float overlap = minSeparationDistance - absDeltaX;
                float pushSpeed = antiOverlapPushForce * (1f + overlap);

                if (rb != null && !rb.isKinematic && Application.isPlaying)
                {
                    Vector3 vel = rb.linearVelocity;
                    vel.x = pushDir * pushSpeed;
                    rb.linearVelocity = vel;
                }
                else
                {
                    float newX = transform.position.x + pushDir * pushSpeed * deltaTime;
                    transform.position = new Vector3(newX, transform.position.y, zPositionLock);
                }
            }
        }

        public void TakeDamage(DamageData damage)
        {
            if (!isAlive) return;

            if (isParryStanceActive)
            {
                HandleSuccessfulParry(damage);
                return;
            }

            if (damage.HitDirection != Vector3.zero)
            {
                LastHitDirection = damage.HitDirection;
            }

            float pushDir;
            if (damage.Instigator != null)
            {
                float deltaX = transform.position.x - damage.Instigator.transform.position.x;
                pushDir = Mathf.Abs(deltaX) > 0.01f ? Mathf.Sign(deltaX) : (transform.eulerAngles.y > 0 ? -1f : 1f);
            }
            else if (target != null)
            {
                float deltaX = transform.position.x - target.position.x;
                pushDir = Mathf.Abs(deltaX) > 0.01f ? Mathf.Sign(deltaX) : (transform.eulerAngles.y > 0 ? -1f : 1f);
            }
            else if (damage.HitDirection.x != 0f)
            {
                pushDir = Mathf.Sign(damage.HitDirection.x);
            }
            else
            {
                pushDir = transform.eulerAngles.y > 0 ? -1f : 1f;
            }

            bool isHeavyHit = damage.Amount >= 35f || damage.PoiseDamage >= 30f;
            float force = isHeavyHit ? heavyHitKnockback : normalHitKnockback;
            ApplyKnockback(pushDir, force);

            HUMAN.Midas.MidasVisualRecoilController visualRecoil = GetComponent<HUMAN.Midas.MidasVisualRecoilController>();
            if (visualRecoil != null)
            {
                Vector3 recoilDir = damage.HitDirection != Vector3.zero
                    ? new Vector3(damage.HitDirection.x, damage.HitDirection.y, 0f)
                    : new Vector3(pushDir, 0f, 0f);
                visualRecoil.TriggerRecoil(recoilDir);
            }

            currentHealth = Mathf.Max(0f, currentHealth - damage.Amount);
            OnHealthChanged?.Invoke(currentHealth, maxHealth);

            if (currentHealth <= 0f)
            {
                Die();
            }
            else
            {
                bool isPlayerHit = damage.Instigator == null
                    || damage.Instigator.transform.root.CompareTag("Player")
                    || (target != null && damage.Instigator.transform.root == target.root);
                if (isPlayerHit)
                {
                    if (target == null || !target.gameObject.activeInHierarchy)
                    {
                        GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
                        if (playerObj != null) target = playerObj.transform;
                    }
                    provokedByPlayerDamage = true;
                }
                if (StateMachine != null && (StateMachine.CurrentState == IdleState || StateMachine.CurrentState == PatrolState))
                {
                    StateMachine.ChangeState(ChaseState);
                }
            }
        }

        private void HandleSuccessfulParry(DamageData damage)
        {
            isParryStanceActive = false;

            Vector3 sparkPos = damage.HitPoint != Vector3.zero
                ? damage.HitPoint
                : (transform.position + Vector3.up * 1.2f);

            if (CombatFeedbackController.HasInstance)
            {
                CombatFeedbackController.Instance.TriggerParryFeedback(sparkPos);
            }

            if (damage.Instigator != null)
            {
                float knockbackDir = Mathf.Sign(damage.Instigator.transform.position.x - transform.position.x);

                var realAdapter = damage.Instigator.GetComponent<RealPlayerCombatAdapter>();
                if (realAdapter == null) realAdapter = damage.Instigator.GetComponentInParent<RealPlayerCombatAdapter>();

                if (realAdapter != null)
                {
                    realAdapter.InterruptAttack();
                    realAdapter.ApplyKnockback(knockbackDir, 5.5f);
                    realAdapter.TriggerParriedSlowMotion(0.25f, 0.40f);
                }
            }

            Debug.Log("<color=orange><b>[EnemyBrain] DÜŞMAN PARRY YAPTI! Oyuncunun saldırısı savuşturuldu, Karşı Saldırı (Riposte) başlatılıyor!</b></color>");

            AttackState.TriggerRiposte();
        }

        public void TakePoiseDamage(float poiseDamage)
        {
            if (isParryStanceActive) return;

            if (poiseSystem != null)
            {
                poiseSystem.TakePoiseDamage(poiseDamage);
            }
        }

        private void HandlePoiseBroken()
        {
            if (!isAlive) return;
            float pushDir = LastHitDirection.x != 0f
                ? Mathf.Sign(LastHitDirection.x)
                : (target != null ? Mathf.Sign(transform.position.x - target.position.x) : (transform.eulerAngles.y > 0 ? -1f : 1f));
            ApplyKnockback(pushDir, heavyHitKnockback);

            StateMachine.ChangeState(StaggerState);
        }

        public void TriggerParried()
        {
            if (!isAlive) return;
            float pushDir = target != null ? Mathf.Sign(transform.position.x - target.position.x) : (transform.eulerAngles.y > 0 ? -1f : 1f);
            ApplyKnockback(pushDir, heavyHitKnockback);
            StateMachine.ChangeState(StaggerState);
        }

        private void Die()
        {
            if (!isAlive) return;
            isAlive = false;

            var cc = GetComponent<CharacterController>();
            if (cc != null) cc.enabled = false;

            var rootCols = GetComponents<Collider>();
            for (int i = 0; i < rootCols.Length; i++)
            {
                if (rootCols[i] != null) rootCols[i].enabled = false;
            }

            if (weaponHitbox != null)
            {
                weaponHitbox.DeactivateHitbox();
                weaponHitbox.enabled = false;
            }

            if (hurtbox != null)
            {
                hurtbox.enabled = false;
                hurtbox.gameObject.SetActive(false);
            }

            StopMovement();
            OnDeath?.Invoke();
            if (lootDropper != null && !lootDropper.HasDropped)
            {
                lootDropper.DropLoot();
            }
            StateMachine.ChangeState(DeathState);
        }
        #endregion

        public void SetTarget(Transform newTarget) => target = newTarget;

#if UNITY_EDITOR
        private void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireSphere(transform.position, detectionRadius);

            Gizmos.color = Color.red;
            Gizmos.DrawWireSphere(transform.position, attackRadius);

            Gizmos.color = Color.gray;
            Gizmos.DrawWireSphere(transform.position, loseTargetRadius);
        }
#endif
    }
}
