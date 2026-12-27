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
        [SerializeField] private Transform[]  spirits;
        [SerializeField] private GameObject[] empoweredOrbs;
        [SerializeField] private Material     ghostMaterial;
        [SerializeField] private Renderer[]   outfit;
        private                  Material[][] _solid;
        private                  float        _ghostUntil;
        private                  int          _visibleCount = -1;

        // Each tier has a distinct network prefab name. Only the visual children differ.
        protected override GameObject BasicOrb
        {
            get
            {
                int count = SoulCount;
                return count == 0 ? magicOrbPrefab : empoweredOrbs[count - 1];
            }
        }

        protected override void Update()
        {
            base.Update();
            if(!Core.IsInitialized || Core.Sync.State == null) return;
            var state = Core.Sync.State;
            if(Core.RealtimeView.isOwnedLocallySelf && state.heroState != SoulCount)
                state.heroState = SoulCount;

            bool dead = Core.HealthController.IsDead;
            UpdateSpirits(dead ? 0 : Mathf.Clamp(state.heroState, 0, spirits.Length), Time.time, Core.MainCameraTransform);
            if(_solid != null && (dead || Time.time >= _ghostUntil)) RestoreOutfit();
        }

        private void UpdateSpirits(int count, float time, Transform view)
        {
            if(_visibleCount != count)
            {
                for(int i = 0; i < spirits.Length; i++) spirits[i].gameObject.SetActive(i < count);
                _visibleCount = count;
            }
            for(int i = 0; i < count; i++)
            {
                float angle  = time * 1.85f + i * (2 * Mathf.PI / count);
                var   radial = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle));
                spirits[i].position = transform.position + radial * .86f +
                                      Vector3.up * (.28f + .19f * Mathf.Sin(2 * angle + time));
                var facing = view ? -view.forward : radial;
                spirits[i].rotation = Quaternion.LookRotation(facing) * Quaternion.Euler(0, Mathf.Sin(angle) * 12, 0);
            }
        }

        internal void EnterGhostForm()
        {
            if(!isActiveAndEnabled || !Core.IsInitialized || Core.HealthController.IsDead) return;
            _ghostUntil = Time.time + DashDuration;
            if(_solid != null) return;
            _solid = new Material[outfit.Length][];
            for(int i = 0; i < outfit.Length; i++)
            {
                _solid[i]                 = outfit[i].sharedMaterials;
                outfit[i].sharedMaterials = System.Array.ConvertAll(_solid[i], _ => ghostMaterial);
            }
        }

        private void RestoreOutfit()
        {
            if(_solid == null) return;
            for(int i = 0; i < outfit.Length; i++)
                if(outfit[i])
                    outfit[i].sharedMaterials = _solid[i];
            _solid = null;
        }

        private float CollectionRange => Modified(PerkStat.NecromancerSoulRange, 22f);
        private float Lifetime        => Modified(PerkStat.NecromancerSoulLifetime, 30f);
        private float Drain           => Modified(PerkStat.NecromancerDrainPower, 0.5f);
        private float Curse           => Modified(PerkStat.NecromancerCursePower, 1.25f);
        private float SpiritPower     => Modified(PerkStat.NecromancerSpiritPower, 0.48f);
        private int   BaseSpirits     => Mathf.RoundToInt(Modified(PerkStat.NecromancerSpiritCount, 1));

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
            RestoreOutfit();
            UpdateSpirits(0, 0, null);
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
            Core.Effect(VfxType.SoulFlare, fallen.position + Vector3.up);
        }

        internal void FinishGhostStep()
        {
            if(!Core.RealtimeView.isOwnedLocallySelf || Core.HealthController.IsDead || SoulCount == 0) return;
            _souls.Dequeue();
            _souls.Enqueue(Time.time + Lifetime);
            Core.Effect(VfxType.SoulFlare, transform.position + Vector3.up);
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
            Core.Effect(VfxType.SoulSiphon, LastAimedPosition);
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
            int souls = SoulCount;
            int count = BaseSpirits + souls;
            _souls.Clear();
            if(souls > 0 && BaseSpirits > 1) _souls.Enqueue(Time.time + Lifetime);
            bool drain = Core.Perks?.Has(PerkStat.NecromancerSpiritPower) == true;
            for(int i = 0; i < count; i++)
            {
                var offset = Quaternion.Euler(0, 360f * i / count, 0) * Vector3.forward * 2f;
                StartCoroutine(Revenant(LastAimedPosition + offset, i, drain));
            }
        }

        private IEnumerator Revenant(Vector3 point, int index, bool drain)
        {
            Core.Effect(VfxType.Revenant, point);
            yield return new WaitForSeconds(0.25f + index * 0.16f);
            for(int i = 0; i < 5; i++)
            {
                var enemy = Core.NearestEnemy(point + Vector3.up, 8f);
                if(enemy)
                {
                    Core.Effect(VfxType.SoulFlare, enemy.transform.position + Vector3.up);
                    Core.Apply(enemy, DamageType.SkillTargeted, Damage * SpiritPower);
                    if(drain && !Core.HealthController.IsDead)
                    {
                        Core.HealthController.Heal(Damage * Drain);
                        drain = false;
                    }
                }
                yield return new WaitForSeconds(1f);
            }
        }
    }
}
