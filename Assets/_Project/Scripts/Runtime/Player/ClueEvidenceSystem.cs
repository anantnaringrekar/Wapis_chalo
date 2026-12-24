using System;
using System.Collections.Generic;
using UnityEngine;

namespace WapisChalo.Core
{
    public enum ClueType
    {
        ChakwaTellsRulesEarly,
        MilestoneLoop,
        ChinuSaysDidiSlip,        // Called "Didi" instead of "Tai", or called Tai/Didi wrong for context
        WrongDoorEntry,           // Came back in opposite door without crossing headlights
        LanternLadyCountsFour,    // Counted 4 instead of 5
        IdenticalOtherCar,        // Other hatchback mouthed "Count"
        TyreInstantlyFixed,       // Puncture tyre magically fine + no headlights
        ChilliPaperEaten,         // Baba eats chilli/paper despite ulcer
        AartiLooping,             // Hums same aarti line over and over
        KickingMissing,           // Chinu asleep but never kicks Tanvi
        MouthNotEyes              // Player proved gaze rule on the driver
    }

    public enum WapisEnding
    {
        Undecided,
        Ending_Four_Loop,        // Trusted fake / wrong door / replacement horror
        Ending_Silence,          // Phone dead or <1% when rescue call needed -> no warning, loop
        Ending_One_Canon,        // Survived & got Chinu's call (14% -> >=1%), but boy on shoulder... ("One")
        Ending_WapisChalo_True,  // Best ending: enough proof + went back for Chinu + applied rules
        Ending_ReplacementSacrifice // Final level failed: got out, but something rode home with them
    }

    /// <summary>
    /// Records observed proof during the drive. Baba/Aai only believe warnings backed by proof,
    /// and this evidence gates which endings are reachable.
    /// </summary>
    public sealed class ClueEvidenceSystem : MonoBehaviour
    {
        private readonly HashSet<ClueType> _observed = new HashSet<ClueType>();

        public int ObservedCount => _observed.Count;
        public event Action<ClueType> OnClueDiscovered;

        public void RecordClue(ClueType clue)
        {
            if (_observed.Add(clue))
            {
                OnClueDiscovered?.Invoke(clue);
                Debug.Log($"[WapisChalo] Clue logged ({_observed.Count} total): {clue}");
            }
        }

        public bool HasClue(ClueType clue)
        {
            return _observed.Contains(clue);
        }

        public IReadOnlyCollection<ClueType> AllObserved()
        {
            return _observed;
        }

        /// <summary>
        /// Decides the ending outcome from story state at the climax.
        /// </summary>
        public WapisEnding EvaluateEnding(
            BatteryManager battery,
            bool openedDoorForWrongOne,
            bool wentBackForChinuInFinalLevel,
            bool finalLevelIdentifiedRealBoy,
            bool finalLevelFailedRule)
        {
            if (openedDoorForWrongOne)
            {
                return WapisEnding.Ending_Four_Loop;
            }

            // Battery check mirrors PDF: "save 1 percent for the last call, or get a different ending with silence."
            bool canCall = battery != null && battery.TryMakeFinalCall();
            if (!canCall && !wentBackForChinuInFinalLevel)
            {
                return WapisEnding.Ending_Silence;
            }

            if (!wentBackForChinuInFinalLevel)
            {
                // PDF's ending: family home, Chinu still asleep on shoulder -> phone call -> "Who was that, Didi?"
                return WapisEnding.Ending_One_Canon;
            }

            if (finalLevelFailedRule)
            {
                return WapisEnding.Ending_ReplacementSacrifice;
            }

            if (finalLevelIdentifiedRealBoy && ObservedCount >= 3)
            {
                return WapisEnding.Ending_WapisChalo_True;
            }

            // Went back with too little evidence or picked wrong boy -> horror cost.
            return WapisEnding.Ending_ReplacementSacrifice;
        }
    }
}
