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

        // Minion AI için eklenen istatistikler
        public float AttackRange      { get; private set; }
        public float DetectionRadius  { get; private set; }
        public float MaxChaseDistance { get; private set; }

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

        public void InitializeFromTower(TowerLevelData levelData)
        {
            if(levelData == null)
            {
                Debug.LogError("StatsController'a null TowerLevelData geldi!");
                return;
            }

            Health      = new CharacterStat(levelData.MaxHealth);
            MoveSpeed   = new CharacterStat(0f);
            Damage      = new CharacterStat(levelData.BaseDamage);
            Armor       = new CharacterStat(levelData.BaseArmor);
            AttackSpeed = new CharacterStat(levelData.BaseAttackSpeed > 0 ? levelData.BaseAttackSpeed : 1.0f);

            IsInitialized = true;
        }
        
        public void InitializeFromNexus(NexusData data)
        {
            if(data == null)
            {
                Debug.LogError("StatsController'a null NexusData geldi!");
                return;
            }

            Health      = new CharacterStat(data.MaxHealth);
            MoveSpeed   = new CharacterStat(0f);
            Damage      = new CharacterStat(data.BaseDamage);
            Armor       = new CharacterStat(data.BaseArmor);
            AttackSpeed = new CharacterStat(data.BaseAttackSpeed > 0 ? data.BaseAttackSpeed : 1.0f);

            IsInitialized = true;
        }

        public void InitializeFromMinion(MinionData data)
        {
            if(data == null)
            {
                Debug.LogError("StatsController'a null MinionData geldi!");
                return;
            }

            Health      = new CharacterStat(data.MaxHealth);
            MoveSpeed   = new CharacterStat(data.BaseMoveSpeed);
            Damage      = new CharacterStat(data.BaseDamage);
            Armor       = new CharacterStat(data.BaseArmor);
            AttackSpeed = new CharacterStat(data.BaseAttackSpeed > 0 ? data.BaseAttackSpeed : 1.0f);

            AttackRange      = data.AttackRange;
            DetectionRadius  = data.DetectionRadius;
            MaxChaseDistance = data.MaxChaseDistance;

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
