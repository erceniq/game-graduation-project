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
    /// Ana karakter ('real player') icin IDamageable, IParryable, Yakin Dovus (LMB), Parry (MMB),
    /// 2.5D Knockback, Slow-Motion ve 1:1 PlayerHUD (Can, Enerji/Mermi, Enerji Pips) senkronizasyon bileseni.
    /// </summary>
    public class RealPlayerCombatAdapter : MonoBehaviour, IDamageable, IParryable
    {
        [Header("Health Settings")]
        [SerializeField] private float maxHealth = 100f;

        [Header("3D Diegetic HUD")]
        [Tooltip("Prototype1Level Real 3D HUD uzerindeki HP Bar (HudBars/Bar.003 - HudHPMat _Fill)")]
        [SerializeField] private GameObject hpBar3D;

        [Header("Feature Toggles")]
        [Tooltip("Yakin dovus (LMB) saldirisini acar/kapatir (animasyon hazir olana kadar kapali)")]
        [SerializeField] private bool enableMeleeAttack = false;

        [Header("Melee Attack Settings (LMB)")]
        [SerializeField] private float meleeDamage = 25f;
        [SerializeField] private float meleePoiseDamage = 25f;
        [SerializeField] private float meleeRange = 1.65f;
        [SerializeField] private float meleeCooldown = 0.45f;
        [SerializeField] private LayerMask attackLayers = ~0;

        [Header("Parry Settings (MMB)")]
        [SerializeField] private float parryWindowDuration = 0.35f;
        [SerializeField] private float parryCooldown = 0.55f;
        [SerializeField] private float parryEnergyReward = 20f;

        [Header("2.5D Knockback Settings")]
        [SerializeField] private float hitKnockbackForce = 5.0f;
        [SerializeField] private float parryRecoilForce = 3.0f;
        [SerializeField] private float knockbackDecay = 12.0f;
        [SerializeField] private float zPositionLock = 0f;

        private CharacterController characterController;
        private PlayerInputHandler inputHandler;
        private PlayerEnergy playerEnergy;
        private Animator playerAnimator;

        private float currentHealth;
        private bool isInitialized;
        private bool isParryActive;
        private float parryTimer;
        private float parryCooldownTimer;
        private bool isAttacking;
        private float attackActiveTimer;
        private float attackCooldownTimer;
        private float knockbackVelocityX;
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
        public bool IsAttacking => enableMeleeAttack && isAttacking;
        public bool IsMeleeEnabled => enableMeleeAttack;

        public event Action<float, float> OnHealthChanged;

        public float FacingDirection => transform.forward.x >= 0f ? 1f : -1f;

        public void EnsureInitialized()
        {
            if (isInitialized) return;
            isInitialized = true;

            currentHealth = maxHealth;
            zPositionLock = transform.position.z;

            characterController = GetComponent<CharacterController>();
            inputHandler = GetComponent<PlayerInputHandler>();
            playerEnergy = GetComponent<PlayerEnergy>();
            playerAnimator = GetComponentInChildren<Animator>();

            if (!gameObject.CompareTag("Player"))
            {
                try { gameObject.tag = "Player"; } catch { }
            }
        }

        private void Awake()
        {
            EnsureInitialized();
        }

        private void OnEnable()
        {
            EnsureInitialized();
            if (playerEnergy != null)
            {
                playerEnergy.OnEnergyChanged -= HandleEnergyChanged;
                playerEnergy.OnEnergyChanged += HandleEnergyChanged;
            }
        }

        private void Start()
        {
            EnsureInitialized();
            if (PlayerHUD.HasInstance)
            {
                PlayerHUD.Instance.SetMaxHealth(maxHealth);
                PlayerHUD.Instance.SetHealth(currentHealth, true);
            }
            SyncHealthTo3DHUD();
            SyncEnergyToHUD();
        }

        public void SyncHealthTo3DHUD()
        {
            if (hpBar3D == null) return;
            SkinnedMeshRenderer smr = hpBar3D.GetComponent<SkinnedMeshRenderer>();
            if (smr != null && smr.materials != null && smr.materials.Length > 1 && smr.materials[1] != null)
            {
                float ratio = maxHealth > 0f ? Mathf.Clamp01(currentHealth / maxHealth) : 0f;
                smr.materials[1].SetFloat("_Fill", ratio);
            }
        }

        private void Update()
        {
            if (Time.timeScale <= 0f) return;

            UpdateTimers(Time.deltaTime);
            HandleCombatInput();
            ApplyKnockbackMovement(Time.deltaTime);
            SyncEnergyToHUD();
        }

        private void HandleEnergyChanged(float current, float max)
        {
            SyncEnergyToHUD();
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
            if (UIManager.Instance != null && UIManager.Instance.currentGameState == GameState.UI) return;

            bool parryPressed = false;
            bool meleePressed = false;

            // GDD Control Scheme:
            // - Melee Attack: Sol Tik (<Mouse>/leftButton) -> Combat/MeleeAttack
            // - Ranged Attack: Sag Tik (<Mouse>/rightButton) -> Guns/Shoot (PlayerGun)
            // - Parry / Block: Orta Fare Tusu (<Mouse>/middleButton) -> Combat/Parry
            if (inputHandler != null)
            {
                if (inputHandler.meleePressed)
                {
                    meleePressed = true;
                    inputHandler.ConsumeMeleePress();
                }

                if (inputHandler.parryPressed)
                {
                    parryPressed = true;
                    inputHandler.ConsumeParryPress();
                }
            }
            else
            {
#if ENABLE_INPUT_SYSTEM
                if (Mouse.current != null)
                {
                    if (Mouse.current.leftButton.wasPressedThisFrame) meleePressed = true;
                    if (Mouse.current.middleButton.wasPressedThisFrame) parryPressed = true;
                }
#else
                if (Input.GetMouseButtonDown(0)) meleePressed = true;
                if (Input.GetMouseButtonDown(2)) parryPressed = true;
#endif
            }

            if (parryPressed && !isParryActive && parryCooldownTimer <= 0f && !isAttacking)
            {
                ActivateParry();
            }

            // Melee saldiri simdilik enableMeleeAttack bayragi ile devre disi (RMB Ranged & MMB Parry tam aktif)
            if (enableMeleeAttack && meleePressed && !isParryActive && attackCooldownTimer <= 0f)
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
            Vector3 attackCenter = transform.position + new Vector3(dir * 1.25f, 0.2f, 0f);
            attackCenter.z = zPositionLock;

            Collider[] hits = Physics.OverlapSphere(attackCenter, meleeRange, attackLayers);
            HashSet<GameObject> damagedRoots = new HashSet<GameObject>();

            for (int i = 0; i < hits.Length; i++)
            {
                Collider hit = hits[i];
                if (hit == null || hit.transform.IsChildOf(transform)) continue;

                IDamageable damageable = hit.GetComponent<IDamageable>();
                if (damageable == null) damageable = hit.GetComponentInParent<IDamageable>();

                if (damageable != null && damageable.IsAlive)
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

                    if (!(damageable is Hurtbox))
                    {
                        IPoiseDamageable poiseTarget = hit.GetComponent<IPoiseDamageable>()
                                                    ?? hit.GetComponentInParent<IPoiseDamageable>();
                        if (poiseTarget != null) poiseTarget.TakePoiseDamage(meleePoiseDamage);
                    }

                    if (!enemyParrying && CombatFeedbackController.HasInstance)
                    {
                        CombatFeedbackController.Instance.TriggerEnemyHitFeedback(rootObj, contactPoint, dmg.HitDirection);
                    }
                }
            }
        }

        /// <summary>
        /// PlayerEnergy (0..maxEnergy) degerini PlayerHUD uzerindeki hem Mermi/Enerji sayacina
        /// hem de Fist Energy segmentlerine (pips) 1:1 gercek zamanli ve dogru yonde senkronize eder.
        /// </summary>
        public void SyncEnergyToHUD()
        {
            if (playerEnergy == null || !PlayerHUD.HasInstance) return;

            PlayerHUD hud = PlayerHUD.Instance;
            float clampedCurrent = Mathf.Clamp(playerEnergy.currentEnergy, 0f, playerEnergy.maxEnergy);
            int curInt = Mathf.FloorToInt(clampedCurrent);
            int maxInt = Mathf.Max(1, Mathf.RoundToInt(playerEnergy.maxEnergy));

            if (curInt != hud.CurrentAmmo || maxInt != hud.TotalAmmo)
            {
                hud.UpdateMagazine(curInt, maxInt);
            }

            float ratio = clampedCurrent / Mathf.Max(1f, playerEnergy.maxEnergy);
            int targetPips = clampedCurrent <= 0.01f
                ? 0
                : Mathf.Clamp(Mathf.CeilToInt(ratio * hud.MaxEnergyUnits), 1, hud.MaxEnergyUnits);

            if (targetPips != hud.CurrentEnergy)
            {
                hud.SetEnergy(targetPips);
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
            if (playerEnergy != null)
            {
                playerEnergy.OnEnergyChanged -= HandleEnergyChanged;
            }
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

                if (playerEnergy != null)
                {
                    playerEnergy.RestoreEnergy(parryEnergyReward);
                }
                if (PlayerHUD.HasInstance)
                {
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
            SyncHealthTo3DHUD();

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

            float appliedKnockback = damage.OverrideKnockback ? damage.KnockbackForce : hitKnockbackForce;
            if (appliedKnockback > 0.01f)
            {
                ApplyKnockback(pushDir, appliedKnockback);
            }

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
