namespace Interfaces
{
    public interface IDamageable
    {
        void TakeDamage(float rawDamage, bool isCritical = false);

        void Heal(float amount);

        float CurrentHealth { get; }
        float MaxHealth     { get; }
        bool  IsDead        { get; }
    }
}
