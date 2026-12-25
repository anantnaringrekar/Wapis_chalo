using UnityEngine;
using WapisChalo.Interaction;

namespace WapisChalo.MultiCharacter
{
    /// <summary>
    /// Rotates the real car door bone (Door_L_JNT) smoothly. Interaction uses a dedicated
    /// BoxCollider proxy because the FBX importer currently creates no mesh colliders.
    /// </summary>
    public sealed class CarDoorInteractable : MonoBehaviour, IInteractable
    {
        [SerializeField] private Transform _hingeJoint;
        [SerializeField] private float _openAngle = -62f;
        [SerializeField] private float _openSpeed = 4.5f;
        [SerializeField] private bool _startsOpen;
        [SerializeField] private string _openPrompt = "Open car door";
        [SerializeField] private string _closePrompt = "Close car door";

        private bool _isOpen;
        private Quaternion _baseLocalRotation;
        private float _currentAngle;

        public bool IsOpen => _isOpen;
        public string InteractionPrompt => _isOpen ? _closePrompt : _openPrompt;

        public void Configure(Transform hingeJoint, float openAngle, bool startsOpen)
        {
            _hingeJoint = hingeJoint;
            _openAngle = openAngle;
            _startsOpen = startsOpen;
        }

        private void Awake()
        {
            if (_hingeJoint == null) _hingeJoint = transform;
            _baseLocalRotation = _hingeJoint.localRotation;
            _isOpen = _startsOpen;
            _currentAngle = _isOpen ? _openAngle : 0f;
            ApplyAngle(_currentAngle);
        }

        private void Update()
        {
            float target = _isOpen ? _openAngle : 0f;
            if (Mathf.Abs(_currentAngle - target) > 0.05f)
            {
                _currentAngle = Mathf.Lerp(_currentAngle, target, 1f - Mathf.Exp(-_openSpeed * Time.deltaTime));
                ApplyAngle(_currentAngle);
            }
        }

        public bool CanInteract(GameObject interactor) => true;

        public void Interact(GameObject interactor)
        {
            SetOpen(!_isOpen);
        }

        public void SetOpen(bool open)
        {
            _isOpen = open;
        }

        private void ApplyAngle(float yOffset)
        {
            if (_hingeJoint == null) return;
            _hingeJoint.localRotation = _baseLocalRotation * Quaternion.Euler(0f, yOffset, 0f);
        }
    }
}
