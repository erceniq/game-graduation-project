using UnityEngine;
using HUMAN.Core;
using HUMAN.Combat;

namespace HUMAN.Enemy
{
    /// <summary>
    /// Ana karakterin PlasmaBullet mermilerinin (PlasmaBullet.cs'e dokunmadan)
    /// EnemyBrain ve PoiseSystem uzerine hasar iletmesini saglayan dusman tarafli kopru.
    /// </summary>
    public class EnemyProjectileBridge : MonoBehaviour
    {
        [Header("Plasma Bullet Damage Settings")]
        [SerializeField] private float plasmaDamage = 25f;
        [SerializeField] private float plasmaPoiseDamage = 20f;

        private EnemyBrain enemyBrain;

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
            if (bullet == null || bullet.HasDealtDamage) return;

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
