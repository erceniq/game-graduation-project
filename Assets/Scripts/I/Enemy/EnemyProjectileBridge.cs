using System.Collections.Generic;
using UnityEngine;
using HUMAN.Core;
using HUMAN.Combat;

namespace HUMAN.Enemy
{
    public class EnemyProjectileBridge : MonoBehaviour
    {
        [Header("Plasma Bullet Damage Settings")]
        [SerializeField] private float plasmaDamage = 25f;
        [SerializeField] private float plasmaPoiseDamage = 20f;

        private EnemyBrain enemyBrain;
        private readonly HashSet<int> processedBulletIds = new HashSet<int>();

        private void Awake()
        {
            enemyBrain = GetComponent<EnemyBrain>();
            if (enemyBrain == null) enemyBrain = GetComponentInParent<EnemyBrain>();
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (collision == null || collision.gameObject == null) return;
            TryHandleProjectile(collision.gameObject, collision.contactCount > 0 ? collision.GetContact(0).point : transform.position);
        }

        private void OnTriggerEnter(Collider other)
        {
            if (other == null) return;
            TryHandleProjectile(other.gameObject, other.ClosestPoint(transform.position));
        }

        private void TryHandleProjectile(GameObject projectileObj, Vector3 hitPoint)
        {
            if (enemyBrain == null || !enemyBrain.IsAlive) return;

            PlasmaBullet bullet = projectileObj.GetComponent<PlasmaBullet>();
            if (bullet == null) return;

            int id = projectileObj.GetInstanceID();
            if (!processedBulletIds.Add(id)) return;
            if (processedBulletIds.Count > 64) processedBulletIds.Clear();

            GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
            Vector3 hitDir = (transform.position - projectileObj.transform.position).normalized;
            hitDir.z = 0f;

            DamageData dmg = new DamageData
            {
                Amount = plasmaDamage,
                PoiseDamage = plasmaPoiseDamage,
                HitPoint = hitPoint,
                HitDirection = hitDir,
                Instigator = playerObj != null ? playerObj : projectileObj,
                IsParryable = false
            };

            if (enemyBrain.DisablePhysicalKnockback)
            {
                Rigidbody rb = enemyBrain.GetComponent<Rigidbody>();
                if (rb != null && !rb.isKinematic)
                {
                    rb.linearVelocity = new Vector3(0f, rb.linearVelocity.y, 0f);
                }
            }

            bool enemyParrying = enemyBrain.IsParryStanceActive;
            enemyBrain.TakeDamage(dmg);
            enemyBrain.TakePoiseDamage(plasmaPoiseDamage);

            if (!enemyParrying && CombatFeedbackController.HasInstance)
            {
                CombatFeedbackController.Instance.TriggerEnemyHitFeedback(enemyBrain.gameObject, hitPoint, hitDir);
            }
        }
    }
}
