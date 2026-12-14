using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using Enums;
using UnityEngine;

namespace Classes
{
    [Serializable]
    public class CharacterStat
    {
        [SerializeField] private float _baseValue;

        public float Value
        {
            get
            {
                if(_isDirty)
                {
                    _lastValue = CalculateFinalValue();
                    _isDirty   = false;
                }
                return _lastValue;
            }
        }

        public event Action<float> OnValueChanged;

        private bool  _isDirty = true;
        private float _lastValue;

        private readonly List<StatModifier>               _statModifiers;
        public readonly  ReadOnlyCollection<StatModifier> StatModifiers;

        public CharacterStat(float baseValue)
        {
            _baseValue     = baseValue;
            _statModifiers = new List<StatModifier>();
            StatModifiers  = _statModifiers.AsReadOnly();
        }

        public void SetBaseValue(float value)
        {
            _baseValue = value;
            _isDirty   = true;
            OnValueChanged?.Invoke(Value);
        }

        public void AddModifier(StatModifier mod)
        {
            _isDirty = true;
            _statModifiers.Add(mod);
            _statModifiers.Sort((a, b) => a.Order.CompareTo(b.Order));
            OnValueChanged?.Invoke(Value);
        }

        public bool RemoveModifier(StatModifier mod)
        {
            if(_statModifiers.Remove(mod))
            {
                _isDirty = true;
                OnValueChanged?.Invoke(Value);
                return true;
            }
            return false;
        }

        public bool RemoveAllModifiersFromSource(object source)
        {
            int removedCount = _statModifiers.RemoveAll(mod => mod.Source == source);
            if(removedCount > 0)
            {
                _isDirty = true;
                OnValueChanged?.Invoke(Value);
                return true;
            }
            return false;
        }

        public void ClearModifiers()
        {
            if(_statModifiers.Count == 0) return;
            _statModifiers.Clear();
            _isDirty = true;
            OnValueChanged?.Invoke(Value);
        }

        private float CalculateFinalValue()
        {
            float finalValue    = _baseValue;
            float sumPercentAdd = 0;

            // 1. Adım: Flat ve PercentAdd Toplamı
            for(int i = 0; i < _statModifiers.Count; i++)
            {
                StatModifier mod = _statModifiers[i];
                if(mod.Type == StatModType.Flat)
                {
                    finalValue += mod.Value;
                }
                else if(mod.Type == StatModType.PercentAdd)
                {
                    sumPercentAdd += mod.Value;
                }
            }

            // Yüzdesel Ekleme (Örn: Base 100 + %10 = 110)
            finalValue *= 1 + sumPercentAdd;

            // 2. Adım: Çarpımsal (PercentMult) - Her biri ayrı ayrı çarpar
            for(int i = 0; i < _statModifiers.Count; i++)
            {
                StatModifier mod = _statModifiers[i];
                if(mod.Type == StatModType.PercentMult)
                {
                    finalValue *= mod.Value;
                }
            }

            // Hassasiyet yuvarlaması (Floating point hataları için)
            return (float)Math.Round(finalValue, 2);
        }
    }
}
