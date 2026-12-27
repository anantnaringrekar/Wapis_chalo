using UnityEngine;
using WapisChalo.Player;

namespace WapisChalo.MultiCharacter
{
    /// <summary>
    /// One body in the world. Connects optional child models/Animators, hides the
    /// possessed head bone so the camera is not inside a skull, and hands Animator
    /// control to seated states (when supplied) without LocomotionAnimator overriding them.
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
        [SerializeField] private string _seatedStateHint = "sitting idle";
        [SerializeField] private bool _hasTorch = true;
        [SerializeField] private bool _showBodyInFirstPerson = true;

        private bool _isSeated;
        private bool _isControlled;
        private bool _hasActiveSeatedClip;
        private Transform _headBone;
        private Vector3 _headOriginalScale = Vector3.one;
        private bool _headOriginalCached;

        public CharacterId Id => _id;
        public string DisplayName => string.IsNullOrEmpty(_displayName) ? _id.ToString() : _displayName;
        public FirstPersonController FirstPerson => _firstPerson;
        public CharacterController Controller => _controller;
        public FlashlightController Flashlight => _flashlight;
        public Transform CameraPivot => _cameraPivot;
        public Transform SeatEyeAnchor => _seatEyeAnchor;
        public Vector3 SeatRootLocalPosition => _seatRootLocalPosition;
        public Transform VisualRoot => _visualRoot;
        public Animator Animator => _animator;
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
            if (visualRoot != null) _visualRoot = visualRoot;
            _hasTorch = hasTorch;
            EnsureInitialized();
        }

        public void EnsureInitialized()
        {
            if (_firstPerson == null) _firstPerson = GetComponent<FirstPersonController>();
            if (_controller == null) _controller = GetComponent<CharacterController>();
            if (_flashlight == null) _flashlight = GetComponent<FlashlightController>();
            if (_cameraPivot == null) _cameraPivot = EnsureCameraPivot(1.6f);

            // Auto-discover an added animated body such as Chinu_Model when Inspector refs are still blank.
            if (_animator == null) _animator = GetComponentInChildren<Animator>(true);
            if (_visualRoot == null && _animator != null) _visualRoot = _animator.transform;

            CacheHeadBone();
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

        private void CacheHeadBone()
        {
            if (_headBone != null || _animator == null || !_animator.isHuman) return;
            _headBone = _animator.GetBoneTransform(HumanBodyBones.Head);
            if (_headBone != null && !_headOriginalCached)
            {
                _headOriginalScale = _headBone.localScale;
                _headOriginalCached = true;
            }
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
            EnsureInitialized();
            DisableAllControl();
            _isSeated = true;
            _isControlled = false;
            transform.SetPositionAndRotation(worldPosition, worldRotation);

            // Stop LocomotionAnimator from forcing standing Idle on a seated body.
            SetExternalLocomotion(true);
            _hasActiveSeatedClip = TryPlaySeatedState();

            // Without a real sitting/driving clip, hide a standing mesh instead of standing through the seat.
            RefreshVisualState();
        }

        public void PlaceStanding(Vector3 worldPosition, Quaternion worldRotation, bool controlled, bool enableTorchInput)
        {
            EnsureInitialized();
            // Disable CharacterController while teleporting so it cannot push the root into geometry.
            if (_controller != null) _controller.enabled = false;
            if (_firstPerson != null) _firstPerson.enabled = false;

            transform.SetPositionAndRotation(worldPosition, worldRotation);
            _isSeated = false;
            _isControlled = controlled;
            _hasActiveSeatedClip = false;
            SetExternalLocomotion(false);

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

            RefreshVisualState();
            if (_animator != null && _animator.runtimeAnimatorController != null)
            {
                // LocomotionAnimator drives its own Move blend tree when active; for non-locomotion controllers only.
                LocomotionAnimator loco = GetComponentInChildren<LocomotionAnimator>(true);
                if (loco == null) PlayStateIfAvailable("Idle");
            }
        }

        /// <summary>
        /// Called by MultiCharacterDirector whenever camera ownership changes so an active
        /// seated body can hide its head bone while an inactive NPC restores its own.
        /// </summary>
        public void SetPresentationControlled(bool controlled)
        {
            _isControlled = controlled;
            RefreshVisualState();
        }

        private void RefreshVisualState()
        {
            if (_visualRoot == null) return;
            CacheHeadBone();

            if (_isSeated)
            {
                bool showSeated = _hasActiveSeatedClip;
                SetVisualVisible(showSeated);
                SetHeadHidden(showSeated && _isControlled);
                return;
            }

            bool riggedBody = _animator != null && _animator.isHuman && _headBone != null;
            // In first person show a rigged body (head hidden); never put an unrigged statue inside the camera.
            bool show = !_isControlled || riggedBody || (_showBodyInFirstPerson && riggedBody);

            SetVisualVisible(show);
            SetHeadHidden(show && _isControlled && riggedBody);
        }

        private void SetHeadHidden(bool hidden)
        {
            if (_headBone == null) return;
            Vector3 target = hidden ? Vector3.zero : _headOriginalScale;
            _headBone.localScale = target;
        }

        public void RestoreHeadForCleanup()
        {
            SetHeadHidden(false);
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
                _visualRoot.gameObject.SetActive(visible);
        }

        private void SetExternalLocomotion(bool external)
        {
            LocomotionAnimator loco = GetComponentInChildren<LocomotionAnimator>(true);
            if (loco != null) loco.ExternalControl = external;
        }

        private bool TryPlaySeatedState()
        {
            if (_animator == null || _animator.runtimeAnimatorController == null) return false;
            string[] candidates =
            {
                _seatedStateHint, "sitting idle", "Sitting Idle", "sitting",
                "car idle", "driving", "Driving", "driver idle", "seated idle"
            };
            for (int i = 0; i < candidates.Length; i++)
            {
                string state = candidates[i];
                if (string.IsNullOrEmpty(state)) continue;
                int hash = Animator.StringToHash(state);
                if (_animator.HasState(0, hash))
                {
                    _animator.CrossFadeInFixedTime(hash, 0.2f, 0);
                    return true;
                }
            }
            return false;
        }

        private void PlayStateIfAvailable(string stateName)
        {
            if (_animator == null || _animator.runtimeAnimatorController == null) return;
            int hash = Animator.StringToHash(stateName);
            if (_animator.HasState(0, hash)) _animator.CrossFadeInFixedTime(hash, 0.2f, 0);
        }
    }
}
