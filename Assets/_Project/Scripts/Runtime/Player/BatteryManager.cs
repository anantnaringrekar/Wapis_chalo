using System;
using UnityEngine;

namespace WapisChalo.Core
{
    /// <summary>
    /// Wapis Chalo - Phone battery rules from the script:
    /// Starts at 14%. Torch and camera drain it.
    /// Player must keep at least 1% for Chinu's final call (Part 13), or gets the Silence path.
    /// </summary>
    public sealed class BatteryManager : MonoBehaviour
    {
        [Header("Starting Battery (script = 14%)")]
        [SerializeField, Range(0f, 100f)] private float _startingBattery = 14f;

        [Header("Reserve needed for the final call (Part 13)")]
        [SerializeField, Range(0f, 20f)] private float _finalCallCostPercent = 1f;

        [Header("Drain rates (percent per second while active)")]
        [SerializeField] private float _torchDrainPerSecond = 0.08f;
        [SerializeField] private float _cameraDrainPerSecond = 0.12f;
        [SerializeField] private float _passiveDrainPerSecond = 0.002f;

        [Header("Optional callbacks")]
        [SerializeField] private Light _torchLightReference;

        private float _currentBattery;
        private bool _torchActive;
        private bool _cameraActive;

        public float CurrentBattery => _currentBattery;
        public bool IsPhoneDead => _currentBattery <= 0f;
        public bool HasFinalCallReserve => _currentBattery >= _finalCallCostPercent;
        public bool IsTorchActive => _torchActive;

        /// <summary>Fired whenever battery changes (passes current percent).</summary>
        public event Action<float> OnBatteryChanged;

        /// <summary>Fired once when battery reaches 0 and phone dies.</summary>
        public event Action OnPhoneDied;

        private void Awake()
        {
            _currentBattery = Mathf.Clamp(_startingBattery, 0f, 100f);
            ApplyTorchVisual();
            OnBatteryChanged?.Invoke(_currentBattery);
        }

        private void Update()
        {
            if (IsPhoneDead) return;

            float drain = _passiveDrainPerSecond;
            if (_torchActive) drain += _torchDrainPerSecond;
            if (_cameraActive) drain += _cameraDrainPerSecond;

            if (drain <= 0f) return;
            DrainBattery(drain * Time.deltaTime);
        }

        public void SetTorchActive(bool active)
        {
            if (IsPhoneDead)
            {
                _torchActive = false;
                ApplyTorchVisual();
                return;
            }

            _torchActive = active;
            ApplyTorchVisual();
        }

        public void ToggleTorch()
        {
            SetTorchActive(!_torchActive);
        }

        public void SetCameraActive(bool active)
        {
            _cameraActive = active && !IsPhoneDead;
        }

        /// <summary>Spend battery instantly (e.g. turning on flash or taking a photo).</summary>
        public void SpendInstant(float percent)
        {
            DrainBattery(Mathf.Max(0f, percent));
        }

        /// <summary>
        /// Attempt Chinu's call at the end. Returns true if there is enough battery to connect.
        /// Spends the call cost on success.
        /// </summary>
        public bool TryMakeFinalCall()
        {
            if (IsPhoneDead || _currentBattery < _finalCallCostPercent)
            {
                return false;
            }

            DrainBattery(_finalCallCostPercent);
            return true;
        }

        private void DrainBattery(float amount)
        {
            if (amount <= 0f || _currentBattery <= 0f) return;

            float previous = _currentBattery;
            _currentBattery = Mathf.Clamp(_currentBattery - amount, 0f, 100f);

            if (_currentBattery <= 0f)
            {
                _torchActive = false;
                _cameraActive = false;
                ApplyTorchVisual();
                OnPhoneDied?.Invoke();
            }

            if (!Mathf.Approximately(previous, _currentBattery))
            {
                OnBatteryChanged?.Invoke(_currentBattery);
            }
        }

        private void ApplyTorchVisual()
        {
            if (_torchLightReference != null)
            {
                _torchLightReference.enabled = _torchActive;
            }
        }

        [ContextMenu("Debug: Reset to 14%")]
        private void DebugResetBattery()
        {
            _currentBattery = Mathf.Clamp(_startingBattery, 0f, 100f);
            _torchActive = false;
            _cameraActive = false;
            ApplyTorchVisual();
            OnBatteryChanged?.Invoke(_currentBattery);
        }
    }
}
