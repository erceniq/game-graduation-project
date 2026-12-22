namespace HUMAN.Core
{

    public interface IDamageable
    {
        void TakeDamage(DamageData damage);
        bool IsAlive { get; }
    }
}
