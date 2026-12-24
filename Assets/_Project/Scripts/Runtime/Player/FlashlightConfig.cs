using UnityEngine;

namespace WapisChalo.Player
{
    [CreateAssetMenu(menuName = "Wapis Chalo/Player/Flashlight Config", fileName = "FlashlightConfig")]
    public sealed class FlashlightConfig : ScriptableObject
    {
        [Header("HDRP Spot Light")]
        [Min(1f)] public float intensityLumens = 420f;
        [Min(1f)] public float range = 22f;
        [Range(15f, 120f)] public float spotAngle = 52f;
        [Range(5f, 90f)] public float innerSpotAngle = 24f;
        [Range(1500f, 10000f)] public float colorTemperature = 5400f;
        [Range(0f, 2f)] public float volumetricDimmer = 0.85f;

        [Header("Battery")]
        public bool infiniteBattery = false;
        [Min(1f)] public float maxBatterySeconds = 240f;
        [Range(0f, 1f)] public float startingBatteryNormalized = 1f;
        [Min(0)] public int startingSpareBatteries = 1;
        [Range(0.05f, 0.4f)] public float lowBatteryFlickerThreshold = 0.22f;
        [Range(0f, 1f)] public float minFlickerMultiplier = 0.25f;

        [Header("Sway / Lag")]
        public bool enableSway = true;
        [Min(1f)] public float swayFollowSpeed = 14f;
    }
}
