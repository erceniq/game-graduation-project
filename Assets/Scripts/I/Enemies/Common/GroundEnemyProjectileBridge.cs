using System.Collections.Generic;
using UnityEngine;
using HUMAN.Core;
using HUMAN.Combat;

namespace HUMAN.Enemies.Common
{
    public class GroundEnemyProjectileBridge : MonoBehaviour
    {
        [SerializeField] private float basePlasmaDamage = 18f;
        [SerializeField] private float basePlasmaPoiseDamage = 16f;
        [SerializeField] private GameObject ownerRoot;

        private IDamageable ownerDamageable;
        private IPoiseDamageable ownerPoise;
        private readonly HashSet<int> processedBulletIds = new HashSet<int>();

        public void Configure(GameObject root, float damage, float poiseDamage)
        {
            ownerRoot = root;
            basePlasmaDamage = damage;
            basePlasmaPoiseDamage = poiseDamage;
            ResolveOwner();
        }

        private void Awake()
        {
            ResolveOwner();
        }

        private void ResolveOwner()
        {
            if (ownerRoot == null) ownerRoot = transform.root.gameObject;
            if (ownerRoot == null) return;

            var damageables = ownerRoot.GetComponents<IDamageable>();
            for (int i = 0; i < damageables.Length; i++)
            {
                if (!(damageables[i] is Hurtbox))
                {
                    ownerDamageable = damageables[i];
                    break;
                }
            }

            var poises = ownerRoot.GetComponents<IPoiseDamageable>();
            for (int i = 0; i < poises.Length; i++)
            {
                if (!(poises[i] is Hurtbox))
                {
                    ownerPoise = poises[i];
                    break;
                }
            }
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (collision == null || collision.gameObject == null) return;
            Vector3 pt = collision.contactCount > 0 ? collision.GetContact(0).point : transform.position;
            HandleIncoming(collision.gameObject, pt);
        }

        private void OnTriggerEnter(Collider other)
        {
            if (other == null) return;
            HandleIncoming(other.gameObject, other.ClosestPoint(transform.position));
        }

        private void HandleIncoming(GameObject projectileObj, Vector3 hitPoint)
        {
            if (ownerDamageable == null) ResolveOwner();
            if (ownerDamageable == null || !ownerDamageable.IsAlive) return;

            PlasmaBullet bullet = projectileObj.GetComponent<PlasmaBullet>() ?? projectileObj.GetComponentInParent<PlasmaBullet>();
            if (bullet == null) return;

            int id = bullet.gameObject.GetInstanceID();
            if (processedBulletIds.Count > 64) processedBulletIds.Clear();
            if (!processedBulletIds.Add(id)) return;

            GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
            Vector3 hitDir = transform.position - projectileObj.transform.position;
            hitDir.z = 0f;
            hitDir = hitDir.sqrMagnitude > 0.001f ? hitDir.normalized : Vector3.right;

            DamageData dmg = new DamageData
            {
                Amount = basePlasmaDamage,
                PoiseDamage = basePlasmaPoiseDamage,
                HitPoint = hitPoint,
                HitDirection = hitDir,
                Instigator = playerObj != null ? playerObj : projectileObj,
                IsParryable = false
            };

            ownerDamageable.TakeDamage(dmg);
            if (ownerPoise != null && dmg.PoiseDamage > 0f)
            {
                ownerPoise.TakePoiseDamage(dmg.PoiseDamage);
            }

            bullet.gameObject.SetActive(false);
            Destroy(bullet.gameObject);
        }
    }
}
