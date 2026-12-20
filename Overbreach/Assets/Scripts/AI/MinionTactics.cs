using System.Collections.Generic;
using Enums;
using UnityEngine;

namespace AI
{
    public static class MinionTactics
    {
        public const float AggroRadius   = 8f;
        public const float FocusDuration = 2f;
        public const float AggroCooldown = 4f;

        public const float CommandRadius = 8f;
        public const float RageThreshold = 0.30f;

        public static float Priority(MinionType role, MinionAttackType attack, bool flying, bool special) =>
            role switch
            {
                MinionType.Sharpshooter when flying => 60f,
                MinionType.Sharpshooter when special => 30f,
                MinionType.Assassin when attack == MinionAttackType.Ranged => 30f,
                _ => 0f
            };

        public static bool CanDefend(MinionType type, float attackerDistance, float victimDistance) =>
            type is MinionType.Fighter or MinionType.Mage or MinionType.Caraxes &&
            attackerDistance <= AggroRadius && victimDistance <= AggroRadius;

        public static bool ShouldRetreat(MinionType type, float nearestThreat) =>
            type == MinionType.Mage && nearestThreat < 3.5f;

        public static Vector3 FighterApproach(Vector3 position, Vector3 surface, Vector3? slot, float range)
        {
            var towards = surface - position;
            if(towards.sqrMagnitude <= range * range) return position;
            if(!slot.HasValue) return surface;
            var step = slot.Value - position;
            return Vector3.Dot(step, towards) > 0f && (slot.Value - surface).sqrMagnitude < towards.sqrMagnitude
                ? slot.Value : surface;
        }

        public static Vector3 MagePosition(Vector3 position, Vector3 surface, Vector3? frontLine, float range)
        {
            var away = position - surface;
            away.y = 0;
            if(frontLine.HasValue)
            {
                var behind = frontLine.Value - surface;
                behind.y = 0;
                if(behind.sqrMagnitude > 0.01f && Vector3.Dot(behind.normalized, away.normalized) > 0.85f)
                    away = behind;
            }
            return surface + away.normalized * (range * 0.87f);
        }

        public static float AllyScore(MinionType type,     float healthRatio, int nearbyWounded,
            float                                distance, bool  current)
        {
            float role    = type == MinionType.Golem ? 35f : type == MinionType.Caraxes ? 15f : 0f;
            float urgency = (1f - healthRatio) * 25f + (healthRatio < 0.3f ? 40f : 0f);
            return role + urgency + Mathf.Min(3, nearbyWounded) * 15f
                - distance * 1.3f + (current ? 10f : 0f);
        }

        public static float EnemyScore(MinionType role, bool flying, float distance) =>
            (role == MinionType.Mage && flying ? 6f : 0f) - distance;

        // Directions are unit vectors on the ground plane. Always keep the primary target in view.
        public static Vector3 BestCone(Vector3 primary, List<Vector3> directions, float angle)
        {
            float half      = angle * 0.5f;
            float threshold = Mathf.Cos(half * Mathf.Deg2Rad) - 0.0001f;
            int   best      = -1;
            var   result    = primary;
            for(int i = 0; i <= 12; i++)
            {
                float offset = ((i + 1) / 2) * (half / 6f) * (i % 2 == 0 ? 1 : -1);
                var   axis   = Quaternion.AngleAxis(offset, Vector3.up) * primary;
                int   hits   = 0;
                foreach(var dir in directions)
                    if(Vector3.Dot(axis, dir) >= threshold)
                        hits++;
                if(hits <= best) continue;
                best   = hits;
                result = axis;
            }
            return result;
        }
    }

    // One table per match. Slot indices are world-relative so turning targets do not drag the ring.
    public sealed class AttackSlots
    {
        private readonly Dictionary<int, int> _masks = new();

        public bool Full(int id, int count) =>
            _masks.TryGetValue(id, out int mask) && mask == (1 << count) - 1;

        public int Reserve(int id, int count, Vector3 approach)
        {
            _masks.TryGetValue(id, out int mask);
            int   slot = -1;
            float best = float.NegativeInfinity;
            for(int i = 0; i < count; i++)
            {
                if((mask & (1 << i)) != 0) continue;
                float score = Vector3.Dot(Direction(i, count), approach);
                if(score <= best) continue;
                best = score;
                slot = i;
            }
            if(slot >= 0) _masks[id] = mask | (1 << slot);
            return slot;
        }

        public static Vector3 Direction(int slot, int count) =>
            Quaternion.AngleAxis(360f * slot / count, Vector3.up) * Vector3.forward;

        public void Release(int id, int slot)
        {
            if(slot < 0 || !_masks.TryGetValue(id, out int mask)) return;
            mask &= ~(1 << slot);
            if(mask == 0) _masks.Remove(id);
            else _masks[id] = mask;
        }
    }
}
