using System.Collections;
using Enums;
using Core.Managers;
using TowerSystem;
using UnityEngine;

namespace Character.Combat
{
    public sealed class EngineerCombat : CasterCombat
    {
        [SerializeField] private GameObject[]    exhausts;
        [SerializeField] private TrailRenderer[] jetTrails;
        private                  float           _sentryUntil, _boostUntil, _nextScan;
        private                  TowerController _closest;
        private                  Collider[]      _nearby;
        internal                 int             SentrySeconds => Mathf.CeilToInt(Mathf.Max(0, _sentryUntil - Time.time));

        protected override void StartMobilityAnimation()
        {
            Core.Animator.SetBool(Core.StateMachine.AnimIDIsGrounded, false);
            Core.Animator.SetTrigger(Core.StateMachine.AnimIDJump);
        }

        // A ledge can leave the character airborne after thrust has ended.
        internal void WaitForLanding() => StartCoroutine(LandAfterBoost());

        private IEnumerator LandAfterBoost()
        {
            float deadline = Time.time + 2f;
            while(Time.time < deadline && !Core.HealthController.IsDead)
            {
                if(Core.CharacterController.isGrounded)
                {
                    var bounds = Core.CharacterController.bounds;
                    Core.Effect(VfxType.JetPulse, bounds.center - Vector3.up * bounds.extents.y);
                    Core.StateMachine.PulseCamera(.5f);
                    yield break;
                }
                yield return null;
            }
        }

        internal void IgniteBoots()
        {
            _boostUntil = Time.time + DashDuration;
            foreach(var trail in jetTrails)
            {
                trail.Clear();
                trail.emitting = true;
            }
            foreach(var jet in exhausts) jet.SetActive(true);
        }

        private void StopBoost()
        {
            _boostUntil = 0;
            foreach(var jet in exhausts) jet.SetActive(false);
            foreach(var trail in jetTrails) trail.emitting = false;
        }

        protected override void OnDisable()
        {
            _closest     = null;
            _sentryUntil = 0;
            if(_boostUntil > 0) StopBoost();
            base.OnDisable();
        }

        protected override void Update()
        {
            base.Update();
            if(_boostUntil > 0)
            {
                if(Time.time >= _boostUntil || Core.HealthController.IsDead) StopBoost();
                else
                {
                    float thrust = Mathf.Clamp01((_boostUntil - Time.time) / DashDuration);
                    foreach(var jet in exhausts)
                        jet.transform.localScale = new Vector3(1.4f, 1f + thrust * 2f + .2f * Mathf.Sin(Time.time * 80f), 1.4f);
                }
            }
            if(!Core || !Core.IsInitialized || Time.time < _nextScan) return;
            _nextScan = Time.time + .2f;
            _closest  = null;
            if(Core.HealthController.IsDead || Core.PlayerTeam == Team.Neutral) return;

            const float range  = 10f;
            float       best   = range * range;
            var         center = transform.position;
            int         count  = TowerOverlap.Query(center, range, Physics.AllLayers, ref _nearby);
            for(int i = 0; i < count; i++)
            {
                var tower = _nearby[i].GetComponentInParent<TowerController>();
                if(!tower || !tower.CanInteract(Core.PlayerTeam)) continue;
                float distance = (tower.transform.position - center).sqrMagnitude;
                if(distance > best) continue;
                _closest = tower;
                best     = distance;
            }
        }

        // The tower owner evaluates the aura once, even when several engineers are in range.
        internal static bool IsOverclocked(TowerController tower)
        {
            var players = PlayerRegistry.Players;
            for(int i = 0; i < players.Count; i++)
            {
                var hero = players[i];
                if(hero && hero.IsInitialized && !hero.HealthController.IsDead &&
                   hero.CombatSystem is EngineerCombat engineer && engineer.isActiveAndEnabled &&
                   engineer._closest == tower && tower.CanInteract(hero.PlayerTeam)) return true;
            }
            return false;
        }

        private       float Arc       => Modified(PerkStat.EngineerArcFraction);
        private       float Service   => Modified(PerkStat.EngineerMinionHeal);
        private       float Repair    => Modified(PerkStat.EngineerRepairPower, 2f);
        private       float Pulse     => Modified(PerkStat.EngineerPulsePower, 1.45f);
        private       float CastRange => Modified(PerkStat.EngineerCastRange, 22f);
        private const float SentryDuration = 14f;
        private const int   BaseShots      = 19;
        private       int   Shots => Mathf.Max(1, Mathf.RoundToInt(Modified(PerkStat.EngineerShots, BaseShots)));

        protected override void ConfigureArea(GameObject indicator, SkillType skill)
        {
            if(skill == SkillType.Ultimate)
                StyleIndicator(indicator, 4, new Color(.08f, .85f, 1f, .92f));
            else
                base.ConfigureArea(indicator, skill);
        }

        protected override IndicatorData GetIndicatorData(SkillType type) =>
            new IndicatorData { Range = CastRange, Radius = type == SkillType.Secondary ? 5f : 12f };

        protected override void SpawnSecondaryAttack()
        {
            Core.Effect(VfxType.Repair, LastAimedPosition);
            foreach(var ally in Core.Nearby(LastAimedPosition, 5f, true, true))
                if(ally.TryGetComponent<TowerSync>(out _))
                    Core.Apply(ally, DamageType.Heal, Damage * Repair);
                else if(Service > 0f && ally.TryGetComponent<AI.MinionSync>(out _))
                    Core.Apply(ally, DamageType.Heal, Service);
            foreach(var enemy in Core.Nearby(LastAimedPosition, 5f, false))
                Core.Apply(enemy, DamageType.SkillArea, Damage * Pulse);
        }

        protected override void SpawnUltimate(SoundType sound) => StartCoroutine(Sentry(LastAimedPosition));

        private IEnumerator Sentry(Vector3 point)
        {
            int   owner = Core.HealthController.EntityID;
            float start = Time.time;
            _sentryUntil = start + SentryDuration;
            Core.VfxManager.BroadcastVfx(VfxType.Sentry, point, Quaternion.identity, owner);
            var origin = point + Vector3.up * 1.8f;
            int shots  = Shots;
            // Fire immediately, then keep the original 0.75s cadence (0.5s with Rapid Coil).
            float interval = shots == BaseShots ? .75f : SentryDuration / shots;
            for(int i = 0; i < shots && Time.time < _sentryUntil; i++)
            {
                var enemy = Core.NearestEnemy(origin, 12f, prioritizeHeroes: shots > BaseShots);
                if(enemy)
                {
                    Core.VfxManager.BroadcastSentryShot(owner, origin, enemy.transform.position + Vector3.up, 0);
                    Core.Apply(enemy, DamageType.SkillTargeted, Damage * 0.68f);
                    if(Arc > 0f)
                    {
                        var second = Core.NearestEnemy(origin, 12f, enemy);
                        if(second)
                        {
                            Core.VfxManager.BroadcastSentryShot(owner, origin, second.transform.position + Vector3.up, 1);
                            Core.Apply(second, DamageType.SkillTargeted, Damage * 0.68f * Arc);
                        }
                    }
                }
                if(i + 1 == shots) yield break;
                float next = start + interval * (i + 1);
                while(Time.time < next) yield return null;
            }
        }
    }
}
