using System.Collections.Generic;
using UnityEngine;

namespace Classes
{
    /// <summary>
    /// Karakterlerin düşmanlar üzerinde bıraktığı pasif yükleri (Stack) yöneten esnek modül.
    /// Her class kendi Combat scripti içinde bunu oluşturup kullanabilir.
    /// </summary>
    public class CombatMarkTracker
    {
        private float _duration;
        private int   _maxStacks;

        private Dictionary<int, TrackedMark> _marks = new Dictionary<int, TrackedMark>();

        public CombatMarkTracker(float duration, int maxStacks = 5)
        {
            _duration  = duration;
            _maxStacks = maxStacks;
        }

        public Dictionary<int, TrackedMark>.Enumerator GetEnumerator() => _marks.GetEnumerator();

        public bool HasActiveMarks()
        {
            foreach(var mark in _marks.Values)
                if(mark.ExpireTime > Time.time)
                    return true;
            return false;
        }

        public bool HasMark(int targetId) =>
            _marks.TryGetValue(targetId, out var mark) && mark.ExpireTime > Time.time;

        public int AddMark(int targetId)
        {
            if(_marks.TryGetValue(targetId, out var mark))
            {
                mark.Stacks     = mark.ExpireTime > Time.time ? Mathf.Min(mark.Stacks + 1, _maxStacks) : 1;
                mark.ExpireTime = Time.time + _duration;
                return mark.Stacks;
            }
            else
            {
                _marks[targetId] = new TrackedMark { Stacks = 1, ExpireTime = Time.time + _duration };
                return 1;
            }
        }

        /// <summary> Belirli bir hedefteki tüm yükleri tüketir ve kaç yük olduğunu döndürür. </summary>
        public int ConsumeMarks(int targetId)
        {
            if(_marks.TryGetValue(targetId, out var mark))
            {
                int stacks = mark.Stacks;
                _marks.Remove(targetId);
                return stacks;
            }
            return 0;
        }

        /// <summary> Yükü olan TÜM hedeflerin yüklerini tüketir ve Dictionary olarak (TargetID -> Stacks) döndürür. </summary>
        public Dictionary<int, int> ConsumeAllMarks()
        {
            var consumed = new Dictionary<int, int>();
            foreach(var kvp in _marks)
            {
                consumed.Add(kvp.Key, kvp.Value.Stacks);
            }
            _marks.Clear();
            return consumed;
        }

        /// <summary> Ölen hedefleri temizlemek için kullanılır </summary>
        public void RemoveTarget(int targetId)
        {
            _marks.Remove(targetId);
        }

        public List<int> UpdateAndGetExpired()
        {
            var expiredTargets = new List<int>();
            if(_marks.Count == 0) return expiredTargets;

            float currentTime = Time.time;

            foreach(var kvp in _marks)
            {
                if(currentTime >= kvp.Value.ExpireTime)
                    expiredTargets.Add(kvp.Key);
            }

            foreach(var id in expiredTargets)
                _marks.Remove(id);

            return expiredTargets;
        }

        /// <summary> Zamanı dolan yükleri temizlemek için Update içinde çağrılmalıdır. </summary>
        public void Update()
        {
            if(_marks.Count == 0) return;

            var   expiredTargets = new List<int>();
            float currentTime    = Time.time;

            foreach(var kvp in _marks)
            {
                if(currentTime >= kvp.Value.ExpireTime)
                    expiredTargets.Add(kvp.Key);
            }

            foreach(var id in expiredTargets)
            {
                _marks.Remove(id);
            }
        }
    }

    public class TrackedMark
    {
        public int   Stacks;
        public float ExpireTime;
    }
}
