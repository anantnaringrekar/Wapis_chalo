using System;
using System.Collections.Generic;
using UnityEngine;

namespace WapisChalo.Core
{
    /// <summary>
    /// Wapis Chalo - Counting mechanic from the PDF:
    /// "The player can count heads at any time. The number on screen is never confirmed,
    /// so they must trust their own eyes."
    ///
    /// Tracks true presence privately for ending logic, and NEVER displays or confirms it to the player.
    /// </summary>
    public sealed class HeadCountSystem : MonoBehaviour
    {
        [Header("Passenger slots in the car (assign GameObjects for Baba, Aai, Aaji, Chinu, etc.)")]
        [SerializeField] private List<GameObject> _passengers = new List<GameObject>();

        [Header("How many the family thinks they have (story truth = 5, chakwa tells lantern lady 'Four')")]
        [SerializeField] private int _expectedFamilyCount = 5;

        private readonly HashSet<GameObject> _hiddenOrAbsent = new HashSet<GameObject>();
        private int _lastPlayerGuess = -1;

        /// <summary>Player's own submitted count. The UI can echo ONLY what the player typed/pressed, never true count.</summary>
        public int LastPlayerGuess => _lastPlayerGuess;
        public event Action<int> OnPlayerSubmittedGuess;

        public void SetPassengerPresent(GameObject passenger, bool present)
        {
            if (passenger == null) return;
            if (present) _hiddenOrAbsent.Remove(passenger);
            else _hiddenOrAbsent.Add(passenger);
        }

        /// <summary>
        /// Call when the player commits to a headcount (e.g. presses 4, 5, 6 on keyboard).
        /// Deliberately does NOT compare or judge their guess on screen.
        /// </summary>
        public void SubmitPlayerGuess(int count)
        {
            _lastPlayerGuess = count;
            OnPlayerSubmittedGuess?.Invoke(count);
            Debug.Log($"[WapisChalo] Tanvi counted: {count} (game does not confirm if right).");
        }

        /// <summary>
        /// INTERNAL ONLY (for scripts/endings). Never show this number to the player HUD.
        /// </summary>
        public int GetHiddenTrueCount()
        {
            int count = 0;
            for (int i = 0; i < _passengers.Count; i++)
            {
                GameObject go = _passengers[i];
                if (go != null && !_hiddenOrAbsent.Contains(go)) count++;
            }
            return count;
        }

        /// <summary>Ending logic helper: is there at least one extra/fake occupant replacing someone?</summary>
        public bool IsCountSuspicious()
        {
            return GetHiddenTrueCount() != _expectedFamilyCount || _lastPlayerGuess != _expectedFamilyCount;
        }
    }
}
