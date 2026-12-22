using System.Collections.Generic;
using UnityEngine;
using HUMAN.Core;
using HUMAN.Combat;

namespace HUMAN.Flyer
{
    public class FlyerProjectileBridge : MonoBehaviour
    {
        [SerializeField] private bool isCoreZone = false;
        [SerializeField] private float basePlasmaDamage = 18f;
        [SerializeField] private float basePlasmaPoiseDamage = 16f;

        private FlyerBrain flyerBrain;
        private readonly HashSet<int> processedBulletIds = new HashSet<int>();

        public void Configure(bool coreZone, float damage, float poiseDamage)
        {
            isCoreZone = coreZone;
            basePlasmaDamage = damage;
            basePlasmaPoiseDamage = poiseDamage;
        }

        private void Awake()
        {
            flyerBrain = GetComponent<FlyerBrain>() ?? GetComponentInParent<FlyerBrain>();
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (collision == null || collision.gameObject == null) return;
            Vector3 pt = collision.contactCount > 0 ? collision.GetContact(0).point : transform.position;
            Vector3 normal = collision.contactCount > 0 ? collision.GetContact(0).normal : Vector3.up;
            TryHandleProjectile(collision.gameObject, pt, normal);
        }

        private void OnTriggerEnter(Collider other)
        {
            if (other == null) return;
            TryHandleProjectile(other.gameObject, other.ClosestPoint(transform.position), Vector3.up);
        }

        private void TryHandleProjectile(GameObject projectileObj, Vector3 hitPoint, Vector3 normal)
        {
            if (flyerBrain == null) flyerBrain = GetComponentInParent<FlyerBrain>();
            if (flyerBrain == null || !flyerBrain.IsAlive) return;

            PlasmaBullet bullet = projectileObj.GetComponent<PlasmaBullet>() ?? projectileObj.GetComponentInParent<PlasmaBullet>();
            if (bullet == null) return;

            if (!isCoreZone && flyerBrain.ArmorCore != null && flyerBrain.ArmorCore.IsArmorClosed)
            {
                flyerBrain.ArmorCore.PulseShieldDeflect();
                if (CombatFeedbackController.HasInstance)
                {
                    CombatFeedbackController.Instance.SpawnImpactSparks(hitPoint, normal);
                }
                return;
            }

            int id = bullet.gameObject.GetInstanceID();
            if (!processedBulletIds.Add(id)) return;
            if (processedBulletIds.Count > 64) processedBulletIds.Clear();
            if (!flyerBrain.TryMarkProjectileHit(id)) return;

            GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
            Vector3 hitDir = (flyerBrain.transform.position - projectileObj.transform.position);
            hitDir.z = 0f;
            hitDir = hitDir.sqrMagnitude > 0.001f ? hitDir.normalized : Vector3.right;

            bool effectiveCoreZone = isCoreZone || (flyerBrain.ArmorCore != null && flyerBrain.ArmorCore.IsCoreExposed);
            float mult = effectiveCoreZone ? flyerBrain.CoreDamageMultiplier : flyerBrain.ArmorDamageMultiplier;
            float poiseMult = effectiveCoreZone ? 2.2f : 0.35f;

            DamageData dmg = new DamageData
            {
                Amount = basePlasmaDamage * mult,
                PoiseDamage = basePlasmaPoiseDamage * poiseMult,
                HitPoint = hitPoint,
                HitDirection = hitDir,
                Instigator = playerObj != null ? playerObj : projectileObj,
                IsParryable = false
            };

            flyerBrain.ReceiveZoneHit(dmg, effectiveCoreZone);

            bullet.gameObject.SetActive(false);
            Destroy(bullet.gameObject);
        }
    }
}
