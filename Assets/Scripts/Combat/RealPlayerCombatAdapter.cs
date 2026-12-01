using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif
using HUMAN.Core;
using HUMAN.Enemy;

namespace HUMAN.Combat
{
    /// <summary>
    /// 'character-movement' branch'inden gelen ana karakterin ('real player') kendi scriptlerine
    /// (PlayerMovement, PlayerInputHandler, PlayerEnergy, PlayerGun) HIC DOKUNMADAN,
    /// disaridan eklenen adaptör bileseni.
    /// - IDamageable & IParryable uygular (EnemyBrain, Hitbox, Hurtbox, PoiseSystem ile tam uyum).
    /// - PlayerHUD uzerinde Can (Health), Enerji/Sarjor ve Parry Fist Energy guncellemelerini senkronize eder.
    /// - PlayerGun atislarini (Hitscan: Rifle, Shotgun, Submachine) IDamageable dusmanlara kopruler.
    /// - Sag Tik / K ile Soulslike Parry, J / F ile yakin dovus saldirisi, CharacterController uzerinden
    ///   2.5D Knockback ve parried slow-motion (+ mavi ton efekti) saglar.
    /// </summary>
    public class RealPlayerCombatAdapter : MonoBehaviour, IDamageable, IParryable
    {
        [Header("Health Settings")]
        [SerializeField] private float maxHealth = 100f;

        [Header("Melee Attack Settings (J / F)")]
        [SerializeField] private float meleeDamage = 25f;
        [SerializeField] private float meleePoiseDamage = 25f;
        [SerializeField] private float meleeRange = 1.65f;
        [SerializeField] private float meleeCooldown = 0.45f;
        [SerializeField] private LayerMask attackLayers = ~0;

        [Header("Parry Settings (RMB / K)")]
        [SerializeField] private float parryWindowDuration = 0.35f;
        [SerializeField] private float parryCooldown = 0.55f;

        [Header("2.5D Knockback Settings")]
        [SerializeField] private float hitKnockbackForce = 5.0f;
        [SerializeField] private float parryRecoilForce = 3.0f;
        [SerializeField] private float knockbackDecay = 12.0f;
        [SerializeField] private float zPositionLock = 0f;

        [Header("Gun Hitscan Damage Bridge")]
        [Tooltip("PlayerGun atislari sirasinda dusmana verilecek poise hasari carpani")]
        [SerializeField] private float gunPoiseMultiplier = 0.5f;

        // Cached external references (read-only consumption of character-movement scripts)
        private CharacterController characterController;
        private PlayerInputHandler inputHandler;
        private PlayerEnergy playerEnergy;
        private PlayerGun playerGun;
        private Animator playerAnimator;
        private Transform gunTipTransform;

        // Runtime state
        private float currentHealth;
        private bool isInitialized;
        private bool isParryActive;
        private float parryTimer;
        private float parryCooldownTimer;
        private bool isAttacking;
        private float attackActiveTimer;
        private float attackCooldownTimer;
        private float knockbackVelocityX;
        private float previousEnergy = -1f;
        private int lastHudEnergyInt = -1;
        private int lastHudMaxEnergyInt = -1;
        private Coroutine slowMoCoroutine;

        public bool IsAlive
        {
            get
            {
                if (!isInitialized) EnsureInitialized();
                return currentHealth > 0f;
            }
        }

        public float CurrentHealth
        {
            get
            {
                if (!isInitialized) EnsureInitialized();
                return currentHealth;
            }
        }

        public float MaxHealth => maxHealth;
        public bool IsParryActive => isParryActive;
        public bool IsAttacking => isAttacking;

        public event Action<float, float> OnHealthChanged;

        public float FacingDirection
        {
            get
            {
                float y = transform.eulerAngles.y;
                return (y > 10f && y < 170f) ? 1f : -1f;
            }
        }

        public void EnsureInitialized()
        {
            if (isInitialized) return;
            isInitialized = true;

            currentHealth = maxHealth;
            zPositionLock = transform.position.z;

            characterController = GetComponent<CharacterController>();
            inputHandler = GetComponent<PlayerInputHandler>();
            playerEnergy = GetComponent<PlayerEnergy>();
            playerGun = GetComponent<PlayerGun>();
            if (playerGun == null) playerGun = GetComponentInChildren<PlayerGun>();
            playerAnimator = GetComponentInChildren<Animator>();

            // GunTip transformunu bul (PlayerGun'in private gunTip alanina dokunmadan hiyerarsiden)
            Transform[] allChildren = GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < allChildren.Length; i++)
            {
                if (allChildren[i].name.Equals("GunTip", StringComparison.OrdinalIgnoreCase))
                {
                    gunTipTransform = allChildren[i];
                    break;
                }
            }

            if (!gameObject.CompareTag("Player"))
            {
                try { gameObject.tag = "Player"; } catch { }
            }

            if (playerEnergy != null)
            {
                previousEnergy = playerEnergy.currentEnergy;
            }
        }

        private void Awake()
        {
            EnsureInitialized();
        }

        private void Start()
        {
            EnsureInitialized();
            if (PlayerHUD.HasInstance)
            {
                PlayerHUD.Instance.SetMaxHealth(maxHealth);
                PlayerHUD.Instance.SetHealth(currentHealth, true);
            }
            SyncEnergyToHUD();
        }

        private void Update()
        {
            if (Time.timeScale <= 0f) return;

            UpdateTimers(Time.deltaTime);
            HandleCombatInput();
            MonitorGunHitscanBridge();
            ApplyKnockbackMovement(Time.deltaTime);
            SyncEnergyToHUD();
            LockZPlane();
        }

        private void UpdateTimers(float dt)
        {
            if (isParryActive)
            {
                parryTimer -= dt;
                if (parryTimer <= 0f)
                {
                    isParryActive = false;
                }
            }

            if (parryCooldownTimer > 0f)
            {
                parryCooldownTimer -= dt;
            }

            if (isAttacking)
            {
                attackActiveTimer -= dt;
                if (attackActiveTimer <= 0f)
                {
                    isAttacking = false;
                }
            }

            if (attackCooldownTimer > 0f)
            {
                attackCooldownTimer -= dt;
            }
        }

        private void HandleCombatInput()
        {
            if (inputHandler != null && !inputHandler.isInputEnabled) return;

            bool parryPressed = false;
            bool meleePressed = false;

#if ENABLE_INPUT_SYSTEM
            if (Mouse.current != null && Mouse.current.rightButton.wasPressedThisFrame)
            {
                parryPressed = true;
            }
            if (Keyboard.current != null)
            {
                if (Keyboard.current.kKey.wasPressedThisFrame) parryPressed = true;
                if (Keyboard.current.jKey.wasPressedThisFrame || Keyboard.current.fKey.wasPressedThisFrame) meleePressed = true;
            }
#else
            if (Input.GetMouseButtonDown(1) || Input.GetKeyDown(KeyCode.K)) parryPressed = true;
            if (Input.GetKeyDown(KeyCode.J) || Input.GetKeyDown(KeyCode.F)) meleePressed = true;
#endif

            if (parryPressed && !isParryActive && parryCooldownTimer <= 0f && !isAttacking)
            {
                ActivateParry();
            }

            if (meleePressed && !isParryActive && attackCooldownTimer <= 0f)
            {
                PerformMeleeAttack();
            }
        }

        private void ActivateParry()
        {
            isParryActive = true;
            parryTimer = parryWindowDuration;
            parryCooldownTimer = parryCooldown;

            if (CombatFeedbackController.HasInstance)
            {
                CombatFeedbackController.Instance.TriggerParryStanceGlow(gameObject, parryWindowDuration);
            }
        }

        private void PerformMeleeAttack()
        {
            isAttacking = true;
            attackActiveTimer = 0.25f;
            attackCooldownTimer = meleeCooldown;

            float dir = FacingDirection;
            Vector3 attackCenter = transform.position + new Vector3(dir * 1.15f, 0.2f, 0f);
            attackCenter.z = zPositionLock;

            Collider[] hits = Physics.OverlapSphere(attackCenter, meleeRange, attackLayers);
            HashSet<GameObject> damagedRoots = new HashSet<GameObject>();

            for (int i = 0; i < hits.Length; i++)
            {
                Collider hit = hits[i];
                if (hit.transform.IsChildOf(transform)) continue;

                IDamageable damageable = hit.GetComponent<IDamageable>();
                if (damageable == null) damageable = hit.GetComponentInParent<IDamageable>();

                if (damageable != null)
                {
                    GameObject rootObj = hit.transform.root.gameObject;
                    if (damagedRoots.Contains(rootObj)) continue;
                    damagedRoots.Add(rootObj);

                    Vector3 contactPoint = hit.ClosestPoint(attackCenter);
                    if (contactPoint == Vector3.zero || float.IsNaN(contactPoint.x)) contactPoint = attackCenter;

                    DamageData dmg = new DamageData
                    {
                        Amount = meleeDamage,
                        PoiseDamage = meleePoiseDamage,
                        HitPoint = contactPoint,
                        HitDirection = new Vector3(dir, 0f, 0f),
                        Instigator = gameObject,
                        IsParryable = false
                    };

                    EnemyBrain enemyBrain = hit.GetComponentInParent<EnemyBrain>();
                    bool enemyParrying = enemyBrain != null && enemyBrain.IsParryStanceActive;

                    damageable.TakeDamage(dmg);

                    if (!enemyParrying && CombatFeedbackController.HasInstance)
                    {
                        CombatFeedbackController.Instance.TriggerEnemyHitFeedback(rootObj, contactPoint, dmg.HitDirection);
                    }
                }
            }
        }

        /// <summary>
        /// PlayerGun.cs dosyasina dokunmadan hitscan silahlarin (Rifle, Shotgun, Submachine)
        /// ates ettigi kareyi PlayerEnergy dususu uzerinden algilar ve menzildeki IDamageable dusmana hasar uygular.
        /// (Plasma mermileri ise EnemyProjectileBridge uzerinden carpismayla hasar verir.)
        /// </summary>
        private void MonitorGunHitscanBridge()
        {
            if (playerEnergy == null || playerGun == null || playerGun.guns == null) return;

            float current = playerEnergy.currentEnergy;
            if (previousEnergy >= 0f && inputHandler != null && inputHandler.gunShooting)
            {
                float drain = playerGun.guns.gunEnergyDrain;
                if (drain > 0.01f && (previousEnergy - current) >= drain * 0.5f)
                {
                    if (playerGun.guns.gunType != GunType.Plasma)
                    {
                        ApplyHitscanGunDamage(playerGun.guns);
                    }
                }
            }
            previousEnergy = current;
        }

        private void ApplyHitscanGunDamage(Guns activeGun)
        {
            Transform originT = gunTipTransform != null ? gunTipTransform : transform;
            Vector3 origin = originT.position;
            Vector3 baseDir = gunTipTransform != null ? gunTipTransform.forward : new Vector3(FacingDirection, 0f, 0f);
            baseDir.z = 0f;
            if (baseDir.sqrMagnitude < 0.001f) baseDir = new Vector3(FacingDirection, 0f, 0f);
            baseDir.Normalize();

            int pellets = activeGun.gunType == GunType.Shotgun ? Mathf.Max(1, activeGun.gunProjectileNumber) : 1;
            float range = activeGun.gunRange > 0f ? activeGun.gunRange : 25f;

            for (int p = 0; p < pellets; p++)
            {
                float spreadY = pellets > 1 ? UnityEngine.Random.Range(-activeGun.gunSpread, activeGun.gunSpread) : 0f;
                Vector3 dir = (baseDir + new Vector3(0f, spreadY, 0f)).normalized;

                RaycastHit[] hits = Physics.RaycastAll(origin, dir, range, attackLayers);
                if (hits == null || hits.Length == 0) continue;

                Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

                for (int i = 0; i < hits.Length; i++)
                {
                    Collider col = hits[i].collider;
                    if (col == null || col.transform.IsChildOf(transform)) continue;

                    IDamageable damageable = col.GetComponent<IDamageable>();
                    if (damageable == null) damageable = col.GetComponentInParent<IDamageable>();

                    if (damageable != null)
                    {
                        float dist = hits[i].distance;
                        float falloffDenom = activeGun.gunType == GunType.Shotgun ? range : (range * 2f);
                        float finalDamage = Mathf.Max(1f, Mathf.Round(activeGun.gunDamage - (activeGun.gunDamage * (dist / Mathf.Max(1f, falloffDenom)))));
                        float finalPoise = finalDamage * gunPoiseMultiplier;

                        DamageData dmg = new DamageData
                        {
                            Amount = finalDamage,
                            PoiseDamage = finalPoise,
                            HitPoint = hits[i].point,
                            HitDirection = dir,
                            Instigator = gameObject,
                            IsParryable = false
                        };

                        EnemyBrain enemyBrain = col.GetComponentInParent<EnemyBrain>();
                        bool enemyParrying = enemyBrain != null && enemyBrain.IsParryStanceActive;

                        damageable.TakeDamage(dmg);

                        if (!enemyParrying && CombatFeedbackController.HasInstance)
                        {
                            CombatFeedbackController.Instance.TriggerEnemyHitFeedback(col.transform.root.gameObject, hits[i].point, dir);
                        }
                        break;
                    }

                    // Solid ground/wall blocks the shot
                    if (!col.isTrigger) break;
                }
            }
        }

        private void SyncEnergyToHUD()
        {
            if (playerEnergy == null || !PlayerHUD.HasInstance) return;

            int curInt = Mathf.Max(0, Mathf.RoundToInt(playerEnergy.currentEnergy));
            int maxInt = Mathf.Max(1, Mathf.RoundToInt(playerEnergy.maxEnergy));
            if (curInt != PlayerHUD.Instance.CurrentAmmo || maxInt != PlayerHUD.Instance.TotalAmmo)
            {
                lastHudEnergyInt = curInt;
                lastHudMaxEnergyInt = maxInt;
                PlayerHUD.Instance.UpdateMagazine(curInt, maxInt);
            }
        }

        private void ApplyKnockbackMovement(float dt)
        {
            if (Mathf.Abs(knockbackVelocityX) > 0.05f)
            {
                Vector3 move = new Vector3(knockbackVelocityX * dt, 0f, 0f);
                if (characterController != null && characterController.enabled)
                {
                    characterController.Move(move);
                }
                else
                {
                    transform.position += move;
                }

                knockbackVelocityX = Mathf.Lerp(knockbackVelocityX, 0f, knockbackDecay * dt);
                if (Mathf.Abs(knockbackVelocityX) < 0.05f) knockbackVelocityX = 0f;
            }
        }

        private void LockZPlane()
        {
            Vector3 pos = transform.position;
            if (Mathf.Abs(pos.z - zPositionLock) > 0.005f)
            {
                if (characterController != null && characterController.enabled)
                {
                    characterController.Move(new Vector3(0f, 0f, zPositionLock - pos.z));
                }
                else
                {
                    pos.z = zPositionLock;
                    transform.position = pos;
                }
            }
        }

        public void ApplyKnockback(float directionX, float force)
        {
            float dir = Mathf.Abs(directionX) > 0.01f ? Mathf.Sign(directionX) : -FacingDirection;
            knockbackVelocityX = dir * force;
        }

        public void InterruptAttack()
        {
            isAttacking = false;
            attackActiveTimer = 0f;
        }

        public void TriggerParriedSlowMotion(float slowScale = 0.25f, float duration = 0.40f)
        {
            if (slowMoCoroutine != null)
            {
                StopCoroutine(slowMoCoroutine);
            }
            slowMoCoroutine = StartCoroutine(ParriedSlowMoRoutine(slowScale, duration));
        }

        private IEnumerator ParriedSlowMoRoutine(float slowScale, float duration)
        {
            if (playerAnimator != null) playerAnimator.speed = slowScale;
            if (CombatFeedbackController.HasInstance)
            {
                CombatFeedbackController.Instance.SetSlowMotionVisuals(gameObject, true);
            }

            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                yield return null;
            }

            if (playerAnimator != null) playerAnimator.speed = 1f;
            if (CombatFeedbackController.HasInstance)
            {
                CombatFeedbackController.Instance.SetSlowMotionVisuals(gameObject, false);
            }
            slowMoCoroutine = null;
        }

        private void OnDisable()
        {
            if (playerAnimator != null) playerAnimator.speed = 1f;
            if (CombatFeedbackController.HasInstance)
            {
                CombatFeedbackController.Instance.SetSlowMotionVisuals(gameObject, false);
            }
        }

        #region IDamageable & IParryable
        public bool TryParry(DamageData incomingDamage)
        {
            if (isParryActive && incomingDamage.IsParryable)
            {
                Vector3 sparkPos = incomingDamage.HitPoint != Vector3.zero
                    ? incomingDamage.HitPoint
                    : (transform.position + new Vector3(FacingDirection * 0.8f, 0.5f, 0f));

                if (CombatFeedbackController.HasInstance)
                {
                    CombatFeedbackController.Instance.TriggerParryFeedback(sparkPos);
                }

                float recoilDir = (incomingDamage.Instigator != null)
                    ? Mathf.Sign(transform.position.x - incomingDamage.Instigator.transform.position.x)
                    : -FacingDirection;
                ApplyKnockback(recoilDir, parryRecoilForce);

                if (PlayerHUD.HasInstance)
                {
                    PlayerHUD.Instance.AddEnergy(2);
                    PlayerHUD.Instance.TriggerParryEnergyPulse();
                }

                if (incomingDamage.Instigator != null)
                {
                    EnemyBrain enemy = incomingDamage.Instigator.GetComponent<EnemyBrain>();
                    if (enemy == null) enemy = incomingDamage.Instigator.GetComponentInParent<EnemyBrain>();
                    if (enemy != null)
                    {
                        enemy.TriggerParried();
                    }
                }

                isParryActive = false;
                parryTimer = 0f;
                return true;
            }

            return false;
        }

        public void TakeDamage(DamageData damage)
        {
            if (!IsAlive) return;

            isParryActive = false;
            parryTimer = 0f;

            currentHealth = Mathf.Max(0f, currentHealth - damage.Amount);
            OnHealthChanged?.Invoke(currentHealth, maxHealth);

            if (PlayerHUD.HasInstance)
            {
                PlayerHUD.Instance.SetHealth(currentHealth);
            }

            // Knockback her zaman dusmandan oyuncuya dogru (uzaga)
            float pushDir;
            if (damage.Instigator != null)
            {
                float deltaX = transform.position.x - damage.Instigator.transform.position.x;
                pushDir = Mathf.Abs(deltaX) > 0.01f ? Mathf.Sign(deltaX) : -FacingDirection;
            }
            else if (damage.HitDirection.x != 0f)
            {
                pushDir = Mathf.Sign(damage.HitDirection.x);
            }
            else
            {
                pushDir = -FacingDirection;
            }

            ApplyKnockback(pushDir, hitKnockbackForce);

            if (CombatFeedbackController.HasInstance)
            {
                CombatFeedbackController.Instance.TriggerHitstop(0.06f, 0.15f);
                CombatFeedbackController.Instance.TriggerCameraShake(0.12f, 0.14f);
                CombatFeedbackController.Instance.TriggerHitFlash(gameObject);
            }
        }
        #endregion
    }
}
