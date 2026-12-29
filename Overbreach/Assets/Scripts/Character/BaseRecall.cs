using Core.Managers;
using Enums;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using VFX;

namespace Character
{
    internal sealed class BaseRecall
    {
        private readonly CharacterCore  _hero;
        private readonly GameManager    _game;
        private readonly RecallSettings _settings;
        private          PlayableGraph  _graph;
        private          RecallVortex   _effect;
        private          double         _lastArrival;
        private          bool           _healing;
        internal         bool           Healing => _healing;
        private          int            _interruptedFrame = -1;

        internal BaseRecall(CharacterCore hero, GameManager game)
        {
            _hero     = hero;
            _game     = game;
            _settings = Resources.Load<RecallSettings>("RecallSettings");
        }

        internal void Tick()
        {
            var state    = _hero.Sync?.State;
            var realtime = _hero.RealtimeView.realtime;
            if(state == null || _hero.HealthController.IsDead || !realtime || !realtime.connected)
            {
                Stop();
                return;
            }

            double now = realtime.room.time;
            if(_hero.RealtimeView.isOwnedLocallySelf)
            {
                if(_healing) Heal();
                if(state.recallEnd > 0)
                {
                    if((_hero.IsBot && !_hero.BotRecall) || !CanChannel()) state.recallEnd = 0;
                    else if(now >= state.recallEnd)
                    {
                        state.recallEnd = 0;
                        ReturnToBase(now);
                    }
                }
                else if((_hero.IsBot ? !_healing && _hero.BotRecall : _hero.InputService?.RecallPressed == true) && CanChannel())
                    state.recallEnd = now + _settings.duration;
            }
            else _healing = false;

            // Late joiners see the same phase without replaying a one-shot event.
            SetVisuals(state.recallEnd > 0 && state.recallEnd > now, now - state.recallEnd + _settings.duration);

            // A cancelled channel also clears recallEnd. Only a confirmed arrival gets a burst.
            if(state.recallArrival > _lastArrival)
            {
                _lastArrival = state.recallArrival;
                if(now - _lastArrival > 0.6) return;
                if(_settings.intensified) HeroPulse.Transit(state.recallFrom, state.recallTo, true);
                if(_hero.AudioPool)
                    _hero.AudioPool.PlayLocalSound(SoundType.Sfx_RecallArrival, state.recallTo);
            }
        }

        private bool CanChannel() =>
            _game != null && _hero.PlayerTeam != Team.Neutral &&
            _interruptedFrame != Time.frameCount && _hero.StateMachine.CanRecall &&
            _hero.CombatSystem.CanRecall && (_hero.IsBot || Cursor.lockState == CursorLockMode.Locked) && Time.timeScale > 0;

        private void ReturnToBase(double now)
        {
            var spawn = _game.GetTeamSpawn(_hero.PlayerTeam, (uint)_hero.ParticipantId);
            if(!spawn) return;

            var controller = _hero.CharacterController;
            var state      = _hero.Sync.State;
            state.recallFrom   = _hero.transform.position;
            state.recallTo     = spawn.position;
            controller.enabled = false;
            _hero.transform.SetPositionAndRotation(spawn.position, spawn.rotation);
            controller.enabled = true;
            Physics.SyncTransforms();
            state.recallArrival = now;
            _healing            = true;
        }

        private void Heal()
        {
            var health = _hero.HealthController;
            if(_hero.IsBot && (health.CurrentHealth >= health.MaxHealth || !_hero.BotRecall))
            {
                _healing = false;
                return;
            }
            if(health.CurrentHealth < health.MaxHealth)
                health.Heal(health.MaxHealth * _settings.healthFractionPerSecond * Time.deltaTime);
        }

        internal void Stop()
        {
            _interruptedFrame = Time.frameCount;
            _healing          = false;
            if(_hero.Sync && _hero.Sync.State != null && _hero.RealtimeView.isOwnedLocallySelf)
                _hero.Sync.State.recallEnd = 0;
            SetVisuals(false, 0);
        }

        private void SetVisuals(bool active, double elapsed)
        {
            if(!active)
            {
                if(_graph.IsValid()) _graph.Destroy();
                _effect?.Stop();
                _effect = null;
                return;
            }
            _effect ??= new RecallVortex(_hero, _settings, (float)elapsed);
            _effect.Sample(Mathf.Clamp01((float)elapsed / _settings.duration));
            if(_graph.IsValid()) return;
            _graph = PlayableGraph.Create("Base Recall");
            var clip = AnimationClipPlayable.Create(_graph, _settings.animationClip);
            clip.SetTime(elapsed);
            var output = AnimationPlayableOutput.Create(_graph, "Recall", _hero.Animator);
            output.SetSourcePlayable(clip);
            _graph.Play();
        }
    }
}
