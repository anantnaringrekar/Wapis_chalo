using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class BuildFamilyAnimator
{
    const string Folder = "Assets/_Project/Art/Animations/ActionAdventure";
    const string Output = "Assets/_Project/Art/Animations/FamilyLocomotion.controller";

    [MenuItem("Tools/Build All Family Animations")]
    static void Build()
    {
        var clips = new SortedDictionary<string, AnimationClip>();
        foreach (var guid in AssetDatabase.FindAssets("t:Model", new[] { Folder }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            var importer = AssetImporter.GetAtPath(path) as ModelImporter;
            if (importer == null || importer.defaultClipAnimations.Length == 0) continue;

            string file = Path.GetFileNameWithoutExtension(path).ToLower();
            string name = file.Substring(file.IndexOf('@') + 1);
            bool loop = name.Contains("idle") || name.Contains("walk") || name.Contains("running") || name.Contains("sneak");

            importer.animationType = ModelImporterAnimationType.Human;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            var settings = importer.defaultClipAnimations;
            foreach (var c in settings)
            {
                c.loopTime = loop && !name.Contains("jumping");
                c.lockRootRotation = c.lockRootHeightY = c.lockRootPositionXZ = true;
                c.keepOriginalOrientation = c.keepOriginalPositionY = true;
            }
            importer.clipAnimations = settings;
            importer.SaveAndReimport();

            foreach (var asset in AssetDatabase.LoadAllAssetsAtPath(path))
                if (asset is AnimationClip clip && !clip.name.StartsWith("__")) clips[name] = clip;
        }

        AnimationClip Get(string key) => clips.TryGetValue(key, out var c) ? c : null;
        AnimationClip idle = Get("idle"), walk = Get("walking"), run = Get("running");
        if (!idle || !walk || !run) { Debug.LogError("idle, walking or running not found in " + Folder); return; }

        var controller = AnimatorController.CreateAnimatorControllerAtPath(Output);
        controller.AddParameter("Speed", AnimatorControllerParameterType.Float);
        controller.AddParameter("Side", AnimatorControllerParameterType.Float);
        var machine = controller.layers[0].stateMachine;

        var move = controller.CreateBlendTreeInController("Move", out BlendTree tree);
        tree.blendParameter = "Speed";
        tree.useAutomaticThresholds = false;
        tree.AddChild(idle, 0f);
        tree.AddChild(walk, 1.5f);
        tree.AddChild(run, 3f);
        machine.defaultState = move;

        var left = Get("crouched sneaking left");
        var right = Get("crouched sneaking right");
        var low = Get("crouching idle") ?? Get("crouched idle");
        if (left && right && low)
        {
            controller.CreateBlendTreeInController("Crouch", out BlendTree crouch);
            crouch.blendParameter = "Side";
            crouch.useAutomaticThresholds = false;
            crouch.AddChild(left, -1f);
            crouch.AddChild(low, 0f);
            crouch.AddChild(right, 1f);
        }
        if (Get("jumping up")) machine.AddState("Jump").motion = Get("jumping up");
        if (Get("falling idle")) machine.AddState("Fall").motion = Get("falling idle");

        var extras = new List<string>();
        foreach (var pair in clips)
        {
            machine.AddState(pair.Key).motion = pair.Value;
            extras.Add(pair.Key);
        }

        var users = Object.FindObjectsByType<LocomotionAnimator>(FindObjectsInactive.Include);
        foreach (var user in users)
        {
            var animator = user.GetComponent<Animator>();
            if (!animator) continue;
            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;
            user.extraStates = extras;
            EditorUtility.SetDirty(animator);
            EditorUtility.SetDirty(user);
        }
        EditorSceneManager.MarkAllScenesDirty();
        AssetDatabase.SaveAssets();
        Debug.Log($"Done: {clips.Count} animations, {users.Length} character(s) connected.");
    }
}
