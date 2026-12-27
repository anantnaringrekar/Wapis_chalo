using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using WapisChalo.MultiCharacter;

namespace WapisChalo.Editor
{
    /// <summary>
    /// One-click Round-1 scene repair that keeps the user's current scene layout and road objects.
    /// It only fixes serialized character-body references and moves story stop overlays out from
    /// under an inactive legacy parent so they can become visible during play.
    /// </summary>
    public static class Round1SceneRepair
    {
        [MenuItem("Wapis Chalo/Realism Review/Apply Round 1 Repair To Open Scene")]
        public static void Apply()
        {
            List<CharacterActor> actors = new List<CharacterActor>();
            foreach (CharacterActor actor in Resources.FindObjectsOfTypeAll<CharacterActor>())
            {
                if (!actor.gameObject.scene.IsValid()) continue;
                actor.EnsureInitialized();
                EditorUtility.SetDirty(actor);

                SerializedObject so = new SerializedObject(actor);
                if (so.FindProperty("_visualRoot") != null) so.FindProperty("_visualRoot").objectReferenceValue = actor.VisualRoot;
                if (so.FindProperty("_animator") != null) so.FindProperty("_animator").objectReferenceValue = actor.Animator;
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorSceneManager.MarkSceneDirty(actor.gameObject.scene);
                actors.Add(actor);
            }

            int movedOverlays = 0;
            foreach (StoryStopEnvironmentDirector env in Resources.FindObjectsOfTypeAll<StoryStopEnvironmentDirector>())
            {
                if (!env.gameObject.scene.IsValid()) continue;
                env.EnsureOverlayRootsDetached();
                EditorUtility.SetDirty(env);
                EditorSceneManager.MarkSceneDirty(env.gameObject.scene);
                movedOverlays++;
            }

            AssetDatabase.SaveAssets();
            foreach (UnityEngine.SceneManagement.Scene scene in new[] { UnityEngine.SceneManagement.SceneManager.GetActiveScene() })
            {
                if (scene.IsValid() && !string.IsNullOrEmpty(scene.path)) EditorSceneManager.SaveScene(scene);
            }

            Debug.Log($"[WapisChalo][Round1] Repaired {actors.Count} character actors and {movedOverlays} stop environment director(s).");
            EditorUtility.DisplayDialog("Round 1 Scene Repair Complete",
                "Scene repaired and saved.\n\n" +
                "1) Optional wet-road texture refresh: run Tools > Build Konkan Road once (rebuilds KonkanRoad; add jungle models to the Jungle folders first if you want trees scattered).\n" +
                "2) Optional seated character animation: drop a Mixamo/Humanoid clip named 'sitting idle.fbx' or 'driving.fbx' into Assets/_Project/Art/Animations/ActionAdventure/, then run Tools > Build All Family Animations.\n" +
                "3) Press Play and press F9 to save clean review screenshots into ProjectRoot/ReviewShots/ (HUD-free). Send the PNGs back for the ugly-first judge pass.",
                "OK");
        }
    }
}
