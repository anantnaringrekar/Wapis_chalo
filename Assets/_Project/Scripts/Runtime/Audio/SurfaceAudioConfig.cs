using System;
using UnityEngine;

namespace WapisChalo.Audio
{
    [Serializable]
    public struct SurfaceFootstepEntry
    {
        public string surfaceTag;
        public AudioClip[] clips;
        [Range(0f, 1f)] public float volume;
        [Min(0.1f)] public float walkNoiseRadius;
        [Min(0.1f)] public float sprintNoiseRadius;
        [Min(0.1f)] public float crouchNoiseRadius;
    }

    [CreateAssetMenu(menuName = "Wapis Chalo/Audio/Surface Audio Config", fileName = "SurfaceAudioConfig")]
    public sealed class SurfaceAudioConfig : ScriptableObject
    {
        [Header("Default Fallback")]
        public AudioClip[] defaultClips;
        [Range(0f, 1f)] public float defaultVolume = 0.55f;
        [Min(0.1f)] public float defaultWalkNoiseRadius = 6f;
        [Min(0.1f)] public float defaultSprintNoiseRadius = 14f;
        [Min(0.1f)] public float defaultCrouchNoiseRadius = 2.5f;

        [Header("Surface Overrides (by Tag)")]
        public SurfaceFootstepEntry[] surfaces = new SurfaceFootstepEntry[]
        {
            new SurfaceFootstepEntry { surfaceTag = "Surface_Concrete", volume = 0.55f, walkNoiseRadius = 6f, sprintNoiseRadius = 15f, crouchNoiseRadius = 2.5f },
            new SurfaceFootstepEntry { surfaceTag = "Surface_Wood", volume = 0.65f, walkNoiseRadius = 8f, sprintNoiseRadius = 17f, crouchNoiseRadius = 3.5f },
            new SurfaceFootstepEntry { surfaceTag = "Surface_Metal", volume = 0.72f, walkNoiseRadius = 10f, sprintNoiseRadius = 20f, crouchNoiseRadius = 4f },
            new SurfaceFootstepEntry { surfaceTag = "Surface_Water", volume = 0.68f, walkNoiseRadius = 9f, sprintNoiseRadius = 18f, crouchNoiseRadius = 4f },
            new SurfaceFootstepEntry { surfaceTag = "Surface_Dirt", volume = 0.48f, walkNoiseRadius = 5f, sprintNoiseRadius = 12f, crouchNoiseRadius = 2f },
            new SurfaceFootstepEntry { surfaceTag = "Surface_Grass", volume = 0.42f, walkNoiseRadius = 4.5f, sprintNoiseRadius = 11f, crouchNoiseRadius = 1.8f }
        };

        [Header("Stride Distances (meters)")]
        [Min(0.4f)] public float walkStride = 1.65f;
        [Min(0.4f)] public float sprintStride = 2.25f;
        [Min(0.3f)] public float crouchStride = 1.2f;

        [Header("Pitch Variation")]
        [Range(0.7f, 1.0f)] public float minPitch = 0.92f;
        [Range(1.0f, 1.3f)] public float maxPitch = 1.08f;

        public bool TryGetEntry(string tag, out SurfaceFootstepEntry entry)
        {
            if (surfaces != null && !string.IsNullOrEmpty(tag))
            {
                for (int i = 0; i < surfaces.Length; i++)
                {
                    if (string.Equals(surfaces[i].surfaceTag, tag, StringComparison.Ordinal))
                    {
                        entry = surfaces[i];
                        return true;
                    }
                }
            }

            entry = default;
            return false;
        }
    }
}
