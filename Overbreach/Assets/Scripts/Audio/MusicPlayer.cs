using Boss;
using Character;
using Character.Combat;
using Core.Data;
using Core.Managers;
using Enums;
using Nexus;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Audio
{
    public sealed class MusicPlayer : MonoBehaviour
    {
        private SoundDB     _database;
        private AudioSource _current, _previous;
        private SoundType   _track;
        private bool        _inGame,      _finished,       _inLobby;
        private float       _combatUntil, _guardianUntil,  _nexusUntil;
        private float       _fade,        _previousVolume, _targetVolume;

        public void Initialize(SoundDB database)
        {
            _database = database;
            _current  = CreateSource();
            _previous = CreateSource();
            SetScene(SceneManager.GetActiveScene());
        }

        private AudioSource CreateSource()
        {
            var source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake  = false;
            source.spatialBlend = 0f;
            source.priority     = 32;
            source.volume       = 0f;
            return source;
        }

        private void OnEnable()
        {
            SceneManager.activeSceneChanged       += SceneChanged;
            CombatBroadcaster.OnGlobalDamageEvent += OnDamage;
        }

        private void OnDisable()
        {
            SceneManager.activeSceneChanged       -= SceneChanged;
            CombatBroadcaster.OnGlobalDamageEvent -= OnDamage;
        }

        private void SceneChanged(Scene oldScene, Scene next) => SetScene(next);

        private void SetScene(Scene scene)
        {
            _inGame      = scene.name == "Game";
            _finished    = _inLobby       = false;
            _combatUntil = _guardianUntil = _nexusUntil = 0f;
        }

        public void SetLobby(bool visible) => _inLobby = visible;

        public void PlayResult(bool won)
        {
            _finished = true;
            Play(won ? SoundType.Music_Victory : SoundType.Music_Defeat);
        }

        private void OnDamage(int attackerId, int targetId, float damage, bool critical, DamageType type)
        {
            if(!_inGame || _finished || damage <= 0f) return;
            var target = EntityRegistry.GetTransform(targetId);
            if(!target) return;

            float now = Time.unscaledTime;
            if(target.TryGetComponent<NexusController>(out _))
            {
                _nexusUntil = now + 18f;
                return;
            }

            var attacker = EntityRegistry.GetTransform(attackerId);
            if(!attacker) return;
            var victim = target.GetComponent<CharacterCore>();
            var hero   = attacker.GetComponent<CharacterCore>();
            if(hero && victim)
            {
                if(hero.PlayerTeam != victim.PlayerTeam && (hero.IsLocalHuman || victim.IsLocalHuman))
                    _combatUntil = now + 10f;
            }
            else if((hero && hero.IsLocalHuman && target.TryGetComponent<GuardianMech>(out _)) ||
                    (victim && victim.IsLocalHuman && attacker.TryGetComponent<GuardianMech>(out _)))
                _guardianUntil = now + 12f;
        }

        private SoundType SelectTrack()
        {
            if(!_inGame) return _inLobby ? SoundType.Music_Lobby : SoundType.Music_MainMenu;
            float now = Time.unscaledTime;
            if(now < _nexusUntil) return SoundType.Music_Nexus;
            if(now < _guardianUntil) return SoundType.Music_Guardian;
            if(now < _combatUntil) return SoundType.Music_Combat;
            return SoundType.Music_Lanes;
        }

        private void Update()
        {
            if(!_finished) Play(SelectTrack());
            if(_fade >= 1f) return;

            _fade            = Mathf.MoveTowards(_fade, 1f, Time.unscaledDeltaTime / (_finished ? 0.35f : 1.5f));
            _current.volume  = _targetVolume * _fade;
            _previous.volume = _previousVolume * (1f - _fade);
            if(_fade >= 1f)
            {
                _previous.Stop();
                _previous.clip = null;
            }
        }

        private void Play(SoundType track)
        {
            if(track == _track) return;
            var entry = _database.GetEntry(track);
            if(entry?.Clips == null || entry.Clips.Length == 0 || !entry.Clips[0]) return;

            // Keep the louder source audible if a new cue interrupts a crossfade.
            if(_current.volume >= _previous.volume)
                (_current, _previous) = (_previous, _current);

            _track          = track;
            _fade           = 0f;
            _previousVolume = _previous.volume;
            _targetVolume   = entry.VolumeRange.x;
            _current.Stop();
            _current.clip                  = entry.Clips[0];
            _current.outputAudioMixerGroup = entry.MixerGroup;
            _current.loop                  = entry.IsLoop;
            _current.volume                = 0f;
            _current.Play();
        }
    }
}
