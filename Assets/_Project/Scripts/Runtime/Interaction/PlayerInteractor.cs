using System;
using UnityEngine;
using WapisChalo.Core;

namespace WapisChalo.Interaction
{
    /// <summary>
    /// Casts from the center of the player camera to detect IInteractable objects and invoke interaction.
    /// Exposes prompt/focus events so UI stays completely decoupled from gameplay logic.
    /// </summary>
    public sealed class PlayerInteractor : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private InputReader _inputReader;
        [SerializeField] private Camera _playerCamera;
        [SerializeField] private GameObject _interactorBody;

        public GameObject InteractorBody
        {
            get => _interactorBody != null ? _interactorBody : gameObject;
            set => _interactorBody = value;
        }

        [Header("Raycast Settings")]
        [Min(0.5f)] [SerializeField] private float _interactDistance = 2.6f;
        [SerializeField] private LayerMask _interactableMask = ~0;

        public IInteractable CurrentTarget { get; private set; }
        public string CurrentPrompt => CurrentTarget != null && CurrentTarget.CanInteract(InteractorBody)
            ? CurrentTarget.InteractionPrompt
            : string.Empty;

        public event Action<IInteractable> OnFocusChanged;
        public event Action<string> OnPromptChanged;

        private string _lastPrompt = string.Empty;

        private void OnEnable()
        {
            if (_inputReader != null)
            {
                _inputReader.InteractPressed += TryInteract;
            }
        }

        private void OnDisable()
        {
            if (_inputReader != null)
            {
                _inputReader.InteractPressed -= TryInteract;
            }

            ClearFocus();
        }

        private void Update()
        {
            if (GameStateManager.Instance != null && GameStateManager.Instance.CurrentState != GameState.Playing)
            {
                ClearFocus();
                return;
            }

            UpdateFocus();
        }

        private void UpdateFocus()
        {
            if (_playerCamera == null)
            {
                return;
            }

            IInteractable nextTarget = null;
            Ray ray = new Ray(_playerCamera.transform.position, _playerCamera.transform.forward);
            if (Physics.Raycast(ray, out RaycastHit hit, _interactDistance, _interactableMask, QueryTriggerInteraction.Collide))
            {
                nextTarget = hit.collider.GetComponentInParent<IInteractable>();
            }

            if (!ReferenceEquals(nextTarget, CurrentTarget))
            {
                CurrentTarget = nextTarget;
                OnFocusChanged?.Invoke(CurrentTarget);
            }

            string prompt = CurrentPrompt;
            if (!string.Equals(prompt, _lastPrompt, StringComparison.Ordinal))
            {
                _lastPrompt = prompt;
                OnPromptChanged?.Invoke(prompt);
            }
        }

        private void ClearFocus()
        {
            if (CurrentTarget != null)
            {
                CurrentTarget = null;
                OnFocusChanged?.Invoke(null);
            }

            if (!string.IsNullOrEmpty(_lastPrompt))
            {
                _lastPrompt = string.Empty;
                OnPromptChanged?.Invoke(string.Empty);
            }
        }

        public void Configure(InputReader inputReader, Camera playerCamera)
        {
            if (_inputReader != null) _inputReader.InteractPressed -= TryInteract;
            _inputReader = inputReader;
            _playerCamera = playerCamera;

            // Never subscribe from Edit Mode; Play Mode OnEnable handles normal scene startup.
            if (_inputReader != null && isActiveAndEnabled && Application.isPlaying)
                _inputReader.InteractPressed += TryInteract;
        }

        public void TryInteract()
        {
            if (GameStateManager.Instance != null && GameStateManager.Instance.CurrentState != GameState.Playing)
            {
                return;
            }

            if (CurrentTarget != null && CurrentTarget.CanInteract(InteractorBody))
            {
                CurrentTarget.Interact(InteractorBody);
            }
        }
    }
}
