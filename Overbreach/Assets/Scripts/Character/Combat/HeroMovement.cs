using Core.Managers;
using Enums;
using UnityEngine;

namespace Character.Combat
{
    internal static class HeroMovement
    {
        public static CharacterCore Target(this CharacterCore caster, float range)
        {
            var camera = caster.MainCameraTransform;
            if((!caster.IsBot && !camera) || caster.PlayerTeam == Team.Neutral) return null;
            var           origin  = caster.IsBot ? caster.transform.position : camera.position;
            var           forward = caster.IsBot ? Vector3.ProjectOnPlane(caster.BotAimPoint - origin, Vector3.up).normalized : camera.forward;
            CharacterCore result  = null;
            float         best    = 0.97f;
            foreach(var hero in PlayerRegistry.Players)
            {
                if(!hero || !hero.IsInitialized || hero.PlayerTeam == Team.Neutral || hero.PlayerTeam == caster.PlayerTeam ||
                   hero.HealthController.IsDead || hero.CombatSystem.IsInvulnerable ||
                   hero.CombatSystem is AssassinCombat { Hidden: true }) continue;
                var delta                = hero.transform.position - caster.transform.position;
                var sight                = hero.transform.position + Vector3.up * 0.3f - origin;
                if(caster.IsBot) sight.y = 0f;
                float score              = Vector3.Dot(forward, sight.normalized);
                if(score <= best || delta.magnitude > range ||
                   Vector3.Cross(forward, sight).magnitude > 1.6f ||
                   ProjectileAim.WorldHit(new Ray(caster.transform.position + Vector3.up * 0.3f, delta),
                       delta.magnitude, 0.1f, caster.transform, caster.PlayerTeam, out _)) continue;
                result = hero;
                best   = score;
            }
            return result;
        }

        public static bool Ground(Vector3 point, out Vector3 landing)
        {
            landing = default;
            if(!Physics.Raycast(point + Vector3.up * 2, Vector3.down, out var hit, 6, 1 << 9,
                   QueryTriggerInteraction.Ignore) || hit.normal.y < 0.71f) return false;
            // All playable prefabs have a two metre capsule centred on the root.
            landing = hit.point + Vector3.up * 1.06f;
            foreach(var collider in Physics.OverlapCapsule(landing - Vector3.up * 0.5f, landing + Vector3.up * 0.5f,
                        0.49f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                if(!collider.GetComponentInParent<CharacterCore>())
                    return false;
            return true;
        }

        public static bool Warp(this CharacterCore hero, Vector3 point)
        {
            if(!hero.RealtimeView.isOwnedLocallySelf || hero.HealthController.IsDead || !Ground(point, out var landing)) return false;
            var  controller = hero.CharacterController;
            bool enabled    = controller.enabled;
            controller.enabled      = false;
            hero.transform.position = landing;
            controller.enabled      = enabled;
            return true;
        }

        public static void Blink(this CharacterCore hero, Vector3 direction, float distance)
        {
            var start = hero.transform.position;
            var ray   = new Ray(start, direction);
            if(ProjectileAim.WorldHit(ray, distance, 0.5f, hero.transform, hero.PlayerTeam, out var hit))
                distance = hit.distance - 0.1f;
            for(; distance > 0.5f; distance -= 0.5f)
                if(hero.Warp(start + ray.direction * distance))
                    break;
        }
    }
}
