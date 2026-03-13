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

        public void InitializeFromData(CharacterClassData data)
        {
            if(data == null)
            {
                Debug.LogError("StatsController'a null data geldi!");
                return;
            }

            Health      = new CharacterStat(data.MaxHealth);
            MoveSpeed   = new CharacterStat(data.BaseMoveSpeed);
            Damage      = new CharacterStat(data.BaseDamage);
            Armor       = new CharacterStat(data.BaseArmor);
            AttackSpeed = new CharacterStat(data.BaseAttackSpeed > 0 ? data.BaseAttackSpeed : 1.0f);

            IsInitialized = true;
        }

        public void InitializeFromTower(TowerData data)
        {
            if(data == null)
            {
                Debug.LogError("StatsController'a null TowerData geldi!");
                return;
            }

            Health      = new CharacterStat(data.MaxHealth);
            MoveSpeed   = new CharacterStat(0f);
            Damage      = new CharacterStat(data.BaseDamage);
            Armor       = new CharacterStat(data.BaseArmor);
            AttackSpeed = new CharacterStat(data.BaseAttackSpeed > 0 ? data.BaseAttackSpeed : 1.0f);

            IsInitialized = true;
        }
        
        public void InitializeForMinion(float maxHealth, float damage)
        {
            Health        = new CharacterStat(maxHealth);
            MoveSpeed     = new CharacterStat(3.5f);
            Damage        = new CharacterStat(damage);
            Armor         = new CharacterStat(0f);
            AttackSpeed   = new CharacterStat(1f);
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
            }
        }
    }
}
