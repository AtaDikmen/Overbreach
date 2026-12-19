using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace UI
{
    [RequireComponent(typeof(Animator))]
    public sealed class MenuFlyover : MonoBehaviour
    {
        [SerializeField] private AnimationClip flight;
        private PlayableGraph _graph;
        private Vector3 _origin;
        private float _elapsed;

        private void Awake()
        {
            _origin = transform.position;
            GetComponent<Animator>().fireEvents = false;
        }

        private void OnEnable()
        {
            if (!flight) return;
            _graph = PlayableGraph.Create("Menu flight");
            _graph.SetTimeUpdateMode(DirectorUpdateMode.UnscaledGameTime);
            var output = AnimationPlayableOutput.Create(_graph, "Flight", GetComponent<Animator>());
            output.SetSourcePlayable(AnimationClipPlayable.Create(_graph, flight));
            _graph.Play();
        }

        private void Update()
        {
            _elapsed += Time.unscaledDeltaTime;
            float angle = _elapsed * 0.16f;
            float x = Mathf.Sin(angle);
            float z = Mathf.Cos(angle);
            transform.position = _origin + new Vector3(98 * x, 3 * Mathf.Sin(2 * angle), 64 * (1 - z));
            transform.rotation = Quaternion.LookRotation(new Vector3(98 * z, 6 * Mathf.Cos(2 * angle), 64 * x))
                                 * Quaternion.Euler(0, 0, 12);
        }

        private void OnDisable()
        {
            if (_graph.IsValid()) _graph.Destroy();
        }
    }
}
