using System.Collections;
using System.Collections.Generic;
using AI;
using Core.Managers;
using Enums;
using UnityEngine;

namespace Character.Combat
{
    public sealed class NecromancerCombat : CasterCombat
    {
        private float CollectionRange => Modified(PerkStat.NecromancerSoulRange, 22f);
        private float Lifetime => Modified(PerkStat.NecromancerSoulLifetime, 30f);
        private float Drain => Modified(PerkStat.NecromancerDrainPower, 0.5f);
        private float Curse => Modified(PerkStat.NecromancerCursePower, 1.25f);
        private float SpiritPower => Modified(PerkStat.NecromancerSpiritPower, 0.48f);
        private int BaseSpirits => Mathf.RoundToInt(Modified(PerkStat.NecromancerSpiritCount, 1));

        private readonly Queue<float> _souls = new();
        protected override void OnEnable()
        {
            base.OnEnable();
            EntityRegistry.OnEntityDied += CollectSoul;
        }

        protected override void OnDisable()
        {
            EntityRegistry.OnEntityDied -= CollectSoul;
            _souls.Clear();
            base.OnDisable();
        }

        private void CollectSoul(int id)
        {
            if(!Core.IsInitialized || !Core.RealtimeView.isOwnedLocallySelf || Core.HealthController.IsDead) return;
            var fallen = EntityRegistry.GetTransform(id);
            if(!fallen || !fallen.TryGetComponent<MinionSync>(out _) ||
               (fallen.position - transform.position).sqrMagnitude > CollectionRange * CollectionRange) return;
            if(_souls.Count == 3) _souls.Dequeue();
            _souls.Enqueue(Time.time + Lifetime);
            Core.Effect(VfxType.SoulDrain, fallen.position);
        }

        public int SoulCount
        {
            get
            {
                while(_souls.Count > 0 && _souls.Peek() <= Time.time) _souls.Dequeue();
                return _souls.Count;
            }
        }

        protected override IndicatorData GetIndicatorData(SkillType type) =>
            new IndicatorData { Range = 22f, Radius = type == SkillType.Secondary ? 5f : 10f };

        protected override void SpawnSecondaryAttack()
        {
            Core.Effect(VfxType.SoulDrain, LastAimedPosition);
            int count = 0;
            foreach(var enemy in Core.Nearby(LastAimedPosition, 5f, false))
            {
                Core.Apply(enemy, DamageType.SkillArea, Damage * Curse);
                count++;
            }
            if(count > 0) Core.HealthController.Heal(Damage * Drain * Mathf.Min(count, 3));
        }

        protected override void SpawnUltimate(SoundType sound)
        {
            int count = BaseSpirits + SoulCount;
            _souls.Clear();
            for(int i = 0; i < count; i++)
            {
                var offset = Quaternion.Euler(0, 360f * i / count, 0) * Vector3.forward * 2f;
                StartCoroutine(Revenant(LastAimedPosition + offset, i));
            }
        }

        private IEnumerator Revenant(Vector3 point, int index)
        {
            Core.Effect(VfxType.Revenant, point);
            yield return new WaitForSeconds(0.25f + index * 0.16f);
            for(int i = 0; i < 5; i++)
            {
                var enemy = Core.NearestEnemy(point + Vector3.up, 8f);
                if(enemy)
                {
                    Core.Effect(VfxType.SpiritHit, enemy.transform.position + Vector3.up);
                    Core.Apply(enemy, DamageType.SkillTargeted, Damage * SpiritPower);
                }
                yield return new WaitForSeconds(1f);
            }
        }
    }
}
