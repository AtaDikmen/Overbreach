using System;
using System.Collections.Generic;
using System.Threading;
using Classes;
using Cysharp.Threading.Tasks;
using Enums;
using Normal.Realtime;
using UnityEngine;

namespace Stats
{
    [RequireComponent(typeof(RealtimeView))]
    [RequireComponent(typeof(StatsController))]
    public class StatusEffectController : MonoBehaviour
    {
        private StatsController _stats;
        private RealtimeView    _realtimeView;

        private readonly Dictionary<StatusEffectType, CancellationTokenSource> _activeEffects = new();

        private float _burnUntil;
        public bool HasEffect(StatusEffectType type) => type == StatusEffectType.Burn
            ? Time.time < _burnUntil : _activeEffects.ContainsKey(type);

        // Damage ticks come from the caster so attribution and assists use the usual hit stream.
        public void RefreshBurn()
        {
            if(!HasEffect(StatusEffectType.Burn)) VFX.HeroPulse.Ignite(transform);
            _burnUntil = Time.time + 0.6f;
        }

        private void OnDisable() => _burnUntil = 0;

        private void Awake()
        {
            _stats        = GetComponent<StatsController>();
            _realtimeView = GetComponent<RealtimeView>();
        }

        /// <summary>
        /// Hedefe süreli bir statü efekti uygular. Eğer efekt zaten aktifse süresini yeniler.
        /// </summary>
        public void ApplyEffect(StatusEffectType effectType, List<(StatType statType, StatModifier modifier)> modifiers, float duration)
        {
            if(!_realtimeView.isOwnedLocallySelf) return;

            if(_activeEffects.TryGetValue(effectType, out var existingCts))
            {
                existingCts.Cancel();
                existingCts.Dispose();
                _activeEffects.Remove(effectType);

                foreach(var modPair in modifiers)
                {
                    _stats.RemoveAllModifiersFromSource(modPair.statType, modPair.modifier.Source);
                }
            }

            foreach(var modPair in modifiers)
            {
                _stats.AddModifier(modPair.statType, modPair.modifier);
            }

            var cts = new CancellationTokenSource();
            _activeEffects.Add(effectType, cts);

            ProcessEffectRoutineAsync(effectType, modifiers, duration, cts).Forget();
        }

        private async UniTaskVoid ProcessEffectRoutineAsync(StatusEffectType effectType, List<(StatType statType, StatModifier modifier)> modifiers, float duration, CancellationTokenSource cts)
        {
            try
            {
                await UniTask.Delay(TimeSpan.FromSeconds(duration), cancellationToken: cts.Token);

                RemoveEffectInternal(effectType, modifiers);
            }
            catch(OperationCanceledException)
            {
                // Efekt refresh edildiği için UniTask iptal edildi.
                // Temizleme işlemi ApplyEffect içerisinde yapıldığı için burada eylemsiz kalıyoruz.
            }
            finally
            {
                cts?.Dispose();
            }
        }

        /// <summary>
        /// Bir efekti süresi dolmadan manuel olarak silmek için kullanılır (Örn: Cleanse yetenekleri).
        /// </summary>
        public void RemoveEffect(StatusEffectType effectType, object sourceReference)
        {
            if(!_realtimeView.isOwnedLocallySelf) return;

            if(_activeEffects.TryGetValue(effectType, out var cts))
            {
                cts.Cancel();
                cts.Dispose();
                _activeEffects.Remove(effectType);
            }

            foreach(StatType stat in Enum.GetValues(typeof(StatType)))
            {
                _stats.RemoveAllModifiersFromSource(stat, sourceReference);
            }
        }

        private void RemoveEffectInternal(StatusEffectType effectType, List<(StatType statType, StatModifier modifier)> modifiers)
        {
            foreach(var modPair in modifiers)
            {
                _stats.RemoveModifier(modPair.statType, modPair.modifier);
            }

            _activeEffects.Remove(effectType);
        }

        public void ResetForPool()
        {
            _burnUntil = 0;
            CancelTimers();
            _stats.ClearModifiers();
        }

        private void OnDestroy() => CancelTimers();

        private void CancelTimers()
        {
            foreach(var cts in _activeEffects.Values)
            {
                cts.Cancel();
                cts.Dispose();
            }
            _activeEffects.Clear();
        }
    }
}
