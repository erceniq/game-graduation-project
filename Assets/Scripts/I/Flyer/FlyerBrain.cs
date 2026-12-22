using System;
using UnityEngine;
using UnityEngine.InputSystem;
using HUMAN.Core;
using HUMAN.Combat;
using HUMAN.Enemy;
using HUMAN.Flyer.StateMachine;

namespace HUMAN.Flyer
{
    [SelectionBase]
    public class FlyerBrain : MonoBehaviour, IDamageable, IPoiseDamageable, IEnemyStatusProvider, IParryReactable
    {
        [Header("Health & Poise")]
        [SerializeField] private float maxHealth = 90f;
        [SerializeField] private PoiseSystem poiseSystem;

        [Header("Armor & Weakpoint")]
        [SerializeField] private float armorDamageMultiplier = 0.25f;
        [SerializeField] private float coreDamageMultiplier = 2.0f;

        [Header("Perception & Orbit")]
        [SerializeField] private Transform target;
        [SerializeField] private float detectionRadius = 22f;
        [SerializeField] private float orbitRadiusX = 4.9f;
        [SerializeField] private float orbitHeightOffset = 3.2f;
        [SerializeField] private float evadeThreatRadius = 4.2f;

        [Header("Combat Timers")]
        [SerializeField] private float attackCooldown = 1.35f;
        [SerializeField] private float attackCooldownMax = 1.75f;
        [SerializeField] private float evadeCooldown = 1.25f;
        [SerializeField] private float chargeTelegraphDuration = 0.52f;
        [SerializeField] private int burstCount = 3;
        [SerializeField] private float burstInterval = 0.12f;
        [SerializeField] private float hazardShotChance = 0.48f;
        [SerializeField] private float recoveryExposedDuration = 0.55f;
        [SerializeField] private float airborneWobbleDuration = 0.65f;
        [SerializeField] private float groundedStaggerDuration = 3.0f;

        [Header("Close-Range Shock & Ram")]
        [SerializeField] private float closeAttackRange = 3.8f;
        [SerializeField] private float closeAttackCooldown = 2.4f;
        [SerializeField] private float closeTelegraphDuration = 0.26f;
        [SerializeField] private float closeLungeDuration = 0.26f;
        [SerializeField] private float closeRamSpeed = 19.5f;
        [SerializeField] private float closeShockDamage = 18f;
        [SerializeField] private float closeShockHitRadius = 1.45f;

        [Header("Death Explosion")]
        [SerializeField] private float deathExplosionDelay = 1.75f;
        [SerializeField] private float deathExplosionRadius = 3.2f;
        [SerializeField] private float deathExplosionDamage = 25f;
        [SerializeField] private float deathExplosionKnockback = 6.0f;

        [Header("Components")]
        [SerializeField] private FlyerMotor25D motor;
        [SerializeField] private FlyerArmorCoreController armorCore;
        [SerializeField] private FlyerProceduralVisuals visuals;
        [SerializeField] private FlyerWeaponSystem weaponSystem;
        [SerializeField] private EnemyLootDropper lootDropper;

        private float currentHealth;
        private bool isAlive = true;
        private bool isInitialized = false;
        private float zPositionLock = 0f;
        private float attackCooldownTimer = 0f;
        private float closeAttackCooldownTimer = 0f;
        private float evadeCooldownTimer = 0f;
        private PlayerInputHandler cachedPlayerInput;
        private int attackCounter = 0;
        private int evadePatternIndex = 0;
        private readonly System.Collections.Generic.HashSet<int> hitProjectileIds = new System.Collections.Generic.HashSet<int>();

        public FlyerStateMachine StateMachine { get; private set; }
        public FlyerHoverOrbitState HoverOrbitState { get; private set; }
        public FlyerEvadeDashState EvadeDashState { get; private set; }
        public FlyerChargeAttackState ChargeAttackState { get; private set; }
        public FlyerCloseAttackState CloseAttackState { get; private set; }
        public FlyerRecoveryState RecoveryState { get; private set; }
        public FlyerAerialStaggerState AerialStaggerState { get; private set; }
        public FlyerGroundedState GroundedState { get; private set; }
        public FlyerDeathState DeathState { get; private set; }

        public float CurrentHealth => currentHealth;
        public float MaxHealth => maxHealth;
        public bool IsAlive => isAlive;
        public bool IsStaggered => StateMachine != null && StateMachine.CurrentState is FlyerAerialStaggerState;
        public Transform Target => target;
        public PoiseSystem PoiseSystem => poiseSystem;
        public FlyerMotor25D Motor => motor;
        public FlyerArmorCoreController ArmorCore => armorCore;
        public FlyerProceduralVisuals Visuals => visuals;
        public FlyerWeaponSystem WeaponSystem => weaponSystem;
        public float ZPositionLock => zPositionLock;
        public float DetectionRadius => detectionRadius;
        public float OrbitRadiusX => orbitRadiusX;
        public float OrbitHeightOffset => orbitHeightOffset;
        public float ArmorDamageMultiplier => armorDamageMultiplier;
        public float CoreDamageMultiplier => coreDamageMultiplier;
        public float ChargeTelegraphDuration => chargeTelegraphDuration;
        public int BurstCount => burstCount;
        public float BurstInterval => burstInterval;
        public float RecoveryExposedDuration => recoveryExposedDuration;
        public float AirborneWobbleDuration => airborneWobbleDuration;
        public float GroundedStaggerDuration => groundedStaggerDuration;
        public float DeathExplosionDelay => deathExplosionDelay;
        public float DeathExplosionRadius => deathExplosionRadius;
        public float DeathExplosionDamage => deathExplosionDamage;
        public float DeathExplosionKnockback => deathExplosionKnockback;
        public float CloseAttackRange => closeAttackRange;
        public float CloseTelegraphDuration => closeTelegraphDuration;
        public float CloseLungeDuration => closeLungeDuration;
        public float CloseRamSpeed => closeRamSpeed;
        public float CloseShockDamage => closeShockDamage;
        public float CloseShockHitRadius => closeShockHitRadius;
        public float AttackCooldown => attackCooldown;
        public bool IsAttackReady => attackCooldownTimer <= 0f;
        public bool IsCloseAttackReady => closeAttackCooldownTimer <= 0f;
        public bool IsEvadeReady => evadeCooldownTimer <= 0f;

        public event Action<float, float> OnHealthChanged;
        public event Action OnDeath;
        public event Action<bool> OnStaggerStateChanged;

        public void EnsureInitialized()
        {
            if (isInitialized) return;
            isInitialized = true;

            currentHealth = maxHealth;
            isAlive = true;
            zPositionLock = 0f;

            Vector3 p = transform.position;
            p.z = zPositionLock;
            transform.position = p;

            if (poiseSystem == null) poiseSystem = GetComponent<PoiseSystem>();
            if (motor == null) motor = GetComponent<FlyerMotor25D>();
            if (armorCore == null) armorCore = GetComponent<FlyerArmorCoreController>();
            if (visuals == null) visuals = GetComponent<FlyerProceduralVisuals>();
            if (weaponSystem == null) weaponSystem = GetComponent<FlyerWeaponSystem>();
            if (lootDropper == null) lootDropper = GetComponent<EnemyLootDropper>();

            if (poiseSystem != null)
            {
                poiseSystem.EnsureInitialized();
                poiseSystem.OnPoiseBroken -= HandlePoiseBroken;
                poiseSystem.OnPoiseBroken += HandlePoiseBroken;
            }
            if (motor != null) motor.EnsureInitialized(zPositionLock);
            if (armorCore != null) armorCore.EnsureInitialized();
            if (visuals != null) visuals.EnsureInitialized();
            if (weaponSystem != null) weaponSystem.EnsureInitialized(this);
            if (lootDropper != null) lootDropper.EnsureInitialized();

            FlyerProjectileBridge rootBridge = GetComponent<FlyerProjectileBridge>();
            if (rootBridge == null) rootBridge = gameObject.AddComponent<FlyerProjectileBridge>();
            rootBridge.Configure(false, 18f, 16f);

            StateMachine = new FlyerStateMachine();
            StateMachine.OnStateChanged += HandleStateChanged;
            HoverOrbitState = new FlyerHoverOrbitState(this, StateMachine);
            EvadeDashState = new FlyerEvadeDashState(this, StateMachine);
            ChargeAttackState = new FlyerChargeAttackState(this, StateMachine);
            CloseAttackState = new FlyerCloseAttackState(this, StateMachine);
            RecoveryState = new FlyerRecoveryState(this, StateMachine);
            AerialStaggerState = new FlyerAerialStaggerState(this, StateMachine);
            GroundedState = new FlyerGroundedState(this, StateMachine);
            DeathState = new FlyerDeathState(this, StateMachine);

            attackCooldownTimer = UnityEngine.Random.Range(0.45f, 0.85f);
            closeAttackCooldownTimer = 0f;
            evadeCooldownTimer = 0.5f;
        }

        private void Awake()
        {
            EnsureInitialized();
        }

        private void OnEnable()
        {
            EnsureInitialized();
            if (FlyerSquadCoordinator.Instance != null)
            {
                FlyerSquadCoordinator.Instance.Register(this);
            }
            if (poiseSystem != null)
            {
                poiseSystem.OnPoiseBroken -= HandlePoiseBroken;
                poiseSystem.OnPoiseBroken += HandlePoiseBroken;
            }
        }

        private void OnDisable()
        {
            if (FlyerSquadCoordinator.HasInstance)
            {
                FlyerSquadCoordinator.Instance.Unregister(this);
            }
            if (poiseSystem != null)
            {
                poiseSystem.OnPoiseBroken -= HandlePoiseBroken;
            }
        }

        private void Start()
        {
            EnsureInitialized();
            ResolveTarget();
            StateMachine.ChangeState(HoverOrbitState);
        }

        private void Update()
        {
            if (StateMachine == null) EnsureInitialized();

            if (!isAlive)
            {
                StateMachine?.Tick(Time.deltaTime);
                return;
            }

            if (target == null || !target.gameObject.activeInHierarchy)
            {
                ResolveTarget();
            }

            if (attackCooldownTimer > 0f) attackCooldownTimer -= Time.deltaTime;
            if (closeAttackCooldownTimer > 0f) closeAttackCooldownTimer -= Time.deltaTime;
            if (evadeCooldownTimer > 0f) evadeCooldownTimer -= Time.deltaTime;

            StateMachine?.Tick(Time.deltaTime);
            if (motor != null) motor.LockZ();
        }

        private void LateUpdate()
        {
            if (motor != null) motor.LockZ();
        }

        private void FixedUpdate()
        {
            if (StateMachine == null) EnsureInitialized();
            StateMachine?.FixedTick(Time.fixedDeltaTime);
            if (motor != null) motor.LockZ();
        }

        private void ResolveTarget()
        {
            GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
            if (playerObj != null)
            {
                target = playerObj.transform;
                cachedPlayerInput = playerObj.GetComponent<PlayerInputHandler>();
            }
        }

        public void SetTarget(Transform newTarget)
        {
            target = newTarget;
            cachedPlayerInput = newTarget != null ? newTarget.GetComponent<PlayerInputHandler>() : null;
        }

        public void ResetAttackCooldown(float overrideDuration = -1f)
        {
            if (overrideDuration > 0f)
            {
                attackCooldownTimer = overrideDuration;
                return;
            }
            float minCd = Mathf.Max(0.4f, attackCooldown);
            float maxCd = Mathf.Max(minCd, attackCooldownMax);
            attackCooldownTimer = UnityEngine.Random.Range(minCd, maxCd);
        }

        public void ResetCloseAttackCooldown() => closeAttackCooldownTimer = closeAttackCooldown;
        public void ResetEvadeCooldown() => evadeCooldownTimer = evadeCooldown;

        public bool TryMarkProjectileHit(int projectileInstanceId)
        {
            if (hitProjectileIds.Count > 64) hitProjectileIds.Clear();
            return hitProjectileIds.Add(projectileInstanceId);
        }

        public bool ShouldUseHazardAttack()
        {
            attackCounter++;
            if (attackCounter == 1) return false;
            if (attackCounter % 2 == 0) return true;
            return UnityEngine.Random.value <= hazardShotChance;
        }

        public float GetDistance2DToTarget()
        {
            if (target == null) return float.MaxValue;
            return Vector2.Distance(
                new Vector2(transform.position.x, transform.position.y),
                new Vector2(target.position.x, target.position.y));
        }

        public void FaceTarget()
        {
            if (target == null || motor == null) return;
            motor.FaceHorizontal(target.position.x - transform.position.x);
        }

        public bool DetectPlayerEvadeThreat(out Vector2 evadeDir)
        {
            evadeDir = Vector2.zero;
            if (target == null || !IsEvadeReady) return false;

            float dist = GetDistance2DToTarget();
            if (dist > detectionRadius) return false;

            Vector2 away = new Vector2(transform.position.x - target.position.x, transform.position.y - target.position.y);
            float awayX = Mathf.Abs(away.x) > 0.1f ? Mathf.Sign(away.x) : 1f;

            if (dist <= evadeThreatRadius)
            {
                evadeDir = SelectVariedEvadeVector(awayX, true);
                return true;
            }

            bool playerFiringOrAiming = (cachedPlayerInput != null && cachedPlayerInput.gunShooting)
                || (Mouse.current != null && Mouse.current.rightButton.isPressed);

            if (playerFiringOrAiming && IsPlayerAimingNearMe())
            {
                evadeDir = SelectVariedEvadeVector(awayX, false);
                return true;
            }

            Collider[] nearby = Physics.OverlapSphere(transform.position, 3.6f, ~0, QueryTriggerInteraction.Collide);
            for (int i = 0; i < nearby.Length; i++)
            {
                if (nearby[i] == null || nearby[i].transform.IsChildOf(transform)) continue;
                if (nearby[i].GetComponent<PlasmaBullet>() != null || nearby[i].GetComponentInParent<PlasmaBullet>() != null)
                {
                    evadeDir = SelectVariedEvadeVector(awayX, false);
                    return true;
                }
            }

            return false;
        }

        private Vector2 SelectVariedEvadeVector(float awayX, bool forceRetreat)
        {
            evadePatternIndex = (evadePatternIndex + 1) % 4;
            bool isHigh = target != null && (transform.position.y > target.position.y + 4.8f);

            if (forceRetreat)
            {
                return (evadePatternIndex % 2 == 0)
                    ? new Vector2(awayX * 0.90f, isHigh ? 0.20f : 0.85f).normalized
                    : new Vector2(awayX * 0.65f, 0.95f).normalized;
            }

            switch (evadePatternIndex)
            {
                case 0:
                    return new Vector2(awayX * 0.85f, isHigh ? -0.45f : 0.75f).normalized;
                case 1:
                    return new Vector2(-awayX * 0.70f, isHigh ? -0.35f : 0.85f).normalized;
                case 2:
                    return new Vector2(awayX * 0.95f, 0.35f).normalized;
                default:
                    return new Vector2(awayX * 0.45f, isHigh ? -0.75f : 0.92f).normalized;
            }
        }

        private bool IsPlayerAimingNearMe()
        {
            if (Camera.main == null || Mouse.current == null || target == null) return false;

            Vector2 screenPos = Mouse.current.position.ReadValue();
            Ray ray = Camera.main.ScreenPointToRay(new Vector3(screenPos.x, screenPos.y, 0f));
            Plane plane = new Plane(Vector3.forward, new Vector3(0f, 0f, zPositionLock));
            if (!plane.Raycast(ray, out float enter) || enter <= 0f) return false;

            Vector3 cursorWorld = ray.GetPoint(enter);
            Vector2 playerToCursor = new Vector2(cursorWorld.x - target.position.x, cursorWorld.y - target.position.y);
            Vector2 playerToMe = new Vector2(transform.position.x - target.position.x, transform.position.y - target.position.y);
            if (playerToCursor.sqrMagnitude < 0.1f || playerToMe.sqrMagnitude < 0.1f) return false;

            float dot = Vector2.Dot(playerToCursor.normalized, playerToMe.normalized);
            return dot >= 0.84f;
        }

        public void ReceiveZoneHit(DamageData damage, bool isCoreHit)
        {
            if (!isAlive) return;

            ApplyDamageInternal(damage, isCoreHit);
            if (damage.PoiseDamage > 0f)
            {
                TakePoiseDamage(damage.PoiseDamage);
            }

            if (isAlive && isCoreHit && !IsStaggered)
            {
                TriggerAerialStagger(damage.HitPoint, damage.HitDirection);
            }
        }

        public void HandleParryReflectedImpact(Vector3 hitPoint, Vector3 hitDir, float reflectedDamage)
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

            ApplyDamageInternal(dmg, true);

            if (isAlive)
            {
                if (poiseSystem != null) poiseSystem.TakePoiseDamage(poiseSystem.MaxPoise);
                TriggerAerialStagger(hitPoint, hitDir);
            }
        }

        public void TakeDamage(DamageData damage)
        {
            if (!isAlive) return;
            bool isCore = armorCore != null && armorCore.IsCoreExposed;
            ApplyDamageInternal(damage, isCore);
        }

        private void ApplyDamageInternal(DamageData damage, bool criticalFeedback)
        {
            currentHealth = Mathf.Max(0f, currentHealth - damage.Amount);
            OnHealthChanged?.Invoke(currentHealth, maxHealth);

            if (CombatFeedbackController.HasInstance)
            {
                Vector3 pt = damage.HitPoint != Vector3.zero ? damage.HitPoint : transform.position;
                Vector3 dir = damage.HitDirection != Vector3.zero ? damage.HitDirection : Vector3.right;
                CombatFeedbackController.Instance.TriggerEnemyHitFeedback(gameObject, pt, dir);
                if (criticalFeedback)
                {
                    CombatFeedbackController.Instance.TriggerPoiseBreakFeedback(pt);
                }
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
            TriggerAerialStagger(transform.position, Vector3.down);
        }

        public void TriggerAerialStagger(Vector3 sparkPoint, Vector3 hitDir)
        {
            if (!isAlive) return;
            if (StateMachine.CurrentState is FlyerAerialStaggerState || StateMachine.CurrentState is FlyerGroundedState) return;

            if (FlyerSquadCoordinator.HasInstance)
            {
                FlyerSquadCoordinator.Instance.ReleaseAttackToken(this);
            }

            if (CombatFeedbackController.HasInstance)
            {
                CombatFeedbackController.Instance.TriggerPoiseBreakFeedback(sparkPoint != Vector3.zero ? sparkPoint : transform.position);
            }

            StateMachine.ChangeState(AerialStaggerState);
        }

        private void HandlePoiseBroken()
        {
            if (!isAlive) return;
            TriggerAerialStagger(transform.position, Vector3.down);
        }

        private void HandleStateChanged(IFlyerState newState)
        {
            bool staggered = newState is FlyerAerialStaggerState || newState is FlyerGroundedState;
            OnStaggerStateChanged?.Invoke(staggered);
        }

        private void Die()
        {
            if (!isAlive) return;
            isAlive = false;

            if (FlyerSquadCoordinator.HasInstance)
            {
                FlyerSquadCoordinator.Instance.Unregister(this);
            }

            if (armorCore != null) armorCore.SetAllCombatCollidersEnabled(false);
            if (weaponSystem != null) weaponSystem.SetChargeArcVisual(false, 0f);

            OnDeath?.Invoke();
            if (lootDropper != null && !lootDropper.HasDropped)
            {
                lootDropper.DropLoot();
            }

            StateMachine?.ChangeState(DeathState);
        }
    }
}
