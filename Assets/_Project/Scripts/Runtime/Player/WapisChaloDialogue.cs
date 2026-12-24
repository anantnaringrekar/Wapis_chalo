using System;
using System.Collections.Generic;
using UnityEngine;

namespace WapisChalo.Core
{
    /// <summary>
    /// Pure data + parser for the Wapis Chalo branching dialogue JSON.
    /// Uses only Unity's built-in JsonUtility (no third-party packages).
    /// Place the JSON TextAsset in Assets/_Project/Data/ and call:
    ///   DialogueDatabase db = WapisChaloDialogueParser.Parse(jsonAsset.text);
    ///   DialogueNode current = db.FindNode("part10_bridge");
    /// </summary>
    [Serializable]
    public sealed class DialogueChoice
    {
        public string text;
        public string nextId;
        public string requiredClue = "None";     // ClueType name, or "None"
        public string grantsClue = "None";       // ClueType name, or "None"
        public float batteryCost = 0f;           // Percent drained by this action
        public string leadsToEnding = "Undecided"; // WapisEnding name, or "Undecided"
        public string devNote;                   // Shown to devs only, not on screen
    }

    [Serializable]
    public sealed class DialogueNode
    {
        public string id;
        public string chapter;
        public string speaker;                   // Narrator, Tanvi, Baba, Aai, Aaji, Chinu, Lantern Woman, Phone_Voice...
        public string text;
        public string grantClueOnEnter = "None";
        public float batteryDrainOnEnter = 0f;
        public bool triggersFinalCall = false;   // If true: check BatteryManager.TryMakeFinalCall() before advancing
        public string fallbackNextId;            // Used ONLY when triggersFinalCall is true and battery check fails
        public string nextId;                    // Next linear node id, or empty "" when choices or ending follow
        public string endingId = "Undecided";     // WapisEnding name if this node ends the game, else "Undecided"
        public List<DialogueChoice> choices = new List<DialogueChoice>();

        public bool IsEndingNode
        {
            get { return endingId != "Undecided"; }
        }

        public List<DialogueChoice> GetAvailableChoices(ClueEvidenceSystem evidence)
        {
            List<DialogueChoice> result = new List<DialogueChoice>();
            for (int i = 0; i < choices.Count; i++)
            {
                DialogueChoice c = choices[i];
                bool ok = string.IsNullOrEmpty(c.requiredClue) || c.requiredClue == "None";
                if (!ok && evidence != null)
                {
                    ClueType parsed;
                    if (Enum.TryParse(c.requiredClue, out parsed)) ok = evidence.HasClue(parsed);
                }
                if (ok) result.Add(c);
            }
            return result;
        }
    }

    [Serializable]
    public sealed class DialogueDatabase
    {
        public List<DialogueNode> nodes = new List<DialogueNode>();

        public DialogueNode FindNode(string id)
        {
            for (int i = 0; i < nodes.Count; i++)
            {
                if (nodes[i].id == id) return nodes[i];
            }
            return null;
        }
    }

    public static class WapisChaloDialogueParser
    {
        public static DialogueDatabase Parse(string json)
        {
            if (string.IsNullOrEmpty(json))
            {
                Debug.LogError("[WapisChalo] Dialogue JSON was null or empty.");
                return new DialogueDatabase();
            }
            return JsonUtility.FromJson<DialogueDatabase>(json);
        }
    }
}
