using System;
using UnityEngine;
using UnityEngine.InputSystem;
using WapisChalo.Core;

namespace WapisChalo.Player
{
    /// <summary>
    /// Modular first-person horror character controller using CharacterController and InputReader.
    /// Supports walk/sprint with stamina, crouch with ceiling clearance, lean/peek, and subtle head-bob.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public sealed class FirstPersonController : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private InputReader _inputReader;
        [SerializeField] private PlayerMovementConfig _config;
        [SerializeField] private Transform _cameraPivot;

        private CharacterController _controller;
        private Vector3 _currentPlanarVelocity;
        private float _verticalVelocity;
        private float _pitch;
        private float _stamina;
        private float _regenDelayTimer;
        private bool _isExhausted;
        private bool _crouchToggled;
        private bool _jumpRequested;
        private float _currentHeight;
        private float _currentCameraHeight;
        private float _bobTimer;
        private float _currentLean;

        public bool IsGrounded => _controller != null && _controller.isGrounded;
        public bool IsCrouching { get; private set; }
        public bool IsSprinting { get; private set; }
        public float CurrentSpeed => new Vector3(_currentPlanarVelocity.x, 0f, _currentPlanarVelocity.z).magnitude;
        public float StaminaNormalized => _config != null && _config.maxStamina > 0f ? _stamina / _config.maxStamina : 1f;
        public Transform CameraPivot => _cameraPivot;

        public event Action<float> OnStaminaChanged;
        public event Action<bool> OnCrouchChanged;

        private void Awake()
        {
            _controller = GetComponent<CharacterController>();

            if (_config == null)
            {
                Debug.LogWarning("[WapisChalo][Player] PlayerMovementConfig is not assigned; using runtime defaults.", this);
                _config = ScriptableObject.CreateInstance<PlayerMovementConfig>();
            }

            _stamina = _config.maxStamina;
            _currentHeight = _config.standingHeight;
            _currentCameraHeight = _config.standingCameraHeight;
            _controller.height = _currentHeight;
            _controller.center = new Vector3(0f, _currentHeight * 0.5f, 0f);
        }

        private void OnEnable()
        {
            if (_inputReader != null)
            {
                _inputReader.JumpPressed += HandleJumpPressed;
                _inputReader.CrouchPressed += HandleCrouchPressed;
            }
        }

        private void OnDisable()
        {
            if (_inputReader != null)
            {
                _inputReader.JumpPressed -= HandleJumpPressed;
                _inputReader.CrouchPressed -= HandleCrouchPressed;
            }
        }

        private void Update()
        {
            if (GameStateManager.Instance != null && GameStateManager.Instance.CurrentState != GameState.Playing)
            {
                return;
            }

            float dt = Time.deltaTime;
            if (dt <= 0f)
            {
                return;
            }

            UpdateLook(dt);
            UpdateCrouch(dt);
            UpdateMovement(dt);
            UpdateCameraEffects(dt);
        }

        private void HandleJumpPressed()
        {
            if (_config != null && _config.allowJump && !IsCrouching)
            {
                _jumpRequested = true;
            }
        }

        private void HandleCrouchPressed()
        {
            if (_config == null || !_config.toggleCrouch)
            {
                return;
            }

            if (_crouchToggled)
            {
                if (CanStandUp())
                {
                    _crouchToggled = false;
                }
            }
            else
            {
                _crouchToggled = true;
            }
        }

        private void UpdateLook(float dt)
        {
            if (_inputReader == null)
            {
                return;
            }

            Vector2 look = _inputReader.LookInput;
            if (look.sqrMagnitude < 0.000001f)
            {
                return;
            }

            bool usingGamepad = Gamepad.current != null && Gamepad.current.rightStick.ReadValue().sqrMagnitude > 0.0001f;
            float scale = usingGamepad ? _config.gamepadSensitivity * dt : _config.mouseSensitivity;

            float yawDelta = look.x * scale;
            float pitchDelta = look.y * scale * (_config.invertY ? 1f : -1f);

            transform.Rotate(Vector3.up * yawDelta, Space.Self);
            _pitch = Mathf.Clamp(_pitch + pitchDelta, _config.minPitch, _config.maxPitch);
        }

        private void UpdateCrouch(float dt)
        {
            bool wantsCrouch = _config.toggleCrouch
                ? _crouchToggled
                : (_inputReader != null && _inputReader.IsCrouchHeld);

            bool targetCrouch = wantsCrouch || (IsCrouching && !CanStandUp());
            if (targetCrouch != IsCrouching)
            {
                IsCrouching = targetCrouch;
                OnCrouchChanged?.Invoke(IsCrouching);
            }

            float targetHeight = IsCrouching ? _config.crouchHeight : _config.standingHeight;
            float targetCamHeight = IsCrouching ? _config.crouchCameraHeight : _config.standingCameraHeight;

            _currentHeight = Mathf.Lerp(_currentHeight, targetHeight, dt * _config.crouchTransitionSpeed);
            _currentCameraHeight = Mathf.Lerp(_currentCameraHeight, targetCamHeight, dt * _config.crouchTransitionSpeed);

            _controller.height = _currentHeight;
            _controller.center = new Vector3(0f, _currentHeight * 0.5f, 0f);
        }

        private bool CanStandUp()
        {
            float castDistance = (_config.standingHeight - _config.crouchHeight) + 0.05f;
            Vector3 origin = transform.position + Vector3.up * (_config.crouchHeight - _controller.radius);
            return !Physics.SphereCast(
                origin,
                _controller.radius * 0.9f,
                Vector3.up,
                out _,
                castDistance,
                _config.ceilingMask,
                QueryTriggerInteraction.Ignore);
        }

        private void UpdateMovement(float dt)
        {
            Vector2 moveInput = _inputReader != null ? _inputReader.MoveInput : Vector2.zero;
            if (moveInput.sqrMagnitude > 1f)
            {
                moveInput.Normalize();
            }

            bool hasMoveInput = moveInput.sqrMagnitude > 0.01f;
            bool sprintHeld = _inputReader != null && _inputReader.IsSprintHeld;
            IsSprinting = hasMoveInput && sprintHeld && !IsCrouching && !_isExhausted && _stamina > 0.1f;

            UpdateStamina(dt);

            float targetSpeed = IsCrouching
                ? _config.crouchSpeed
                : (IsSprinting ? _config.sprintSpeed : _config.walkSpeed);

            Vector3 desiredDir = transform.right * moveInput.x + transform.forward * moveInput.y;
            Vector3 targetVelocity = desiredDir * targetSpeed;

            float accel = hasMoveInput ? _config.acceleration : _config.deceleration;
            _currentPlanarVelocity = Vector3.MoveTowards(_currentPlanarVelocity, targetVelocity, accel * dt);

            if (_controller.isGrounded)
            {
                if (_verticalVelocity < 0f)
                {
                    _verticalVelocity = -2f;
                }

                if (_jumpRequested)
                {
                    _verticalVelocity = Mathf.Sqrt(_config.jumpHeight * -2f * _config.gravity);
                    _jumpRequested = false;
                }
            }
            else
            {
                _jumpRequested = false;
            }

            _verticalVelocity += _config.gravity * dt;

            Vector3 motion = _currentPlanarVelocity + Vector3.up * _verticalVelocity;
            _controller.Move(motion * dt);
        }

        private void UpdateStamina(float dt)
        {
            float previous = _stamina;

            if (IsSprinting)
            {
                _stamina = Mathf.Max(0f, _stamina - _config.sprintDrainPerSecond * dt);
                _regenDelayTimer = _config.regenDelay;
                if (_stamina <= 0f)
                {
                    _isExhausted = true;
                }
            }
            else
            {
                if (_regenDelayTimer > 0f)
                {
                    _regenDelayTimer -= dt;
                }
                else
                {
                    _stamina = Mathf.Min(_config.maxStamina, _stamina + _config.regenPerSecond * dt);
                    if (_isExhausted && StaminaNormalized >= _config.exhaustedRecoverThreshold)
                    {
                        _isExhausted = false;
                    }
                }
            }

            if (!Mathf.Approximately(previous, _stamina))
            {
                OnStaminaChanged?.Invoke(StaminaNormalized);
            }
        }

        private void UpdateCameraEffects(float dt)
        {
            if (_cameraPivot == null)
            {
                return;
            }

            float targetLean = (_config.enableLean && _inputReader != null) ? _inputReader.LeanInput : 0f;
            _currentLean = Mathf.Lerp(_currentLean, targetLean, dt * _config.leanSpeed);

            Vector3 bobOffset = Vector3.zero;
            if (_config.enableHeadBob && _controller.isGrounded && CurrentSpeed > 0.2f)
            {
                float frequency = IsCrouching
                    ? _config.crouchBobFrequency
                    : (IsSprinting ? _config.sprintBobFrequency : _config.walkBobFrequency);

                _bobTimer += dt * frequency;
                bobOffset.x = Mathf.Cos(_bobTimer * 0.5f) * _config.bobHorizontalAmplitude;
                bobOffset.y = Mathf.Sin(_bobTimer) * _config.bobVerticalAmplitude;
            }
            else
            {
                _bobTimer = 0f;
            }

            float leanX = _currentLean * _config.leanHorizontalOffset;
            float leanRoll = -_currentLean * _config.leanRollAngle;

            _cameraPivot.localPosition = new Vector3(leanX + bobOffset.x, _currentCameraHeight + bobOffset.y, 0f);
            _cameraPivot.localRotation = Quaternion.Euler(_pitch, 0f, leanRoll);
        }

        public void SetYawAndPitch(float yaw, float pitch)
        {
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            _pitch = Mathf.Clamp(pitch, _config.minPitch, _config.maxPitch);
        }
    }
}
