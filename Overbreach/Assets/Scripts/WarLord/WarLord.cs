using Audio;
using Character;
using Core;
using Core.Data;
using Core.Managers;
using Cysharp.Threading.Tasks;
using Enums;
using Interfaces;
using UI;
using UI.Modals;
using UnityEngine;
using VContainer;
using VContainer.Unity;

namespace WarLord
{
    [RequireComponent(typeof(AudioSource), typeof(Animator))]
    public class WarLord : MonoBehaviour, IInteractable
    {
        [SerializeField] private Team      tableTeam;
        [SerializeField] private float     minIdleTime = 45f;
        [SerializeField] private float     maxIdleTime = 75f;
        [SerializeField] private AudioClip golemLine;
        [SerializeField] private WarTable  table;

        [Inject] private UIManager        _uiManager;
        [Inject] private EconomyManager   _economy;
        [Inject] private MinionDB         _minions;
        [Inject] private AudioPoolManager _audio;

        private AudioSource   _voice;
        private Animator      _animator;
        private CharacterCore _visitor;
        private AudioClip     _lastIdle, _lastGreeting;
        private float         _nextIdle, _gestureEnd, _greetAt;
        private Transform     _head;
        private Vector2       _gaze = new(0, 19);
        private Vector2       _gazeVelocity;
        // On the Warlock rig the face points along local +Y and the crown along -X.
        private static readonly Quaternion HeadOffset =
            Quaternion.Inverse(Quaternion.LookRotation(Vector3.up, Vector3.left));
        private bool _pendingGolem, _saidGolem, _pendingGreeting;

        private void Awake()
        {
            _animator           = GetComponent<Animator>();
            _head               = _animator.GetBoneTransform(HumanBodyBones.Head);
            _voice              = GetComponent<AudioSource>();
            _voice.spatialBlend = 1;
            _voice.rolloffMode  = AudioRolloffMode.Linear;
            _voice.minDistance  = 5;
            _voice.maxDistance  = 20;
            _voice.playOnAwake  = false;
        }

        private void Start()
        {
            var scope = LifetimeScope.Find<GameLifetimeScope>();
            if(scope) scope.Container.Inject(this);
            if(table) table.Initialize(tableTeam);
            ResetIdleTimer();
        }

        private void Update()
        {
            var   target      = _visitor;
            float closest     = 5f * 5f;
            bool  localNearby = false;
            var   players     = PlayerRegistry.Players;
            for(int i = 0; i < players.Count; i++)
            {
                var player = players[i];
                if(!player || !player.IsInitialized || player.HealthController.IsDead) continue;
                var   offset   = player.transform.position - transform.position;
                float distance = offset.sqrMagnitude;
                if(player.IsLocalHuman)
                {
                    if(table && distance < 225f) table.Refresh();
                    localNearby = distance < 100f;
                }
                if(_visitor || distance >= closest || Vector3.Dot(transform.forward, offset) <= 0) continue;
                closest = distance;
                target  = player;
            }

            UpdateGaze(target ? target.transform.position : (Vector3?)null, Time.deltaTime);
            if(_animator.layerCount > 1)
            {
                float weight = Time.time < _gestureEnd ? .85f : 0;
                _animator.SetLayerWeight(1, Mathf.MoveTowards(_animator.GetLayerWeight(1), weight, Time.deltaTime * 3));
            }

            if(!_visitor && !localNearby) _pendingGolem = false;
            if(_voice.isPlaying || !_audio) return;
            if(_pendingGolem)
            {
                Speak(golemLine);
                _saidGolem       = true;
                _pendingGreeting = _pendingGolem = false;
            }
            else if(_visitor && _pendingGreeting && Time.time >= _greetAt)
            {
                Speak(PickLine(SoundType.Warlord_OnInteract, ref _lastGreeting));
                _pendingGreeting = false;
            }
            else if(!_visitor && localNearby && Time.time >= _nextIdle)
            {
                Speak(PickLine(SoundType.WarLord_Idle, ref _lastIdle));
                ResetIdleTimer();
            }
        }

        private void UpdateGaze(Vector3? visitorPosition, float deltaTime)
        {
            if(!_head) return;
            var desired = new Vector2(0, 19); // Resting gaze on the table.
            if(visitorPosition.HasValue)
            {
                var eyeLine = visitorPosition.Value + Vector3.up * 1.5f;
                var offset  = transform.InverseTransformDirection(eyeLine - _head.position);
                if(offset.z > 0)
                {
                    float distance = Mathf.Max(1f, new Vector2(offset.x, offset.z).magnitude);
                    float yaw      = Mathf.Atan2(offset.x, offset.z) * Mathf.Rad2Deg;
                    float pitch    = Mathf.Atan2(-offset.y, distance) * Mathf.Rad2Deg;
                    desired = new Vector2(Mathf.Clamp(yaw, -35, 35), Mathf.Clamp(pitch, 4, 14));
                }
            }
            _gaze = Vector2.SmoothDamp(_gaze, desired, ref _gazeVelocity, .24f, 85f, deltaTime);
        }

        private void LateUpdate()
        {
            // Keep the hood level even when the base pose twists the shoulders.
            if(_head) _head.rotation = transform.rotation * Quaternion.Euler(_gaze.y, _gaze.x, 0) * HeadOffset;
        }

        private void ResetIdleTimer() => _nextIdle = Time.time + Random.Range(minIdleTime, maxIdleTime);

        private AudioClip PickLine(SoundType type, ref AudioClip previous)
        {
            AudioClip choice = null;
            int       count  = 0;
            foreach(var clip in _audio.GetClips(type))
            {
                if(!clip || clip == previous || clip == golemLine) continue;
                if(Random.Range(0, ++count) == 0) choice = clip;
            }
            if(choice) previous = choice;
            return choice;
        }

        private void Speak(AudioClip clip)
        {
            if(!clip || _voice.isPlaying || clip == _voice.clip) return;
            _voice.clip = clip;
            _voice.Play();
            if(!_visitor || _animator.layerCount < 2) return;
            _animator.Play("Gesture.Talk", 1, 0);
            _gestureEnd = Time.time + 2.3f;
        }

        public   string    PromptKey                    => "SummonSpecialMinion";
        public   Transform GetTransform()               => transform;
        internal bool      Serves(Team      team)       => team == tableTeam;
        public   bool      CanInteract(Team playerTeam) => playerTeam == tableTeam && !_visitor;

        public void Interact(CharacterCore instigator)
        {
            if(instigator && CanInteract(instigator.PlayerTeam)) OpenWarLordModalAsync(instigator).Forget();
        }

        private void OnSelection(MinionType type) => _pendingGolem = type == MinionType.Golem && !_saidGolem;

        private async UniTask OpenWarLordModalAsync(CharacterCore instigator)
        {
            if(_uiManager == null || _economy == null) return;
            var modal = _uiManager.GetModal<WarLordModal>(UIModalType.WarLord);
            if(modal == null) return;

            _visitor               =  instigator;
            _saidGolem             =  _pendingGolem = false;
            _pendingGreeting       =  true;
            _greetAt               =  Time.time + .7f;
            modal.SelectionChanged += OnSelection;
            try
            {
                var selection = await modal.ShowAndAwaitSelectionAsync(_economy, instigator.PlayerTeam, _minions);
                _pendingGolem &= selection?.Type == MinionType.Golem;
                if(!this || !instigator || !selection.HasValue) return;
                var order = selection.Value;
                instigator.GetComponent<PlayerActionBroadcaster>()?.RequestSpawnSpecialMinion(order.Type, order.Lane, order.NextWave);
            }
            finally
            {
                modal.SelectionChanged -= OnSelection;
                _visitor               =  null;
                ResetIdleTimer();
            }
        }
    }
}
