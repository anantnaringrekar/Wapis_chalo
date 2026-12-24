using System;
using UnityEngine;

namespace WapisChalo.Core
{
    /// <summary>
    /// Wapis Chalo - Rule Three from Aaji:
    /// "It cannot look into your eyes. It will look at your mouth, your neck, your ear. Never your eyes."
    ///
    /// Attach to a character's head bone (or an empty child on the head) and assign anchors.
    /// Normal humans look naturally toward the player. A chakwa cycles gaze across mouth/ear/neck
    /// and NEVER lands on the eyes anchor.
    /// </summary>
    public sealed class EyeContactMechanic : MonoBehaviour
    {
        public enum GazeMode
        {
            NormalHuman,
            Chakwa
        }

        [Header("References")]
        [SerializeField] private Camera _playerCamera;
        [SerializeField] private Transform _headToRotate;

        [Header("Face target anchors (child transforms on character)")]
        [SerializeField] private Transform _eyesAnchor;
        [SerializeField] private Transform _mouthAnchor;
        [SerializeField] private Transform _earAnchor;
        [SerializeField] private Transform _neckAnchor;

        [Header("Behavior")]
        [SerializeField] private GazeMode _mode = GazeMode.NormalHuman;
        [SerializeField] private float _turnSpeed = 4f;
        [SerializeField] private float _gazeSwitchSeconds = 1.6f;

        [Header("Player staring detection")]
        [SerializeField] private float _maxLookDistance = 3.5f;
        [SerializeField] private float _eyeConeDegrees = 7f;
        [SerializeField] private float _stareAngerSeconds = 3.5f;

        private float _gazeTimer;
        private int _gazeIndex;
        private float _stareDuration;
        private bool _stareTriggered;

        public GazeMode Mode => _mode;
        public float CurrentStareDuration => _stareDuration;
        public bool IsPlayerLookingAtEyes { get; private set; }

        /// <summary>Fired when player stares too long at a REAL human (frightens them).</summary>
        public event Action OnRealFrightened;

        /// <summary>Fired when player stares too long at the CHAKWA (angers it).</summary>
        public event Action OnChakwaAngered;

        private void Reset()
        {
            _headToRotate = transform;
        }

        private void Awake()
        {
            if (_headToRotate == null) _headToRotate = transform;
            if (_playerCamera == null) _playerCamera = Camera.main;
        }

        private void Update()
        {
            UpdatePlayerStare(Time.deltaTime);
        }

        private void LateUpdate()
        {
            if (_playerCamera == null || _headToRotate == null) return;

            Vector3 targetPoint = ComputeTargetPoint();
            Vector3 direction = targetPoint - _headToRotate.position;
            if (direction.sqrMagnitude < 0.0001f) return;

            // Flatten most extreme roll so heads never twist unnaturally sideways by default.
            Quaternion desired = Quaternion.LookRotation(direction.normalized, Vector3.up);
            float speed = (_mode == GazeMode.Chakwa && _gazeTimer < 0.25f) ? _turnSpeed * 4f : _turnSpeed;
            _headToRotate.rotation = Quaternion.Slerp(_headToRotate.rotation, desired, speed * Time.deltaTime);
        }

        public void SetMode(GazeMode newMode)
        {
            _mode = newMode;
            _gazeIndex = 0;
            _gazeTimer = 0f;
        }

        /// <summary>Instantly flips whether this character can look into your eyes.</summary>
        public void ToggleMode()
        {
            SetMode(_mode == GazeMode.NormalHuman ? GazeMode.Chakwa : GazeMode.NormalHuman);
        }

        private Vector3 ComputeTargetPoint()
        {
            Vector3 camPos = _playerCamera.transform.position;

            if (_mode == GazeMode.NormalHuman)
            {
                // A real person looks directly at the player's camera (eyes).
                return camPos;
            }

            _gazeTimer += Time.deltaTime;
            if (_gazeTimer >= _gazeSwitchSeconds)
            {
                _gazeTimer = 0f;
                _gazeIndex = (_gazeIndex + 1) % 4;
            }

            // Chakwa cycles mouth -> ear -> neck -> mouth, deliberately avoiding eye line.
            Vector3 fallbackOffset = _headToRotate.up * -0.12f + _headToRotate.right * 0.08f;
            switch (_gazeIndex)
            {
                case 0:
                    return _mouthAnchor != null ? _mouthAnchor.position : camPos + fallbackOffset * 0.6f;
                case 1:
                    return _earAnchor != null ? _earAnchor.position : camPos + _headToRotate.right * 0.16f + fallbackOffset;
                case 2:
                    return _neckAnchor != null ? _neckAnchor.position : camPos + _headToRotate.up * -0.24f;
                default:
                    return _mouthAnchor != null ? _mouthAnchor.position : camPos + fallbackOffset * 0.6f;
            }
        }

        private void UpdatePlayerStare(float dt)
        {
            IsPlayerLookingAtEyes = false;
            if (_playerCamera == null || _eyesAnchor == null)
            {
                _stareDuration = 0f;
                return;
            }

            Vector3 toEyes = _eyesAnchor.position - _playerCamera.transform.position;
            if (toEyes.magnitude <= _maxLookDistance &&
                Vector3.Angle(_playerCamera.transform.forward, toEyes) <= _eyeConeDegrees)
            {
                IsPlayerLookingAtEyes = true;
                _stareDuration += dt;
            }
            else
            {
                _stareDuration = Mathf.Max(0f, _stareDuration - dt * 1.5f);
                _stareTriggered = false;
            }

            if (!_stareTriggered && _stareDuration >= _stareAngerSeconds)
            {
                _stareTriggered = true;
                if (_mode == GazeMode.Chakwa)
                {
                    OnChakwaAngered?.Invoke();
                    Debug.Log("[WapisChalo] Chakwa angered by prolonged eye contact!");
                }
                else
                {
                    OnRealFrightened?.Invoke();
                    Debug.Log("[WapisChalo] Real person frightened by prolonged staring.");
                }
            }
        }
    }
}
