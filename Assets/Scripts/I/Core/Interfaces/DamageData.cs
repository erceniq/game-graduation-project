using UnityEngine;

namespace HUMAN.Core
{

    [System.Serializable]
    public struct DamageData
    {
        public float Amount;
        public float PoiseDamage;
        public Vector3 HitPoint;
        public Vector3 HitDirection;
        public GameObject Instigator;
        public bool IsParryable;
        public bool IgnoresInvulnerability;
        public bool OverrideKnockback;
        public float KnockbackForce;

        public DamageData(float amount, float poiseDamage = 10f, GameObject instigator = null, bool isParryable = true, bool overrideKnockback = false, float knockbackForce = 0f)
        {
            Amount = amount;
            PoiseDamage = poiseDamage;
            HitPoint = Vector3.zero;
            HitDirection = Vector3.zero;
            Instigator = instigator;
            IsParryable = isParryable;
            IgnoresInvulnerability = false;
            OverrideKnockback = overrideKnockback;
            KnockbackForce = knockbackForce;
        }
    }
}
