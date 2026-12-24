using UnityEngine;
using WapisChalo.Core;

namespace WapisChalo.Interaction
{
    /// <summary>
    /// Hinged horror door supporting open/close, smooth interpolation, lock state, audio hooks,
    /// and AI noise emission.
    /// </summary>
    public sealed class DoorInteractable : MonoBehaviour, IInteractable
    {
        [Header("Hinge")]
        [SerializeField] private Transform _hingePivot;
        [SerializeField] private float _closedAngle = 0f;
        [SerializeField] private float _openAngle = 95f;
        [Min(0.5f)] [SerializeField] private float _openSpeed = 4.5f;
        [SerializeField] private bool _startsOpen;

        [Header("Lock")]
        [SerializeField] private bool _isLocked;
        [SerializeField] private string _lockedPrompt = "Locked";
        [SerializeField] private string _openPrompt = "Open Door";
        [SerializeField] private string _closePrompt = "Close Door";

        [Header("Audio & AI Noise")]
        [SerializeField] private AudioSource _audioSource;
        [SerializeField] private AudioClip _openClip;
        [SerializeField] private AudioClip _closeClip;
        [SerializeField] private AudioClip _lockedClip;
        [SerializeField] private NoiseEventChannel _noiseChannel;
        [Min(0f)] [SerializeField] private float _doorNoiseRadius = 10f;

        private bool _isOpen;
        private float _currentAngle;

        public bool IsOpen => _isOpen;
        public bool IsLocked => _isLocked;

        public string InteractionPrompt => _isLocked ? _lockedPrompt : (_isOpen ? _closePrompt : _openPrompt);

        private void Awake()
        {
            if (_hingePivot == null)
            {
                _hingePivot = transform;
            }

            _isOpen = _startsOpen;
            _currentAngle = _isOpen ? _openAngle : _closedAngle;
            ApplyAngle();
        }

        private void Update()
        {
            float target = _isOpen ? _openAngle : _closedAngle;
            if (Mathf.Abs(_currentAngle - target) > 0.05f)
            {
                _currentAngle = Mathf.Lerp(_currentAngle, target, 1f - Mathf.Exp(-_openSpeed * Time.deltaTime));
                ApplyAngle();
            }
        }

        public bool CanInteract(GameObject interactor) => true;

        public void Interact(GameObject interactor)
        {
            if (_isLocked)
            {
                PlayClip(_lockedClip);
                _noiseChannel?.Raise(transform.position, _doorNoiseRadius * 0.6f, 0.7f, "DoorLocked");
                return;
            }

            _isOpen = !_isOpen;
            PlayClip(_isOpen ? _openClip : _closeClip);
            _noiseChannel?.Raise(transform.position, _doorNoiseRadius, 1f, "Door");
        }

        public void Unlock()
        {
            _isLocked = false;
        }

        public void SetLocked(bool locked)
        {
            _isLocked = locked;
        }

        private void ApplyAngle()
        {
            Vector3 euler = _hingePivot.localEulerAngles;
            euler.y = _currentAngle;
            _hingePivot.localEulerAngles = euler;
        }

        private void PlayClip(AudioClip clip)
        {
            if (_audioSource != null && clip != null)
            {
                _audioSource.PlayOneShot(clip);
            }
        }
    }
}
