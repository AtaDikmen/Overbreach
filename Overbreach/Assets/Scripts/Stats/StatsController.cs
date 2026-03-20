using Classes;
using Core.Data;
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

        public void AddModifier(string statName, StatModifier modifier)
        {
            if(!IsInitialized) return;

            switch(statName)
            {
                case "Health":
                    Health.AddModifier(modifier);
                    break;
                case "Armor":
                    Armor.AddModifier(modifier);
                    break;
                case "Damage":
                    Damage.AddModifier(modifier);
                    break;
                case "AttackSpeed":
                    AttackSpeed.AddModifier(modifier);
                    break;
                case "MoveSpeed":
                    MoveSpeed.AddModifier(modifier);
                    break;
                default:
                    Debug.LogWarning($"[StatsController] Tanımsız stat modifiyesi: {statName}");
                    break;
            }
        }
    }
}
