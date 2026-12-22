using UnityEngine;
using HUMAN.Core;

namespace HUMAN.FlyerSwarm
{
    public class MicroFlyerHitProxy : MonoBehaviour, IDamageable
    {
        private MicroFlyerSwarmManager manager;
        private float popRadius = 2.0f;

        public bool IsAlive => manager != null && manager.ActiveAliveCount > 0;

        public void Initialize(MicroFlyerSwarmManager owner, float radius)
        {
            manager = owner;
            popRadius = Mathf.Max(0.8f, radius);
        }

        public void TakeDamage(DamageData damage)
        {
            if (manager == null) return;
            Vector3 hitPos = damage.HitPoint != Vector3.zero ? damage.HitPoint : transform.position;
            manager.PopDronesInRadius(hitPos, popRadius);
        }
    }
}
