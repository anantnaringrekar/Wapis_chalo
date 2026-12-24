using UnityEngine;

namespace WapisChalo.Player
{
    [CreateAssetMenu(menuName = "Wapis Chalo/Player/Movement Config", fileName = "PlayerMovementConfig")]
    public sealed class PlayerMovementConfig : ScriptableObject
    {
        [Header("Speeds (m/s)")]
        [Min(0.5f)] public float walkSpeed = 2.6f;
        [Min(0.5f)] public float sprintSpeed = 5.0f;
        [Min(0.3f)] public float crouchSpeed = 1.4f;
        [Min(1f)] public float acceleration = 12f;
        [Min(1f)] public float deceleration = 14f;

        [Header("Jump & Gravity")]
        public bool allowJump = true;
        [Min(0f)] public float jumpHeight = 0.85f;
        public float gravity = -19.62f;

        [Header("Crouch")]
        public bool toggleCrouch = true;
        [Min(0.8f)] public float standingHeight = 1.8f;
        [Min(0.5f)] public float crouchHeight = 1.1f;
        [Min(0.4f)] public float standingCameraHeight = 1.62f;
        [Min(0.3f)] public float crouchCameraHeight = 0.94f;
        [Min(1f)] public float crouchTransitionSpeed = 10f;
        public LayerMask ceilingMask = ~0;

        [Header("Stamina")]
        [Min(1f)] public float maxStamina = 100f;
        [Min(0f)] public float sprintDrainPerSecond = 20f;
        [Min(0f)] public float regenPerSecond = 14f;
        [Min(0f)] public float regenDelay = 1.1f;
        [Range(0.05f, 0.5f)] public float exhaustedRecoverThreshold = 0.25f;

        [Header("Look")]
        [Min(0.01f)] public float mouseSensitivity = 0.14f;
        [Min(1f)] public float gamepadSensitivity = 140f;
        [Range(-89f, -10f)] public float minPitch = -80f;
        [Range(10f, 89f)] public float maxPitch = 80f;
        public bool invertY = false;

        [Header("Head Bob")]
        public bool enableHeadBob = true;
        [Min(0f)] public float walkBobFrequency = 8.5f;
        [Min(0f)] public float sprintBobFrequency = 12.5f;
        [Min(0f)] public float crouchBobFrequency = 5.5f;
        [Min(0f)] public float bobHorizontalAmplitude = 0.025f;
        [Min(0f)] public float bobVerticalAmplitude = 0.035f;

        [Header("Lean / Peek")]
        public bool enableLean = true;
        [Range(0f, 25f)] public float leanRollAngle = 12f;
        [Range(0f, 0.5f)] public float leanHorizontalOffset = 0.28f;
        [Min(1f)] public float leanSpeed = 9f;
    }
}
