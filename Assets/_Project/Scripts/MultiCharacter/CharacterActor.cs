using UnityEngine;
using WapisChalo.Player;

namespace WapisChalo.MultiCharacter
{
    /// <summary>
    /// One body in the world. FirstPersonController and FlashlightController are enabled
    /// ONLY while this body is possessed in a mode that allows them.
    /// </summary>
    public sealed class CharacterActor : MonoBehaviour
    {
        [SerializeField] private CharacterId _id;
        [SerializeField] private string _displayName = "Character";
        [SerializeField] private FirstPersonController _firstPerson;
        [SerializeField] private CharacterController _controller;
        [SerializeField] private FlashlightController _flashlight;
        [SerializeField] private Transform _cameraPivot;
        [SerializeField] private Transform _seatEyeAnchor;
        [SerializeField] private Vector3 _seatRootLocalPosition;
        [SerializeField] private Transform _visualRoot;
        [SerializeField] private Animator _animator;
        [SerializeField] private bool _hasTorch = true;
        [SerializeField] private bool _showBodyInFirstPerson;

        private bool _isSeated;
        private bool _isControlled;

        public CharacterId Id => _id;
        public string DisplayName => string.IsNullOrEmpty(_displayName) ? _id.ToString() : _displayName;
        public FirstPersonController FirstPerson => _firstPerson;
        public CharacterController Controller => _controller;
        public FlashlightController Flashlight => _flashlight;
        public Transform CameraPivot => _cameraPivot;
        public Transform SeatEyeAnchor => _seatEyeAnchor;
        public Vector3 SeatRootLocalPosition => _seatRootLocalPosition;
        public Transform VisualRoot => _visualRoot;
        public bool IsSeated => _isSeated;
        public bool IsControlled => _isControlled;

        public void Configure(
            CharacterId id,
            string displayName,
            FirstPersonController firstPerson,
            CharacterController controller,
            FlashlightController flashlight,
            Transform cameraPivot,
            Transform seatEyeAnchor,
            Vector3 seatRootLocalPosition,
            Transform visualRoot,
            bool hasTorch)
        {
            _id = id;
            _displayName = displayName;
            _firstPerson = firstPerson;
            _controller = controller;
            _flashlight = flashlight;
            _cameraPivot = cameraPivot != null && cameraPivot != transform ? cameraPivot : EnsureCameraPivot(eyeHeight: 1.6f);
            _seatEyeAnchor = seatEyeAnchor;
            _seatRootLocalPosition = seatRootLocalPosition;
            _visualRoot = visualRoot;
            _hasTorch = hasTorch;
        }

        public void EnsureInitialized()
        {
            if (_firstPerson == null) _firstPerson = GetComponent<FirstPersonController>();
            if (_controller == null) _controller = GetComponent<CharacterController>();
            if (_flashlight == null) _flashlight = GetComponent<FlashlightController>();
            if (_cameraPivot == null) _cameraPivot = EnsureCameraPivot(1.6f);
        }

        private Transform EnsureCameraPivot(float eyeHeight)
        {
            Transform existing = transform.Find("CameraPivot");
            if (existing != null) return existing;
            GameObject go = new GameObject("CameraPivot");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(0f, eyeHeight, 0f);
            return go.transform;
        }

        public void DisableAllControl()
        {
            if (_firstPerson != null) _firstPerson.enabled = false;
            if (_flashlight != null)
            {
                _flashlight.ForceOff();
                _flashlight.enabled = false;
            }
            if (_controller != null) _controller.enabled = false;
        }

        public void SetSeatedPose(Vector3 worldPosition, Quaternion worldRotation)
        {
            DisableAllControl();
            _isSeated = true;
            _isControlled = false;
            transform.SetPositionAndRotation(worldPosition, worldRotation);
            SetVisualVisible(false);
            PlayAnimationIfAvailable("Sitting Idle");
        }

        public void PlaceStanding(Vector3 worldPosition, Quaternion worldRotation, bool controlled, bool enableTorchInput)
        {
            // Disable CharacterController while teleporting so it cannot push the root into geometry.
            if (_controller != null) _controller.enabled = false;
            if (_firstPerson != null) _firstPerson.enabled = false;

            transform.SetPositionAndRotation(worldPosition, worldRotation);
            _isSeated = false;
            _isControlled = controlled;

            if (_controller != null) _controller.enabled = true;

            if (controlled)
            {
                if (_firstPerson != null)
                {
                    _firstPerson.enabled = true;
                    _firstPerson.SetYawAndPitch(worldRotation.eulerAngles.y, 0f);
                }
                if (enableTorchInput && _hasTorch && _flashlight != null)
                {
                    _flashlight.enabled = true;
                }
            }

            SetVisualVisible(!controlled || _showBodyInFirstPerson);
            PlayAnimationIfAvailable(controlled ? "Idle" : "Idle");
        }

        public void EnableFreeSeatedTorch(bool enable)
        {
            if (!_hasTorch || _flashlight == null) return;
            if (!enable) _flashlight.ForceOff();
            _flashlight.enabled = enable;
        }

        public void SetVisualVisible(bool visible)
        {
            if (_visualRoot != null && _visualRoot.gameObject.activeSelf != visible)
            {
                _visualRoot.gameObject.SetActive(visible);
            }
        }

        private void PlayAnimationIfAvailable(string stateName)
        {
            if (_animator == null) _animator = GetComponentInChildren<Animator>();
            if (_animator == null || _animator.runtimeAnimatorController == null) return;
            int hash = Animator.StringToHash(stateName);
            if (_animator.HasState(0, hash))
            {
                _animator.CrossFadeInFixedTime(hash, 0.2f, 0);
            }
        }
    }
}
