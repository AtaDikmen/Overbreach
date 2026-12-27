using System.Collections;
using Classes;
using Enums;
using UnityEngine;

namespace Character.Combat
{
    public sealed class DruidCombat : CasterCombat
    {
        [SerializeField] private GameObject                                leafStorm;
        private                  ParticleSystem                            _leaves;
        private readonly         System.Collections.Generic.List<Renderer> _hidden = new();
        private                  Coroutine                                 _storm;
        private                  int                                       _blessingHits;

        protected override void OnEnable()
        {
            base.OnEnable();
            GetComponent<CombatBroadcaster>().OnLocalHitCaused += Blessing;
            GetComponent<HealthController>().OnDeath.AddListener(ResetBlessing);
        }

        private void ResetBlessing() => _blessingHits = 0;

        private void Blessing(CombatHitData hit)
        {
            if(hit.DamageType != DamageType.BasicAttack || hit.Damage <= 0 || Core.HealthController.IsDead) return;
            // Keep the charge ready if no ally is injured on the third hit.
            _blessingHits = Mathf.Min(3, _blessingHits + 1);
            if(_blessingHits == 3 && HealWounded(10f, 48f)) ResetBlessing();
        }

        internal void FinishLeafStorm()
        {
            if(Core.RealtimeView.isOwnedLocallySelf && !Core.HealthController.IsDead)
                HealWounded(5f, 36f);
        }

        private bool HealWounded(float radius, float amount)
        {

            HealthController target = null;
            float            lowest = 1f;
            foreach(var ally in Core.Nearby(transform.position, radius, true))
            {
                if(ally == Core.HealthController || ally.MaxHealth <= 0 || ally.CurrentHealth <= 0 ||
                   ally.TryGetComponent<AI.MinionSync>(out var minion) && !minion.IsActive) continue;
                float fraction = ally.CurrentHealth / ally.MaxHealth;
                if(fraction >= lowest) continue;
                lowest = fraction;
                target = ally;
            }
            if(!target) return false;
            Core.Apply(target, DamageType.Heal, amount);
            Core.VfxManager.BroadcastVfx(VfxType.Status_Healing, Vector3.zero, Quaternion.identity, target.EntityID);
            return true;
        }

        // Replay on every client. The dash state still owns movement and invulnerability.
        internal void PlayLeafStorm(VFX.VfxPoolManager pool)
        {
            if(!isActiveAndEnabled || !leafStorm || _storm != null || !Core || !Core.Animator) return;
            _storm = StartCoroutine(Storm(pool));
        }

        private IEnumerator Storm(VFX.VfxPoolManager pool)
        {
            if(!_leaves)
            {
                _leaves = Instantiate(leafStorm, transform, false).GetComponent<ParticleSystem>();
                // The source effect is authored at ground level, the player's pivot is at the waist.
                _leaves.transform.localPosition = Vector3.down * 0.78f;
                _leaves.transform.localScale    = Vector3.one * 0.86f;
                foreach(var particles in _leaves.GetComponentsInChildren<ParticleSystem>())
                {
                    var main = particles.main;
                    main.simulationSpeed = 2.5f;
                    main.startColor      = new Color(0.68f, 1f, 0.32f);
                    var emission = particles.emission;
                    emission.rateOverTimeMultiplier *= 1.6f;
                }
            }
            _leaves.gameObject.SetActive(true);
            _leaves.Simulate(0.65f, true, true);
            _leaves.Play(true);
            pool.PlayVfx(VfxType.LeafHit, transform.position, Quaternion.identity);
            foreach(var part in GetComponentsInChildren<Renderer>())
            {
                if(part.forceRenderingOff || part is not (SkinnedMeshRenderer or MeshRenderer) ||
                   !part.transform.IsChildOf(Core.Animator.transform)) continue;
                part.forceRenderingOff = true;
                _hidden.Add(part);
            }
            yield return new WaitForSeconds(DashDuration);
            RestoreForm();
            pool.PlayVfx(VfxType.LeafHit, transform.position, Quaternion.identity);
        }

        private void RestoreForm()
        {
            foreach(var part in _hidden)
                if(part)
                    part.forceRenderingOff = false;
            _hidden.Clear();
            if(_leaves) _leaves.gameObject.SetActive(false);
            _storm = null;
        }

        protected override void OnDisable()
        {
            GetComponent<CombatBroadcaster>().OnLocalHitCaused -= Blessing;
            GetComponent<HealthController>().OnDeath.RemoveListener(ResetBlessing);
            ResetBlessing();
            RestoreForm();
            base.OnDisable();
        }

        private float WildGrove  => Modified(PerkStat.DruidGroveDamage);
        private float Sap        => Modified(PerkStat.DruidHealPerHit);
        private float Regrowth   => Modified(PerkStat.DruidAllyHeal);
        private float ThornPower => Modified(PerkStat.DruidThornPower, 1.2f);
        private float CastRange  => Modified(PerkStat.DruidCastRange, 24f);
        private float Healing    => Modified(PerkStat.DruidGroveHeal, 0.8f);

        protected override void ConfigureArea(GameObject indicator, SkillType skill)
        {
            if(skill == SkillType.Secondary)
                StyleIndicator(indicator, 6, new Color(.42f, .94f, .12f, .95f));
            else
                base.ConfigureArea(indicator, skill);
        }

        protected override IndicatorData GetIndicatorData(SkillType type) =>
            new IndicatorData { Range = CastRange, Radius = type == SkillType.Secondary ? 5f : 8f };

        protected override void SpawnSecondaryAttack()
        {
            Core.Effect(VfxType.Brambles, LastAimedPosition);
            if(Regrowth > 0f)
                foreach(var ally in Core.Nearby(LastAimedPosition, 5f, true))
                    Core.Apply(ally, DamageType.Heal, Regrowth);
            int hits = 0;
            foreach(var enemy in Core.Nearby(LastAimedPosition, 5f, false))
            {
                hits++;
                Core.Apply(enemy, DamageType.Brambles, Damage * ThornPower);
                Core.VfxManager.BroadcastVfx(VfxType.BriarSnare, Vector3.zero, Quaternion.identity, enemy.EntityID);
            }
            if(Sap > 0f && hits > 0) Core.HealthController.Heal(Mathf.Min(Modified(PerkStat.DruidHealPerHitCap), Sap * hits));
        }

        protected override void SpawnUltimate(SoundType sound) => StartCoroutine(Grove(LastAimedPosition));

        private IEnumerator Grove(Vector3 point)
        {
            Core.Effect(VfxType.Grove, point);
            bool refresh = Core.Perks?.Has(PerkStat.DruidGroveHeal) == true;
            var  delay   = new WaitForSeconds(1f);
            for(int i = 0; i < 6; i++)
            {
                foreach(var ally in Core.Nearby(point, 8f, true))
                {
                    if(ally.CurrentHealth >= ally.MaxHealth) continue;
                    bool isMinion = ally.TryGetComponent<AI.MinionSync>(out var minion);
                    if(isMinion && !minion.IsActive) continue;
                    Core.Apply(ally, DamageType.Heal, Damage * Healing * (isMinion ? 1.25f : 1f));
                    if(refresh && !isMinion && ally != Core.HealthController)
                    {
                        ResetCooldown(SkillType.Mobility);
                        refresh = false;
                    }
                }
                if(WildGrove > 0f)
                    foreach(var enemy in Core.Nearby(point, 8f, false))
                        Core.Apply(enemy, DamageType.SkillArea, WildGrove);
                yield return delay;
            }
        }
    }
}
