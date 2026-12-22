namespace HUMAN.Core
{

    public interface IParryable
    {
        bool TryParry(DamageData incomingDamage);
    }
}
