using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace WapisChalo.Core
{
    /// <summary>
    /// Decoupled ScriptableObject wrapper over the project's InputActionAsset.
    /// Allows Player, UI, and GameStateManager to subscribe without referencing InputSystem bindings directly.
    /// </summary>
    [CreateAssetMenu(menuName = "Wapis Chalo/Core/Input Reader", fileName = "InputReader")]
    public sealed class InputReader : ScriptableObject
    {
        [SerializeField] private InputActionAsset _actionsAsset;

        private InputActionMap _playerMap;
        private InputActionMap _uiMap;

        private InputAction _moveAction;
        private InputAction _lookAction;
        private InputAction _sprintAction;
        private InputAction _crouchAction;
        private InputAction _jumpAction;
        private InputAction _interactAction;
        private InputAction _flashlightAction;
        private InputAction _reloadAction;
        private InputAction _pauseAction;
        private InputAction _journalAction;
        private InputAction _leanAction;
        private InputAction _cancelAction;

        public Vector2 MoveInput => _moveAction != null ? _moveAction.ReadValue<Vector2>() : Vector2.zero;
        public Vector2 LookInput => _lookAction != null ? _lookAction.ReadValue<Vector2>() : Vector2.zero;
        public float LeanInput => _leanAction != null ? _leanAction.ReadValue<float>() : 0f;
        public bool IsSprintHeld => _sprintAction != null && _sprintAction.IsPressed();
        public bool IsCrouchHeld => _crouchAction != null && _crouchAction.IsPressed();

        public event Action JumpPressed;
        public event Action CrouchPressed;
        public event Action InteractPressed;
        public event Action FlashlightPressed;
        public event Action ReloadPressed;
        public event Action PausePressed;
        public event Action JournalPressed;
        public event Action CancelPressed;

        public void SetActionsAsset(InputActionAsset asset)
        {
            UnbindActions();
            _actionsAsset = asset;
            BindActions();
        }

        private void OnEnable()
        {
            BindActions();
        }

        private void OnDisable()
        {
            UnbindActions();
        }

        public void EnablePlayerInput()
        {
            EnsureBound();
            _uiMap?.Disable();
            _playerMap?.Enable();
        }

        public void EnableUIInput()
        {
            EnsureBound();
            _playerMap?.Disable();
            _uiMap?.Enable();
        }

        public void DisableAllInput()
        {
            _playerMap?.Disable();
            _uiMap?.Disable();
        }

        private void EnsureBound()
        {
            if (_playerMap == null && _actionsAsset != null)
            {
                BindActions();
            }
        }

        private void BindActions()
        {
            if (_actionsAsset == null)
            {
                return;
            }

            _playerMap = _actionsAsset.FindActionMap("Player", throwIfNotFound: false);
            _uiMap = _actionsAsset.FindActionMap("UI", throwIfNotFound: false);

            if (_playerMap != null)
            {
                _moveAction = _playerMap.FindAction("Move", false);
                _lookAction = _playerMap.FindAction("Look", false);
                _sprintAction = _playerMap.FindAction("Sprint", false);
                _crouchAction = _playerMap.FindAction("Crouch", false);
                _jumpAction = _playerMap.FindAction("Jump", false);
                _interactAction = _playerMap.FindAction("Interact", false);
                _flashlightAction = _playerMap.FindAction("Flashlight", false);
                _reloadAction = _playerMap.FindAction("Reload", false);
                _pauseAction = _playerMap.FindAction("Pause", false);
                _journalAction = _playerMap.FindAction("Journal", false);
                _leanAction = _playerMap.FindAction("Lean", false);

                SubscribePerformed(_jumpAction, OnJumpPerformed);
                SubscribePerformed(_crouchAction, OnCrouchPerformed);
                SubscribePerformed(_interactAction, OnInteractPerformed);
                SubscribePerformed(_flashlightAction, OnFlashlightPerformed);
                SubscribePerformed(_reloadAction, OnReloadPerformed);
                SubscribePerformed(_pauseAction, OnPausePerformed);
                SubscribePerformed(_journalAction, OnJournalPerformed);
            }

            if (_uiMap != null)
            {
                _cancelAction = _uiMap.FindAction("Cancel", false);
                SubscribePerformed(_cancelAction, OnCancelPerformed);
            }
        }

        private void UnbindActions()
        {
            UnsubscribePerformed(_jumpAction, OnJumpPerformed);
            UnsubscribePerformed(_crouchAction, OnCrouchPerformed);
            UnsubscribePerformed(_interactAction, OnInteractPerformed);
            UnsubscribePerformed(_flashlightAction, OnFlashlightPerformed);
            UnsubscribePerformed(_reloadAction, OnReloadPerformed);
            UnsubscribePerformed(_pauseAction, OnPausePerformed);
            UnsubscribePerformed(_journalAction, OnJournalPerformed);
            UnsubscribePerformed(_cancelAction, OnCancelPerformed);

            DisableAllInput();

            _playerMap = null;
            _uiMap = null;
            _moveAction = null;
            _lookAction = null;
            _sprintAction = null;
            _crouchAction = null;
            _jumpAction = null;
            _interactAction = null;
            _flashlightAction = null;
            _reloadAction = null;
            _pauseAction = null;
            _journalAction = null;
            _leanAction = null;
            _cancelAction = null;
        }

        private static void SubscribePerformed(InputAction action, Action<InputAction.CallbackContext> callback)
        {
            if (action != null)
            {
                action.performed -= callback;
                action.performed += callback;
            }
        }

        private static void UnsubscribePerformed(InputAction action, Action<InputAction.CallbackContext> callback)
        {
            if (action != null)
            {
                action.performed -= callback;
            }
        }

        private void OnJumpPerformed(InputAction.CallbackContext _) => JumpPressed?.Invoke();
        private void OnCrouchPerformed(InputAction.CallbackContext _) => CrouchPressed?.Invoke();
        private void OnInteractPerformed(InputAction.CallbackContext _) => InteractPressed?.Invoke();
        private void OnFlashlightPerformed(InputAction.CallbackContext _) => FlashlightPressed?.Invoke();
        private void OnReloadPerformed(InputAction.CallbackContext _) => ReloadPressed?.Invoke();
        private void OnPausePerformed(InputAction.CallbackContext _) => PausePressed?.Invoke();
        private void OnJournalPerformed(InputAction.CallbackContext _) => JournalPressed?.Invoke();
        private void OnCancelPerformed(InputAction.CallbackContext _) => CancelPressed?.Invoke();
    }
}
