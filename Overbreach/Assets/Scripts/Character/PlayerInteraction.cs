using Interfaces;
using UnityEngine;

namespace Character
{
    public class PlayerInteraction : MonoBehaviour
    {
        [SerializeField] private float     interactRange = 3.0f;
        [SerializeField] private LayerMask interactLayer;

        private CharacterCore _core;
        private IInteractable _currentInteractable;

        private void Awake()
        {
            _core = GetComponent<CharacterCore>();
        }

        private void Start()
        {
            if(_core.InputService != null && _core.RealtimeView.isOwnedLocallySelf)
                _core.InputService.OnInteract += HandleInteraction;
        }

        private void OnDestroy()
        {
            if(_core.InputService != null)
                _core.InputService.OnInteract -= HandleInteraction;
        }

        private void FixedUpdate()
        {
            if(!_core.IsInitialized || !_core.RealtimeView.isOwnedLocallySelf || !_core.StateMachine.InputEnabled) return;

            DetectInteractable();
        }

        private void DetectInteractable()
        {
            Vector3 origin    = _core.MainCameraTransform.position;
            Vector3 direction = _core.MainCameraTransform.forward;

            Debug.DrawRay(origin, direction * interactRange, Color.red);

            if(Physics.Raycast(origin, direction, out RaycastHit hit, interactRange, interactLayer))
            {
                //Debug.Log($"Raycast Hit: {hit.collider.gameObject.name} on Layer: {LayerMask.LayerToName(hit.collider.gameObject.layer)}");

                if(hit.collider.TryGetComponent(out IInteractable interactable))
                {
                    if(interactable.CanInteract(_core.PlayerTeam))
                    {
                        _currentInteractable = interactable;
                        //Debug.Log($"<color=green>Interactable Found:</color> {hit.collider.gameObject.name}");
                        return;
                    }
                }
            }

            _currentInteractable = null;
        }

        private void HandleInteraction(bool isPressed)
        {
            if(isPressed && _core.StateMachine.InputEnabled)
            {
                if(_currentInteractable != null)
                {
                    Debug.Log("Interact Input Received -> Executing Logic");
                    _currentInteractable.Interact(_core);
                }
                else
                {
                    Debug.Log("Interact Input Received but Target is NULL");
                }
            }
        }
    }
}
