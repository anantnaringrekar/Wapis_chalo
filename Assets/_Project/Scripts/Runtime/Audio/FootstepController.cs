using UnityEngine;
using WapisChalo.Core;
using WapisChalo.Player;

namespace WapisChalo.Audio
{
    /// <summary>
    /// Distance-based surface-aware footstep emitter.
    /// Plays randomized clips per surface tag and broadcasts AI noise events via NoiseEventChannel.
    /// </summary>
    public sealed class FootstepController : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private FirstPersonController _playerController;
        [SerializeField] private SurfaceAudioConfig _config;
        [SerializeField] private AudioSource _audioSource;
        [SerializeField] private NoiseEventChannel _noiseChannel;
        [SerializeField] private LayerMask _groundMask = ~0;

        private float _distanceAccumulator;
        private int _lastClipIndex = -1;

        private void Awake()
        {
            if (_playerController == null)
            {
                _playerController = GetComponent<FirstPersonController>();
            }
        }

        private void Update()
        {
            if (_playerController == null || _config == null)
            {
                return;
            }

            if (GameStateManager.Instance != null && GameStateManager.Instance.CurrentState != GameState.Playing)
            {
                return;
            }

            float speed = _playerController.CurrentSpeed;
            if (!_playerController.IsGrounded || speed < 0.2f)
            {
                _distanceAccumulator = Mathf.Min(_distanceAccumulator, 0.25f);
                return;
            }

            _distanceAccumulator += speed * Time.deltaTime;

            float stride = _playerController.IsCrouching
                ? _config.crouchStride
                : (_playerController.IsSprinting ? _config.sprintStride : _config.walkStride);

            if (_distanceAccumulator >= stride)
            {
                _distanceAccumulator -= stride;
                TriggerFootstep();
            }
        }

        private void TriggerFootstep()
        {
            string surfaceTag = "Untagged";
            Vector3 origin = transform.position + Vector3.up * 0.4f;
            if (Physics.Raycast(origin, Vector3.down, out RaycastHit hit, 1.2f, _groundMask, QueryTriggerInteraction.Ignore))
            {
                surfaceTag = hit.collider.tag;
            }

            AudioClip[] clips = _config.defaultClips;
            float baseVolume = _config.defaultVolume;
            float noiseRadius = GetNoiseRadius(
                _config.defaultWalkNoiseRadius,
                _config.defaultSprintNoiseRadius,
                _config.defaultCrouchNoiseRadius);

            if (_config.TryGetEntry(surfaceTag, out SurfaceFootstepEntry entry))
            {
                if (entry.clips != null && entry.clips.Length > 0)
                {
                    clips = entry.clips;
                }
                baseVolume = entry.volume;
                noiseRadius = GetNoiseRadius(entry.walkNoiseRadius, entry.sprintNoiseRadius, entry.crouchNoiseRadius);
            }

            float volumeScale = _playerController.IsCrouching
                ? 0.5f
                : (_playerController.IsSprinting ? 1.2f : 1.0f);

            if (_audioSource != null && clips != null && clips.Length > 0)
            {
                int index = PickClipIndex(clips.Length);
                AudioClip clip = clips[index];
                if (clip != null)
                {
                    _audioSource.pitch = Random.Range(_config.minPitch, _config.maxPitch);
                    _audioSource.PlayOneShot(clip, Mathf.Clamp01(baseVolume * volumeScale));
                }
            }

            _noiseChannel?.Raise(transform.position, noiseRadius, volumeScale, "Footstep");
        }

        private float GetNoiseRadius(float walk, float sprint, float crouch)
        {
            if (_playerController.IsCrouching)
            {
                return crouch;
            }
            return _playerController.IsSprinting ? sprint : walk;
        }

        private int PickClipIndex(int length)
        {
            if (length <= 1)
            {
                return 0;
            }

            int index = Random.Range(0, length);
            if (index == _lastClipIndex)
            {
                index = (index + 1) % length;
            }
            _lastClipIndex = index;
            return index;
        }
    }
}
