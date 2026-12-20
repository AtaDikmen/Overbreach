using Audio;
using Enums;
using UnityEngine;
using static Boss.GuardianMech;

namespace Boss
{
    public sealed class GuardianVisuals : MonoBehaviour
    {
        [SerializeField] private Animator   animator;
        [SerializeField] private Transform  turret;
        [SerializeField] private GameObject pulse, slam, overcharge, explosion, sparks;
        [SerializeField] private Material   lineMaterial;
        [SerializeField] private GameObject healthBar;

        private LineRenderer     _edge, _timer, _beam;
        private Phase            _previous;
        private GuardianArena    _arena;
        private Vector3          _aim;
        private float            _yaw;
        private float            _flash;
        private bool             _hot;
        private AudioPoolManager _audio;
        private AudioSource      _windup;
        private bool             _initialized;
        private float            _nextTurnSound;
        private double           _chargeEnd;
        private Quaternion       _rest;
        private Vector3          _offset;

        private void Awake()
        {
            _arena               = FindFirstObjectByType<GuardianArena>();
            _audio               = FindAnyObjectByType<AudioPoolManager>();
            _windup              = gameObject.AddComponent<AudioSource>();
            _windup.playOnAwake  = false;
            _windup.dopplerLevel = 0f;
            _edge                = Line("Impact radius", 65, 0.09f);
            _timer               = Line("Charge", 65, 0.16f);
            _beam                = Line("Discharge", 2, 0.14f);
            _rest                = turret.localRotation;
            _offset              = turret.localPosition;
        }

        private void OnDisable()
        {
            if(_windup) _windup.Stop();
            _initialized = false;
            if(_arena) _arena.SetLighting(Phase.Idle);
        }

        private LineRenderer Line(string label, int count, float width)
        {
            var line = new GameObject(label).AddComponent<LineRenderer>();
            line.transform.SetParent(transform, false);
            line.sharedMaterial    = lineMaterial;
            line.widthMultiplier   = width;
            line.positionCount     = count;
            line.enabled           = false;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return line;
        }

        private static void Ring(LineRenderer line, Vector3 centre, float radius, Color color)
        {
            line.startColor = line.endColor = color;
            for(int i = 0; i <= 64; i++)
            {
                float a = i * (Mathf.PI / 32);
                line.SetPosition(i, centre + new Vector3(Mathf.Cos(a) * radius, 0.09f, Mathf.Sin(a) * radius));
            }
        }

        private static void Effect(GameObject prefab, Vector3 point, float size)
        {
            if(!prefab) return;
            var fx = Instantiate(prefab, point, prefab.transform.rotation);
            fx.transform.localScale *= size;
            Destroy(fx, 4f);
        }

        private void Play(SoundType sound, Vector3 position)
        {
            if(_audio) _audio.PlayLocalSound(sound, position);
        }

        private void PlayImpact(Attack attack, Vector3 point)
        {
            switch(attack)
            {
                case Attack.Slam:
                    Play(SoundType.Mecha_SlamHit, point);
                    Play(SoundType.Mecha_SlamClank, point);
                    break;
                case Attack.Overcharge:
                    Play(SoundType.Mecha_OverloadHit, point);
                    Play(SoundType.Mecha_OverloadArc, point);
                    break;
                default:
                    Play(SoundType.Mecha_PulseHit, point);
                    break;
            }
        }

        internal void Display(Phase phase,  Attack attack,    Transform target,   Vector3 point,
            float                   radius, float  remaining, float     duration, bool    hot, double attackEnd)
        {
            // A target change can start a new windup without leaving Charging.
            if(phase == Phase.Charging && (!_initialized || phase != _previous || _chargeEnd != attackEnd))
            {
                _chargeEnd = attackEnd;
                var sound = attack switch
                            {
                                Attack.Slam       => SoundType.Mecha_SlamCharge,
                                Attack.Overcharge => SoundType.Mecha_Overcharge,
                                _                 => SoundType.Mecha_PulseCharge
                            };
                if(_audio) _audio.PlayOnSource(_windup, sound, duration - remaining);
            }

            if(phase != _previous)
            {
                if(phase == Phase.Idle || phase == Phase.Dead) _windup.Stop();
                if(_arena) _arena.SetLighting(phase);
                if(phase == Phase.Dead)
                {
                    if(_initialized) Play(SoundType.Mecha_Death, turret.position);
                    animator.Play("Death", 0, 0);
                    Effect(explosion, turret.position, 6.25f);
                }
                else if(_previous == Phase.Dead)
                {
                    animator.Play("Idle", 0, 0);
                    Play(SoundType.Mecha_PowerUp, turret.position);
                }
                else if(phase == Phase.Recovery && _previous == Phase.Charging)
                {
                    PlayImpact(attack, point);
                    _flash = 0.18f;
                    float size = attack switch
                                 {
                                     Attack.Slam  => radius * 0.46f,
                                     Attack.Pulse => 1.4f,
                                     _            => 2.3f
                                 };
                    Effect(attack == Attack.Slam ? slam : attack == Attack.Pulse ? pulse : overcharge,
                        point + Vector3.up * 0.25f, size);
                    _beam.SetPosition(0, turret.position);
                    _beam.SetPosition(1, point + Vector3.up * 0.4f);
                }
                _previous = phase;
            }

            if(hot && !_hot && phase != Phase.Dead)
            {
                Effect(sparks, turret.position, 5);
                if(_initialized)
                {
                    Play(SoundType.Mecha_Enrage, turret.position);
                    Play(SoundType.Mecha_Sparks, turret.position);
                }
            }
            _initialized = true;
            _hot         = hot;
            healthBar.SetActive(phase != Phase.Dead);
            Color tint                     = hot ? new Color(1, 0.12f, 0.04f) : new Color(1, 0.54f, 0.06f);
            _edge.enabled = _timer.enabled = phase == Phase.Charging;
            if(_edge.enabled)
            {
                Ring(_edge, point, radius, tint);
                Ring(_timer, point, radius * (1 - Mathf.Clamp01(remaining / Mathf.Max(0.01f, duration))), tint);
            }
            _flash                = Mathf.Max(0, _flash - Time.deltaTime);
            _beam.enabled         = phase == Phase.Recovery && attack != Attack.Slam && _flash > 0;
            _beam.startColor      = _beam.endColor = hot ? tint : Color.cyan;
            _beam.widthMultiplier = _flash * 2f;
            _aim = !target ? transform.forward :
                (attack == Attack.Slam ? target.position : point) - transform.position;
        }

        private void LateUpdate()
        {
            if(_previous == Phase.Dead) return;
            _aim.y = 0;
            float angle = Vector3.SignedAngle(transform.forward, _aim, Vector3.up);
            if(_previous == Phase.Charging && Time.time >= _nextTurnSound &&
               Mathf.Abs(Mathf.DeltaAngle(_yaw, angle)) > 35f)
            {
                Play(SoundType.Mecha_Turn, turret.position);
                _nextTurnSound = Time.time + 1.2f;
            }
            _yaw = Mathf.MoveTowardsAngle(_yaw, angle, 300 * Time.deltaTime);
            // Restore the bind pose when the idle clip omits a constant curve.
            turret.localRotation =  _rest;
            turret.localPosition =  _offset;
            turret.rotation      =  Quaternion.AngleAxis(_yaw, Vector3.up) * turret.rotation;
            turret.position      -= _aim.normalized * (_flash * 3.75f);
        }
    }
}
