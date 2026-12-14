using Enums;
using Unity.Cinemachine;
using UnityEngine;

namespace Core.Managers
{
    public sealed class MapIntro : MonoBehaviour
    {
        // The overview runs during scene sync. Only the two team shots extend warmup.
        public const  float             Duration = 5f;
        private const float             LaneCut  = 2.45f;
        private       CinemachineBrain  _brain;
        private       CinemachineCamera _shot;
        private       int               _overrideId = -1;
        private       Vector3           _blue,  _red;
        private       float             _start, _bars, _fade;

        public static MapIntro Create(GameObject owner, Transform blue, Transform red)
        {
            var camera = Camera.main;
            if(!blue || !red || !camera || !camera.TryGetComponent(out CinemachineBrain brain))
                return null;

            var intro = owner.AddComponent<MapIntro>();
            intro._brain = brain;
            intro._blue  = blue.position;
            intro._red   = red.position;
            intro._start = Time.unscaledTime;
            var rig = new GameObject("Map Intro");
            rig.transform.SetParent(owner.transform, false);
            intro._shot = rig.AddComponent<CinemachineCamera>();
            // Only the override should see this camera. Keep the player rig live underneath.
            intro._shot.OutputChannel     = 0;
            intro._shot.Lens.FarClipPlane = camera.farClipPlane;
            intro.ShowOverview();
            return intro;
        }

        public void ShowOverview()
        {
            float seconds = Time.unscaledTime - _start;
            float t       = Mathf.SmoothStep(0f, 1f, seconds / 3.5f);
            _fade = 1f - Mathf.SmoothStep(0f, 1f, seconds / 0.45f);
            Frame(_blue, _red, new Vector3(0.57f - 0.11f * t, 0.54f - 0.14f * t, 0.41f + 0.16f * t),
                new Vector3(0, 0, 0.5f), 54f, 1f);
        }

        public void ShowTeamRoute(Team team, float seconds)
        {
            var home = team == Team.Red ? _red : _blue;
            var away = team == Team.Red ? _blue : _red;
            _fade = 0f;
            if(seconds < LaneCut)
            {
                // Track down mid, leaving the two flanking lanes in the upper frame.
                float t = seconds / LaneCut;
                Frame(home, away, new Vector3(-0.045f + 0.04f * t, 0.115f - 0.045f * t, 0.29f + 0.09f * t),
                    new Vector3(0, 0, 0.52f + 0.06f * t), 60f, 1f);
                return;
            }

            // Crane down behind the home Nexus, then blend into the live player camera.
            float u      = (seconds - LaneCut) / (Duration - LaneCut);
            float weight = Mathf.SmoothStep(0f, 1f, (Duration - seconds) / 1.2f);
            Frame(home, away, new Vector3(0.048f * (1f - u), 0.066f - 0.043f * u, -0.075f + 0.025f * u),
                new Vector3(0, 0.012f, 0.014f), 56f, weight);
        }

        // Coordinates are fractions of the distance between bases, in team space.
        private void Frame(Vector3 home, Vector3 away, Vector3 offset, Vector3 focus, float fov, float weight)
        {
            var forward = away - home;
            var right   = Vector3.Cross(Vector3.up, forward);
            var up      = Vector3.up * forward.magnitude;
            Vector3 Point(Vector3 p) => home + right * p.x + up * p.y + forward * p.z;
            var position = Point(offset);
            _shot.Lens.FieldOfView = fov;
            _shot.ForceCameraPosition(position, Quaternion.LookRotation(Point(focus) - position));
            _shot.InternalUpdateCameraState(Vector3.up, -1f);
            _overrideId = _brain.SetCameraOverride(_overrideId, 0, null, _shot, weight, Time.deltaTime);
            _bars       = weight;
        }

        private void OnGUI()
        {
            if(Event.current.type != EventType.Repaint) return;
            var color = GUI.color;
            GUI.color = Color.black;
            float height = Screen.height * 0.075f * _bars;
            GUI.DrawTexture(new Rect(0, 0, Screen.width, height), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(0, Screen.height - height, Screen.width, height), Texture2D.whiteTexture);
            if(_fade > 0)
            {
                GUI.color = new Color(0, 0, 0, _fade);
                GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
            }
            GUI.color = color;
        }

        public void Stop()
        {
            enabled = false;
            Destroy(this);
        }

        private void OnDisable()
        {
            if(_brain && _overrideId >= 0) _brain.ReleaseCameraOverride(_overrideId);
            if(_shot) Destroy(_shot.gameObject);
        }
    }
}
