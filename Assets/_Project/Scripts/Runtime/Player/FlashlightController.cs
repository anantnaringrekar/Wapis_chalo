using System;
using UnityEngine;
using UnityEngine.Rendering.HighDefinition;
using WapisChalo.Core;

namespace WapisChalo.Player
{
    /// <summary>
    /// Controls the player's HDRP Spot Light flashlight with battery drain, reloadable cells,
    /// low-battery flicker, and optional camera-follow sway.
    /// </summary>
    public sealed class FlashlightController : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private InputReader _inputReader;
        [SerializeField] private FlashlightConfig _config;
        [SerializeField] private Light _spotLight;
        [SerializeField] private Transform _followTarget;
        [SerializeField] private AudioSource _audioSource;
        [SerializeField] private AudioClip _toggleOnClip;
        [SerializeField] private AudioClip _toggleOffClip;
        [SerializeField] private AudioClip _reloadClip;
        [SerializeField] private AudioClip _emptyClickClip;

        private HDAdditionalLightData _hdLightData;
        private float _batterySeconds;
        private int _spareBatteries;
        private float _flickerSeed;
        private bool _isOn;

        public bool IsOn => _isOn;
        public int SpareBatteries => _spareBatteries;
        public float BatteryNormalized => _config != null && _config.maxBatterySeconds > 0f
            ? Mathf.Clamp01(_batterySeconds / _config.maxBatterySeconds)
            : 1f;

        public event Action<bool> OnToggled;
        public event Action<float> OnBatteryChanged;
        public event Action<int> OnSpareCountChanged;

        private void Awake()
        {
            if (_config == null)
            {
                Debug.LogWarning("[WapisChalo][Flashlight] FlashlightConfig is not assigned; using runtime defaults.", this);
                _config = ScriptableObject.CreateInstance<FlashlightConfig>();
            }

            _batterySeconds = _config.maxBatterySeconds * _config.startingBatteryNormalized;
            _spareBatteries = _config.startingSpareBatteries;
            _flickerSeed = UnityEngine.Random.Range(0f, 100f);

            if (_spotLight != null)
            {
                _spotLight.type = LightType.Spot;
                _spotLight.range = _config.range;
                _spotLight.spotAngle = _config.spotAngle;
                _spotLight.innerSpotAngle = _config.innerSpotAngle;
                _spotLight.useColorTemperature = true;
                _spotLight.colorTemperature = _config.colorTemperature;
                _spotLight.intensity = _config.intensityLumens;
                _spotLight.enabled = false;

                _hdLightData = _spotLight.GetComponent<HDAdditionalLightData>();
                if (_hdLightData != null)
                {
                    _hdLightData.volumetricDimmer = _config.volumetricDimmer;
                }
            }
        }

        private void OnEnable()
        {
            if (_inputReader != null)
            {
                _inputReader.FlashlightPressed += ToggleFlashlight;
                _inputReader.ReloadPressed += ReloadBattery;
            }
        }

        private void OnDisable()
        {
            if (_inputReader != null)
            {
                _inputReader.FlashlightPressed -= ToggleFlashlight;
                _inputReader.ReloadPressed -= ReloadBattery;
            }
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f)
            {
                return;
            }

            if (_followTarget != null && _config.enableSway)
            {
                float t = 1f - Mathf.Exp(-_config.swayFollowSpeed * dt);
                transform.position = _followTarget.position;
                transform.rotation = Quaternion.Slerp(transform.rotation, _followTarget.rotation, t);
            }

            if (!_isOn || _spotLight == null)
            {
                return;
            }

            if (!_config.infiniteBattery)
            {
                _batterySeconds = Mathf.Max(0f, _batterySeconds - dt);
                OnBatteryChanged?.Invoke(BatteryNormalized);

                if (_batterySeconds <= 0f)
                {
                    SetLightState(false, playSound: true);
                    return;
                }
            }

            float multiplier = 1f;
            if (!_config.infiniteBattery && BatteryNormalized < _config.lowBatteryFlickerThreshold)
            {
                float noise = Mathf.PerlinNoise(_flickerSeed, Time.time * 18f);
                float severity = 1f - (BatteryNormalized / Mathf.Max(0.001f, _config.lowBatteryFlickerThreshold));
                if (noise < 0.35f + severity * 0.3f)
                {
                    multiplier = Mathf.Lerp(1f, _config.minFlickerMultiplier, severity);
                }
            }

            _spotLight.intensity = _config.intensityLumens * multiplier;
        }

        public void ForceOff()
        {
            _isOn = false;
            if (_spotLight != null) _spotLight.enabled = false;
            OnToggled?.Invoke(false);
        }

        public void ToggleFlashlight()
        {
            if (GameStateManager.Instance != null && GameStateManager.Instance.CurrentState != GameState.Playing)
            {
                return;
            }

            if (!_isOn && !_config.infiniteBattery && _batterySeconds <= 0f)
            {
                PlayClip(_emptyClickClip);
                return;
            }

            SetLightState(!_isOn, playSound: true);
        }

        public void ReloadBattery()
        {
            if (GameStateManager.Instance != null && GameStateManager.Instance.CurrentState != GameState.Playing)
            {
                return;
            }

            if (_spareBatteries <= 0 || BatteryNormalized >= 0.99f)
            {
                return;
            }

            _spareBatteries--;
            _batterySeconds = _config.maxBatterySeconds;
            PlayClip(_reloadClip);

            OnSpareCountChanged?.Invoke(_spareBatteries);
            OnBatteryChanged?.Invoke(1f);
        }

        public void AddBatteries(int amount)
        {
            if (amount <= 0)
            {
                return;
            }

            _spareBatteries += amount;
            OnSpareCountChanged?.Invoke(_spareBatteries);
        }

        private void SetLightState(bool on, bool playSound)
        {
            _isOn = on;
            if (_spotLight != null)
            {
                _spotLight.enabled = on;
                if (on)
                {
                    _spotLight.intensity = _config.intensityLumens;
                }
            }

            if (playSound)
            {
                PlayClip(on ? _toggleOnClip : _toggleOffClip);
            }

            OnToggled?.Invoke(_isOn);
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
