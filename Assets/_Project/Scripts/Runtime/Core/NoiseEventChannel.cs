using System;
using UnityEngine;

namespace WapisChalo.Core
{
    public readonly struct NoiseEvent
    {
        public readonly Vector3 Position;
        public readonly float Radius;
        public readonly float Intensity;
        public readonly string SourceTag;

        public NoiseEvent(Vector3 position, float radius, float intensity, string sourceTag)
        {
            Position = position;
            Radius = radius;
            Intensity = intensity;
            SourceTag = sourceTag;
        }
    }

    /// <summary>
    /// Decoupled event channel for gameplay sound emissions (footsteps, doors, dropped items).
    /// Enemy hearing sensors subscribe here in Phase 4 without coupling directly to the player.
    /// </summary>
    [CreateAssetMenu(menuName = "Wapis Chalo/Core/Noise Event Channel", fileName = "NoiseEventChannel")]
    public sealed class NoiseEventChannel : ScriptableObject
    {
        public event Action<NoiseEvent> OnNoiseEmitted;

        public void Raise(Vector3 position, float radius, float intensity = 1f, string sourceTag = "Generic")
        {
            OnNoiseEmitted?.Invoke(new NoiseEvent(position, radius, intensity, sourceTag));
        }

        private void OnDisable()
        {
            // Prevent lingering delegates across domain-reload-disabled play sessions.
            OnNoiseEmitted = null;
        }
    }
}
