using Classes;
using Core.Data;
using Enums;
using Models;
using Normal.Realtime;
using UnityEngine;

namespace Stats
{
    [RequireComponent(typeof(RealtimeView))]
    public class StatsController : RealtimeComponent<StatsModel>
    {
        public CharacterStat Health      { get; private set; }
        public CharacterStat MoveSpeed   { get; private set; }
        public CharacterStat Damage      { get; private set; }
        public CharacterStat AttackSpeed { get; private set; }
        public CharacterStat Armor       { get; private set; }

        public float AttackSpeedMultiplier => Mathf.Max(0f, AttackSpeed?.Value ?? model?.attackSpeed ?? 1f);

        public bool IsInitialized { get; private set; } = false;

        public void Initialize(BaseStats baseStats)
        {
            Health      = new CharacterStat(baseStats.MaxHealth);
            MoveSpeed   = new CharacterStat(baseStats.BaseMoveSpeed);
            Damage      = new CharacterStat(baseStats.BaseDamage);
            Armor       = new CharacterStat(baseStats.BaseArmor);
            AttackSpeed = new CharacterStat(baseStats.BaseAttackSpeed > 0 ? baseStats.BaseAttackSpeed : 1.0f);

            if(realtimeView.isOwnedLocallySelf && model != null)
            {
                model.maxHealth    = Health.Value;
                model.moveSpeed    = MoveSpeed.Value;
                model.attackDamage = Damage.Value;
                model.attackSpeed  = AttackSpeed.Value;

                Health.OnValueChanged      += (val) => model.maxHealth    = val;
                MoveSpeed.OnValueChanged   += (val) => model.moveSpeed    = val;
                Damage.OnValueChanged      += (val) => model.attackDamage = val;
                AttackSpeed.OnValueChanged += (val) => model.attackSpeed  = val;
            }

            IsInitialized = true;
        }

        // Perk sistemi buradan beslenecek! String yerine Enum kullanıyoruz.
        public void AddModifier(StatType statType, StatModifier modifier)
        {
            if(!IsInitialized) return;
            GetStat(statType)?.AddModifier(modifier);
        }

        // Perk silinmesi/sıfırlanması veya geçici Buff'ların bitişi için eklendi.
        public void RemoveModifier(StatType statType, StatModifier modifier)
        {
            if(!IsInitialized) return;
            GetStat(statType)?.RemoveModifier(modifier);
        }

        // Belirli bir kaynaktan gelen (Örn: Sadece X perk'inden gelen) tüm modifier'ları silmek için.
        public void RemoveAllModifiersFromSource(StatType statType, object source)
        {
            if(!IsInitialized) return;
            GetStat(statType)?.RemoveAllModifiersFromSource(source);
        }

        internal void ClearModifiers()
        {
            if(!IsInitialized) return;
            Health.ClearModifiers();
            Armor.ClearModifiers();
            Damage.ClearModifiers();
            AttackSpeed.ClearModifiers();
            MoveSpeed.ClearModifiers();
        }

        private CharacterStat GetStat(StatType type)
        {
            return type switch
                   {
                       StatType.Health      => Health,
                       StatType.Armor       => Armor,
                       StatType.Damage      => Damage,
                       StatType.AttackSpeed => AttackSpeed,
                       StatType.MoveSpeed   => MoveSpeed,
                       _                    => null
                   };
        }
    }
}
