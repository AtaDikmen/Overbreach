using Core.Managers;
using Enums;
using Normal.Realtime;
using UnityEngine;
using VContainer;

namespace Boss
{
    public sealed class GuardianArena : MonoBehaviour
    {
        [SerializeField] private Renderer              inlays;
        private static readonly  int                   BaseColor = Shader.PropertyToID("_BaseColor");
        private static readonly  int                   Emission  = Shader.PropertyToID("_EmissionColor");
        private                  MatchManager          _match;
        private                  Realtime              _room;
        private                  GuardianMech          _guardian;
        private                  MaterialPropertyBlock _colors;

        [Inject]
        public void Construct(MatchManager match, Realtime room)
        {
            _match = match;
            _room  = room;
            if(isActiveAndEnabled) Subscribe();
        }

        private void OnEnable()
        {
            if(_match) Subscribe();
        }

        private void Subscribe()
        {
            _match.OnMatchStateChanged -= OnMatchState;
            _match.OnMatchStateChanged += OnMatchState;
            OnMatchState(_match.CurrentState);
        }

        private void OnDisable()
        {
            if(_match) _match.OnMatchStateChanged -= OnMatchState;
        }

        internal void Adopt(GuardianMech guardian)
        {
            _guardian = guardian;
            if(_guardian) _guardian.ResumeAuthority();
            else OnMatchState(_match.CurrentState);
        }

        private void OnMatchState(MatchState state)
        {
            if(!_room || !_room.connected || !Core.Managers.MatchAuthorityManager.IsHost(_room)) return;
            if(state == MatchState.InGame && !_guardian)
                _guardian = GuardianMech.Spawn(_room, transform.position, transform.rotation);
            else if(state == MatchState.EndGame && _guardian)
            {
                Realtime.Destroy(_guardian.gameObject);
                _guardian = null;
            }
        }

        // Each client derives the arena lighting from the replicated attack state.
        internal void SetLighting(GuardianMech.Phase phase)
        {
            if(!inlays) return;
            if(phase == GuardianMech.Phase.Idle)
            {
                inlays.SetPropertyBlock(null);
                return;
            }

            _colors ??= new MaterialPropertyBlock();
            var color = phase == GuardianMech.Phase.Dead
                ? new Color(0.055f, 0.1f, 0.12f)
                : new Color(1f, 0.105f, 0.025f);
            _colors.SetColor(BaseColor, color);
            _colors.SetColor(Emission, phase == GuardianMech.Phase.Dead ? Color.black : color * 1.65f);
            inlays.SetPropertyBlock(_colors);
        }
    }
}
