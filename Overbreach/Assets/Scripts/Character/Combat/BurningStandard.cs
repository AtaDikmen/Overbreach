using System.Collections.Generic;
using Enums;
using UnityEngine;
using VFX;

namespace Character.Combat
{
    // Only the caster deals damage. Every peer reconstructs the field from room time.
    internal sealed class BurningStandard
    {
        private const    double                                                   Duration = 5, Interval = 0.5;
        private readonly Dictionary<int, (HealthController target, double until)> _burns   = new();
        private readonly List<int>                                                _expired = new();
        private          double                                                   _visibleEnd, _nextTick;
        private          float                                                    _damage;
        private          StandardView                                             _view;

        public void Plant(CharacterCore hero, Vector3 point, float radius, float power)
        {
            var state = hero.Sync.State;
            _nextTick            = hero.RealtimeView.realtime.room.time;
            _damage              = power * 0.35f;
            state.bannerPosition = point;
            state.bannerRadius   = radius;
            state.bannerEnd      = _nextTick + Duration;
        }

        public void Tick(CharacterCore hero)
        {
            var state = hero.Sync.State;
            if(state.bannerEnd <= 0) return;
            double now = hero.RealtimeView.realtime.room.time;
            if(now < state.bannerEnd && _visibleEnd != state.bannerEnd)
            {
                _visibleEnd = state.bannerEnd;
                _view = StandardView.Create(state.bannerPosition, state.bannerRadius, hero.PlayerTeam,
                    (float)(state.bannerEnd - now));
            }
            if(!hero.RealtimeView.isOwnedLocallySelf || _damage <= 0 || now < _nextTick) return;
            if(now < state.bannerEnd)
            {
                foreach(var enemy in hero.Nearby(state.bannerPosition, state.bannerRadius, false))
                {
                    var delta = enemy.transform.position - state.bannerPosition;
                    if(delta.x * delta.x + delta.z * delta.z > state.bannerRadius * state.bannerRadius) continue;
                    _burns[enemy.EntityID] = (enemy, _nextTick + 1);
                }
            }
            _expired.Clear();
            foreach(var pair in _burns)
            {
                var (target, until) = pair.Value;
                if(!target || !target.isActiveAndEnabled || target.EntityID != pair.Key || target.IsDead ||
                   _nextTick > until || now > until + Interval) _expired.Add(pair.Key);
                else hero.Apply(target, DamageType.Burn, _damage);
            }
            foreach(int id in _expired) _burns.Remove(id);
            _nextTick += Interval;
            if(now >= state.bannerEnd && _burns.Count == 0) _damage = 0;
        }

        public void Clear()
        {
            if(_view) Object.Destroy(_view.gameObject);
            _burns.Clear();
            _visibleEnd = 0;
            _damage     = 0;
        }
    }
}
