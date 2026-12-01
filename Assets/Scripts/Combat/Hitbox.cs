using System.Collections.Generic;
using UnityEngine;
using HUMAN.Core;

namespace HUMAN.Combat
{
    /// <summary>
    /// Saldırı anında hasar veren vuruş alanı (Silah, pençe, mermi alanı).
    /// Belirlenen aktif pencere boyunca temas ettiği Hurtbox'lara DamageData iletir.
    /// Tek bir savurmada aynı hedefe birden fazla hasar vermemek için hedef listesi tutar.
    /// </summary>
    public class Hitbox : MonoBehaviour
    {
        [Header("Damage Settings")]
        [Tooltip("Temas anında verilecek taban hasar")]
        [SerializeField] private float damageAmount = 20f;

        [Tooltip("Temas anında verilecek duruş (poise) hasarı")]
        [SerializeField] private float poiseDamageAmount = 15f;

        [Tooltip("Bu vuruş parry ile savuşturulabilir mi?")]
        [SerializeField] private bool isParryable = true;

        [Tooltip("Aktifse hedefe uygulanacak yatay geri itme kuvveti aşağıdaki değerle ezilir")]
        [SerializeField] private bool overrideKnockback = false;

        [Tooltip("Özel yatay geri itme (knockback) kuvveti (Ara kombolarda düşük, bitirici vuruşta yüksek)")]
        [SerializeField] private float knockbackForce = 0f;

        [Header("Target Filtering")]
        [Tooltip("Saldırıyı başlatan sahip (Kendi kendini vurmayı önler)")]
        [SerializeField] private GameObject ownerRoot;

        [Tooltip("Vurulabilecek katmanlar (Layer Mask)")]
        [SerializeField] private LayerMask targetLayers = ~0;

        [Header("2.5D Active Hit Validation (Phantom Hit Koruması)")]
        [Tooltip("Vuruş anında hedefin gerçekten yakın menzilde ve saldırganın önünde olduğunu doğrular")]
        [SerializeField] private bool enforceHitValidation = true;

        [Tooltip("Vuruşun geçerli sayılacağı maksimum yatay (X) mesafe")]
        [SerializeField] private float maxHorizontalHitRange = 2.05f;

        [Tooltip("Vuruşun geçerli sayılacağı maksimum dikey (Y) fark")]
        [SerializeField] private float maxVerticalHitRange = 2.2f;

        [Tooltip("Hedef yalnızca saldırganın baktığı yöndeyken hasar alabilsin")]
        [SerializeField] private bool requireTargetInFront = true;

        private Collider hitboxCollider;
        private readonly HashSet<GameObject> hitTargetRoots = new HashSet<GameObject>();
        private bool isHitboxActive = false;

        public bool IsHitboxActive => isHitboxActive;
        public bool IsParryable => isParryable;

        private void Awake()
        {
            hitboxCollider = GetComponent<Collider>();
            if (hitboxCollider != null)
            {
                hitboxCollider.isTrigger = true;
                hitboxCollider.enabled = false;
            }

            if (ownerRoot == null)
            {
                ownerRoot = transform.root.gameObject;
            }
        }

        public void SetDamage(float damage, float poiseDamage)
        {
            damageAmount = damage;
            poiseDamageAmount = poiseDamage;
            overrideKnockback = false;
        }

        public void ActivateHitbox()
        {
            hitTargetRoots.Clear();
            isHitboxActive = true;
            if (hitboxCollider != null) hitboxCollider.enabled = true;
        }

        public void DeactivateHitbox()
        {
            isHitboxActive = false;
            if (hitboxCollider != null) hitboxCollider.enabled = false;
            hitTargetRoots.Clear();
        }

        private void OnTriggerEnter(Collider other)
        {
            if (!isHitboxActive) return;

            // Katman filtresi
            if ((targetLayers.value & (1 << other.gameObject.layer)) == 0) return;

            // Kendi kendini vurmayı engelle
            if (ownerRoot != null && other.transform.IsChildOf(ownerRoot.transform)) return;

            // 2.5D Phantom Hit Koruması: Hedef gerçekten yakın menzilde ve saldırganın baktığı yönde mi?
            if (enforceHitValidation && ownerRoot != null)
            {
                Transform targetRoot = other.transform.root;
                float deltaX = targetRoot.position.x - ownerRoot.transform.position.x;
                float deltaY = Mathf.Abs(targetRoot.position.y - ownerRoot.transform.position.y);

                if (Mathf.Abs(deltaX) > maxHorizontalHitRange || deltaY > maxVerticalHitRange)
                {
                    return;
                }

                if (requireTargetInFront)
                {
                    float facingX = ownerRoot.transform.forward.x >= 0f ? 1f : -1f;
                    if (deltaX * facingX < -0.25f)
                    {
                        return;
                    }
                }
            }

            var damageable = other.GetComponent<IDamageable>();
            if (damageable != null)
            {
                GameObject targetKey = other.transform.root != null ? other.transform.root.gameObject : other.gameObject;
                if (damageable is Hurtbox hurtbox && hurtbox.Owner != null)
                {
                    targetKey = hurtbox.Owner;
                }

                if (hitTargetRoots.Contains(targetKey)) return;
                hitTargetRoots.Add(targetKey);

                // Savuşturma (Parry) kontrolü
                var parryable = other.GetComponent<IParryable>();
                if (parryable == null)
                {
                    parryable = other.GetComponentInParent<IParryable>();
                }
                Vector3 originPos = ownerRoot != null ? ownerRoot.transform.position : transform.position;
                Vector3 hitDirection = (other.transform.position - originPos).normalized;

                DamageData damage = new DamageData
                {
                    Amount = damageAmount,
                    PoiseDamage = poiseDamageAmount,
                    HitPoint = other.ClosestPoint(transform.position),
                    HitDirection = hitDirection,
                    Instigator = ownerRoot,
                    IsParryable = isParryable,
                    OverrideKnockback = overrideKnockback,
                    KnockbackForce = knockbackForce
                };

                if (parryable != null && isParryable && parryable.TryParry(damage))
                {
                    // Saldırı başarıyla parry edildi, saldırgan sarsılmalıdır
                    OnParried();
                    return;
                }

                damageable.TakeDamage(damage);

                // Temas anında darbe kıvılcımı ve görsel geri bildirim
                if (CombatFeedbackController.HasInstance)
                {
                    CombatFeedbackController.Instance.SpawnImpactSparks(damage.HitPoint, hitDirection);
                }
            }
        }

        /// <summary>
        /// Saldırı parry edildiğinde tetiklenecek geri bildirim (Örn: Düşman Stagger'a geçer).
        /// </summary>
        protected virtual void OnParried()
        {
            DeactivateHitbox();
        }

        public void SetDamage(float amount, float poise = 15f, bool parryable = true, float customKnockback = -1f)
        {
            damageAmount = amount;
            poiseDamageAmount = poise;
            isParryable = parryable;
            if (customKnockback >= 0f)
            {
                overrideKnockback = true;
                knockbackForce = customKnockback;
            }
            else
            {
                overrideKnockback = false;
            }
        }
    }
}
