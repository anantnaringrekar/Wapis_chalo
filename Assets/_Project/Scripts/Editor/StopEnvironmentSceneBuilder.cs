using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.HighDefinition;
using WapisChalo.Interaction;
using WapisChalo.MultiCharacter;

namespace WapisChalo.Editor
{
    public sealed class StopEnvironmentBuildResult
    {
        public List<StoryStopEnvironmentDirector.StopLayer> Layers = new List<StoryStopEnvironmentDirector.StopLayer>();
        public List<Light> BaseFlickerLights = new List<Light>();
        public GameObject WorldRoot;
    }

    /// <summary>
    /// Editor-time procedural fallback world. The layout, door hinges, collision,
    /// interaction zones, lighting anchors and story-stop layers are permanent scene objects;
    /// individual tree/rock prefabs can be supplied to replace fallback visuals.
    /// </summary>
    public static class StopEnvironmentSceneBuilder
    {
        private sealed class Context
        {
            public Transform Car;
            public GameObject Root;
            public float GroundY;
            public GameObject TreePrefab;
            public GameObject RockPrefab;
            public Dictionary<string, Material> Materials = new Dictionary<string, Material>();
            public System.Random Rng = new System.Random(40196);

            public float Range(float min, float max)
            {
                return (float)(min + (max - min) * Rng.NextDouble());
            }
        }

        private const string MaterialFolder = "Assets/_Project/Art/Materials/StopEnvironments";

        public static StopEnvironmentBuildResult Build(
            Transform car,
            CarDoorInteractable carDoor,
            Light moonLight,
            GameObject treePrefab,
            GameObject rockPrefab)
        {
            EnsureMaterialFolder();
            Context c = new Context
            {
                Car = car,
                GroundY = car != null ? car.position.y : 0f,
                TreePrefab = treePrefab,
                RockPrefab = rockPrefab
            };

            GameObject old = GameObject.Find("WapisChalo_StoryWorld");
            if (old != null) UnityEngine.Object.DestroyImmediate(old);

            c.Root = new GameObject("WapisChalo_StoryWorld");
            c.Root.transform.position = new Vector3(c.Car != null ? c.Car.position.x : 0f, c.GroundY, c.Car != null ? c.Car.position.z : 0f);
            c.Root.transform.rotation = car != null ? Quaternion.Euler(0f, car.eulerAngles.y, 0f) : Quaternion.identity;

            StopEnvironmentBuildResult result = new StopEnvironmentBuildResult { WorldRoot = c.Root };

            BuildGroundAndRoad(c);
            BuildForestAndBoundaries(c);
            BuildShrine(c, result.BaseFlickerLights);
            BuildTeaStall(c, result.BaseFlickerLights);
            BuildRustedGate(c);

            Transform layersRoot = NewGroup("StopStoryLayers", c.Root.transform).transform;

            result.Layers.Add(BuildHighwayJamLayer(c, layersRoot));
            result.Layers.Add(BuildLoopLayer(c, layersRoot));
            result.Layers.Add(BuildFirstStopLayer(c, layersRoot));
            result.Layers.Add(BuildLanternLayer(c, layersRoot));
            result.Layers.Add(BuildPunctureLayer(c, layersRoot));
            result.Layers.Add(BuildFinalClearingLayer(c, layersRoot));

            for (int i = 0; i < result.Layers.Count; i++)
            {
                GameObject overlay = result.Layers[i].OverlayRoot;
                if (overlay != null) overlay.SetActive(result.Layers[i].Id == StoryStopId.JackfruitFirstStop);
            }

            return result;
        }

        private static void EnsureMaterialFolder()
        {
            if (!AssetDatabase.IsValidFolder(MaterialFolder))
            {
                AssetDatabase.CreateFolder("Assets/_Project/Art/Materials", "StopEnvironments");
            }
        }

        private static Material Mat(Context c, string name, Color color, float smoothness, float metallic = 0f, Color emission = default(Color))
        {
            if (c.Materials.TryGetValue(name, out Material cached)) return cached;
            string path = MaterialFolder + "/" + name + ".mat";
            Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                Shader shader = Shader.Find("HDRP/Lit");
                if (shader == null) shader = Shader.Find("Standard");
                m = new Material(shader);
                AssetDatabase.CreateAsset(m, path);
            }
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
            if (m.HasProperty("_Color")) m.SetColor("_Color", color);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metallic);
            if (emission.maxColorComponent > 0.001f)
            {
                m.EnableKeyword("_EMISSION");
                if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", emission);
            }
            EditorUtility.SetDirty(m);
            c.Materials[name] = m;
            return m;
        }

        private static GameObject NewGroup(string name, Transform parent)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            return go;
        }

        private static GameObject Box(string name, Transform parent, Vector3 localPos, Vector3 localScale, Material mat, bool collider = true, bool ignoreRaycast = false)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = localScale;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            if (!collider)
            {
                Collider col = go.GetComponent<Collider>();
                if (col != null) UnityEngine.Object.DestroyImmediate(col);
            }
            if (ignoreRaycast) go.layer = 2; // Ignore Raycast; physics collision still applies.
            return go;
        }

        private static GameObject Sphere(string name, Transform parent, Vector3 localPos, Vector3 localScale, Material mat, bool collider = false)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = localScale;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            if (!collider)
            {
                Collider col = go.GetComponent<Collider>();
                if (col != null) UnityEngine.Object.DestroyImmediate(col);
            }
            return go;
        }

        private static GameObject CylinderBetween(string name, Transform parent, Vector3 from, Vector3 to, float diameter, Material mat, bool collider = false)
        {
            Vector3 delta = to - from;
            float length = Mathf.Max(0.02f, delta.magnitude);
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = (from + to) * 0.5f;
            go.transform.localRotation = Quaternion.FromToRotation(Vector3.up, delta.normalized);
            go.transform.localScale = new Vector3(diameter, length * 0.5f, diameter);
            go.GetComponent<Renderer>().sharedMaterial = mat;
            if (!collider)
            {
                Collider col = go.GetComponent<Collider>();
                if (col != null) UnityEngine.Object.DestroyImmediate(col);
            }
            return go;
        }

        private static Light PointLight(string name, Transform parent, Vector3 localPos, Color color, float intensity, float range, bool softShadow = false)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            Light light = go.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = color;
            light.intensity = intensity;
            light.range = range;
            light.shadows = softShadow ? LightShadows.Soft : LightShadows.None;
            HDAdditionalLightData hd = go.AddComponent<HDAdditionalLightData>();
            hd.volumetricDimmer = 1f;
            return light;
        }

        private static void BuildGroundAndRoad(Context c)
        {
            Material mud = Mat(c, "Wet_Mud_Ground", new Color(0.055f, 0.05f, 0.038f), 0.48f);
            Material roadMat = Mat(c, "Wet_Blacktop_Road", new Color(0.03f, 0.036f, 0.044f), 0.9f);
            Material puddleMat = Mat(c, "Standing_Water_Puddle", new Color(0.018f, 0.026f, 0.032f), 0.98f);
            Material stripe = Mat(c, "Faded_Road_Paint", new Color(0.62f, 0.61f, 0.54f), 0.45f);
            Material gravel = Mat(c, "Wet_Road_Shoulder", new Color(0.11f, 0.105f, 0.09f), 0.5f);

            Transform group = NewGroup("Ground_Road_WetSurfaces", c.Root.transform).transform;
            Box("Forest_Floor", group, new Vector3(0f, -0.26f, 0f), new Vector3(150f, 0.46f, 150f), mud, true, true);
            Box("Wet_Road_Surface", group, new Vector3(0f, -0.04f, 0f), new Vector3(8.6f, 0.1f, 280f), roadMat, true, true);
            Box("Left_Gravel_Shoulder", group, new Vector3(-5.5f, -0.04f, 0f), new Vector3(2.4f, 0.08f, 280f), gravel, true, true);
            Box("Right_Gravel_Shoulder", group, new Vector3(5.5f, -0.04f, 0f), new Vector3(2.4f, 0.08f, 280f), gravel, true, true);

            for (int z = -130; z <= 130; z += 9)
            {
                Box("Faded_Center_Line", group, new Vector3(0f, 0.014f, z), new Vector3(0.12f, 0.006f, 3.4f), stripe, false);
            }

            for (int i = 0; i < 22; i++)
            {
                float x = c.Range(-3.7f, 3.7f);
                float z = c.Range(-58f, 58f);
                Box("Rain_Puddle", group, new Vector3(x, 0.015f, z), new Vector3(c.Range(0.6f, 2.2f), 0.005f, c.Range(0.8f, 3.2f)), puddleMat, false);
            }

            for (int i = 0; i < 8; i++)
            {
                CreateMilestone(c, group, new Vector3(-4.4f, 0f, -95f + i * 27f), false);
            }
        }

        private static GameObject CreateMilestone(Context c, Transform parent, Vector3 localPos, bool handprint)
        {
            Material yellow = Mat(c, "Milestone_Yellow", new Color(0.78f, 0.6f, 0.08f), 0.38f);
            Material white = Mat(c, "Milestone_White", new Color(0.72f, 0.7f, 0.64f), 0.42f);
            GameObject root = NewGroup(handprint ? "Milestone_Handprint" : "Milestone_Devgaon_6", parent);
            root.transform.localPosition = localPos;
            Box("Yellow_Body", root.transform, new Vector3(0f, 0.38f, 0f), new Vector3(0.3f, 0.76f, 0.24f), yellow, true);
            Box("White_Cap", root.transform, new Vector3(0f, 0.8f, 0f), new Vector3(0.32f, 0.13f, 0.26f), white, true);
            if (handprint)
            {
                Material wet = Mat(c, "Wet_Handprint", new Color(0.025f, 0.022f, 0.02f), 0.85f);
                Sphere("Wet_Palm", root.transform, new Vector3(0.154f, 0.53f, 0f), new Vector3(0.018f, 0.11f, 0.075f), wet, false);
                for (int f = 0; f < 5; f++)
                {
                    Sphere("Finger_Mark", root.transform, new Vector3(0.156f, 0.61f, -0.045f + f * 0.022f), new Vector3(0.014f, 0.045f, 0.014f), wet, false);
                }
            }
            return root;
        }

        private static void BuildForestAndBoundaries(Context c)
        {
            Transform forest = NewGroup("Persistent_Konkan_Forest", c.Root.transform).transform;
            Material trunkMat = Mat(c, "Wet_Bark", new Color(0.085f, 0.06f, 0.042f), 0.22f);
            Material leafMat = Mat(c, "Dark_Jackfruit_Leaves", new Color(0.025f, 0.06f, 0.03f), 0.3f);
            Material rockMat = Mat(c, "Wet_Laterite_Rock", new Color(0.16f, 0.085f, 0.055f), 0.42f);

            // Dense inner forest with clearings around the road, exits, shrine, stall and story trees.
            int placed = 0;
            int attempts = 0;
            while (placed < 125 && attempts < 900)
            {
                attempts++;
                float x = c.Range(-52f, 52f);
                float z = c.Range(-52f, 52f);
                if (!IsOpenToForest(x, z)) continue;
                CreateTree(c, forest, new Vector3(x, 0f, z), trunkMat, leafMat, false);
                placed++;
            }

            // Three staggered outer tree rings: natural visual and physical perimeter.
            for (int i = 0; i < 120; i++)
            {
                float angle = (float)i / 120f * Mathf.PI * 2f;
                float radius = c.Range(47f, 55f);
                Vector3 pos = new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius);
                CreateTree(c, forest, pos, trunkMat, leafMat, true);
            }

            // Laterite boulders and earthen mounds hide the boundary line.
            for (int i = 0; i < 38; i++)
            {
                float angle = (float)i / 38f * Mathf.PI * 2f;
                float radius = c.Range(48f, 53f);
                Vector3 pos = new Vector3(Mathf.Cos(angle) * radius, 0.45f, Mathf.Sin(angle) * radius);
                if (c.RockPrefab != null)
                {
                    GameObject rock = (GameObject)PrefabUtility.InstantiatePrefab(c.RockPrefab, forest);
                    rock.transform.localPosition = pos;
                    rock.transform.localRotation = Quaternion.Euler(0f, c.Range(0f, 360f), 0f);
                    rock.transform.localScale = new Vector3(c.Range(2f, 4f), c.Range(1.5f, 3f), c.Range(2f, 4f));
                    if (rock.GetComponentInChildren<Collider>() == null) rock.AddComponent<BoxCollider>();
                }
                else
                {
                    Sphere("Laterite_Boulder", forest, pos, new Vector3(c.Range(2.2f, 4.5f), c.Range(1.4f, 2.8f), c.Range(2.2f, 4f)), rockMat, true);
                }
            }

            // Overlapping invisible ring colliders sit behind dense trees and rock mounds.
            Transform ring = NewGroup("Natural_Perimeter_Boundary", c.Root.transform).transform;
            for (int i = 0; i < 44; i++)
            {
                float angleDeg = (float)i / 44f * 360f;
                float rad = angleDeg * Mathf.Deg2Rad;
                GameObject segment = new GameObject("BoundarySegment");
                segment.transform.SetParent(ring, false);
                segment.transform.localPosition = new Vector3(Mathf.Sin(rad) * 57f, 3.5f, Mathf.Cos(rad) * 57f);
                segment.transform.localRotation = Quaternion.Euler(0f, angleDeg, 0f);
                segment.layer = 2;
                BoxCollider col = segment.AddComponent<BoxCollider>();
                col.size = new Vector3(8.8f, 7f, 1.4f);
            }
        }

        private static bool IsOpenToForest(float x, float z)
        {
            if (Mathf.Abs(x) < 6.4f) return false; // road and shoulders
            if (new Vector2(x, z).magnitude < 7.5f) return false; // car exits
            Vector2 p = new Vector2(x, z);
            if (Vector2.Distance(p, new Vector2(-18f, 9f)) < 6.5f) return false; // shrine
            if (Vector2.Distance(p, new Vector2(16f, 11f)) < 7f) return false; // stall
            if (Vector2.Distance(p, new Vector2(-12f, -16f)) < 5.5f) return false; // jackfruit tree
            if (Vector2.Distance(p, new Vector2(17f, -23f)) < 7f) return false; // final clearing
            return true;
        }

        private static void CreateTree(Context c, Transform parent, Vector3 localPos, Material trunkMat, Material leafMat, bool outerRing)
        {
            float height = c.Range(9f, 16f);
            float trunkDiameter = c.Range(0.45f, 0.85f);

            if (c.TreePrefab != null)
            {
                // Prefab override is supported; fallback still guarantees colliders if prefab has none.
                GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(c.TreePrefab, parent);
                instance.transform.localPosition = localPos;
                instance.transform.localRotation = Quaternion.Euler(0f, c.Range(0f, 360f), 0f);
                instance.transform.localScale = Vector3.one * c.Range(0.85f, 1.25f);
                if (instance.GetComponentInChildren<Collider>() == null)
                {
                    CapsuleCollider capsule = instance.AddComponent<CapsuleCollider>();
                    capsule.center = new Vector3(0f, height * 0.45f, 0f);
                    capsule.radius = trunkDiameter * 0.6f;
                    capsule.height = height * 0.9f;
                }
                return;
            }

            GameObject root = NewGroup("Jackfruit_Tree", parent);
            root.transform.localPosition = localPos;
            root.transform.localRotation = Quaternion.Euler(0f, c.Range(0f, 360f), 0f);

            CylinderBetween("Trunk", root.transform, Vector3.zero, new Vector3(0f, height * 0.82f, 0f), trunkDiameter, trunkMat, false);
            CapsuleCollider trunkCollider = root.AddComponent<CapsuleCollider>();
            trunkCollider.center = new Vector3(0f, height * 0.4f, 0f);
            trunkCollider.radius = trunkDiameter * 0.62f;
            trunkCollider.height = height * 0.8f;
            root.layer = 0;

            // Buttress roots and forked limbs give non-box silhouettes.
            for (int r = 0; r < 4; r++)
            {
                float a = r * 90f * Mathf.Deg2Rad + 0.4f;
                Vector3 end = new Vector3(Mathf.Cos(a) * 1.25f, 0f, Mathf.Sin(a) * 1.25f);
                CylinderBetween("Buttress_Root", root.transform, new Vector3(0f, 1.1f, 0f), end, trunkDiameter * 0.38f, trunkMat, false);
            }
            for (int b = 0; b < 3; b++)
            {
                float a = (b * 120f + c.Range(-20f, 20f)) * Mathf.Deg2Rad;
                Vector3 tip = new Vector3(Mathf.Cos(a) * 2.6f, height * 0.9f, Mathf.Sin(a) * 2.6f);
                CylinderBetween("Branch", root.transform, new Vector3(0f, height * 0.65f, 0f), tip, trunkDiameter * 0.45f, trunkMat, false);
            }

            for (int k = 0; k < 4; k++)
            {
                float a = k * Mathf.PI * 0.5f + c.Range(0f, 0.6f);
                Vector3 canopyPos = new Vector3(Mathf.Cos(a) * 1.6f, height * 0.88f + c.Range(-0.4f, 0.8f), Mathf.Sin(a) * 1.6f);
                Sphere("Foliage_Canopy", root.transform, canopyPos, new Vector3(c.Range(4.5f, 6.8f), c.Range(2.6f, 4.2f), c.Range(4.5f, 6.8f)), leafMat, false);
            }
        }

        private static DoorInteractable CreateHingedDoor(
            Context c,
            string name,
            Transform parent,
            Vector3 hingeLocalPosition,
            float rootYaw,
            float width,
            float height,
            float openAngle,
            Material doorMaterial,
            bool bars,
            string openPrompt,
            string closePrompt)
        {
            GameObject root = NewGroup(name, parent);
            root.transform.localPosition = hingeLocalPosition;
            root.transform.localRotation = Quaternion.Euler(0f, rootYaw, 0f);

            GameObject hinge = NewGroup("Hinge_Pivot", root.transform);
            if (bars)
            {
                Material darkMetal = doorMaterial;
                for (int i = 0; i <= 8; i++)
                {
                    float x = (width / 8f) * i;
                    Box("Iron_Bar", hinge.transform, new Vector3(x, height * 0.5f, 0f), new Vector3(0.045f, height, 0.045f), darkMetal, false);
                }
                Box("Gate_Top_Rail", hinge.transform, new Vector3(width * 0.5f, height - 0.12f, 0f), new Vector3(width, 0.07f, 0.06f), darkMetal, false);
                Box("Gate_Bottom_Rail", hinge.transform, new Vector3(width * 0.5f, 0.2f, 0f), new Vector3(width, 0.07f, 0.06f), darkMetal, false);
                Box("Gate_Interaction_Volume", hinge.transform, new Vector3(width * 0.5f, height * 0.5f, 0f), new Vector3(width, height, 0.08f), darkMetal, true).GetComponent<Renderer>().enabled = false;
            }
            else
            {
                Box("Door_Panel", hinge.transform, new Vector3(width * 0.5f, height * 0.5f, 0f), new Vector3(width, height, 0.085f), doorMaterial, true);
                Material handle = Mat(c, "Iron_Door_Handle", new Color(0.25f, 0.23f, 0.18f), 0.45f, 0.8f);
                Box("Door_Handle", hinge.transform, new Vector3(width * 0.86f, height * 0.5f, 0.07f), new Vector3(0.05f, 0.12f, 0.06f), handle, false);
            }

            DoorInteractable interactable = root.AddComponent<DoorInteractable>();
            SerializedObject so = new SerializedObject(interactable);
            so.FindProperty("_hingePivot").objectReferenceValue = hinge.transform;
            so.FindProperty("_closedAngle").floatValue = 0f;
            so.FindProperty("_openAngle").floatValue = openAngle;
            so.FindProperty("_openPrompt").stringValue = openPrompt;
            so.FindProperty("_closePrompt").stringValue = closePrompt;
            so.ApplyModifiedPropertiesWithoutUndo();
            return interactable;
        }

        private static void BuildShrine(Context c, List<Light> baseFlicker)
        {
            Transform root = NewGroup("Roadside_Devi_Shrine", c.Root.transform).transform;
            root.localPosition = new Vector3(-18f, 0f, 9f);
            root.localRotation = Quaternion.Euler(0f, 62f, 0f);

            Material concrete = Mat(c, "Shrine_Weathered_Stone", new Color(0.3f, 0.29f, 0.26f), 0.28f);
            Material red = Mat(c, "Shrine_Vermilion", new Color(0.36f, 0.055f, 0.035f), 0.34f);
            Material roof = Mat(c, "Shrine_Terracotta_Wet", new Color(0.19f, 0.065f, 0.04f), 0.58f);
            Material wood = Mat(c, "Old_Dark_Wood", new Color(0.11f, 0.065f, 0.035f), 0.3f);

            Box("Plinth", root, new Vector3(0f, 0.1f, 0f), new Vector3(5.2f, 0.2f, 4.8f), concrete, true);
            Box("Back_Wall", root, new Vector3(0f, 1.4f, -2.05f), new Vector3(4.8f, 2.6f, 0.28f), concrete, true);
            Box("Left_Wall", root, new Vector3(-2.3f, 1.4f, 0f), new Vector3(0.28f, 2.6f, 4.3f), red, true);
            Box("Right_Wall", root, new Vector3(2.3f, 1.4f, 0f), new Vector3(0.28f, 2.6f, 4.3f), red, true);
            Box("Front_Left_Wall", root, new Vector3(-1.55f, 1.4f, 2.05f), new Vector3(1.4f, 2.6f, 0.26f), red, true);
            Box("Front_Right_Wall", root, new Vector3(1.55f, 1.4f, 2.05f), new Vector3(1.4f, 2.6f, 0.26f), red, true);
            Box("Door_Lintel", root, new Vector3(0f, 2.55f, 2.05f), new Vector3(1.8f, 0.3f, 0.28f), red, true);

            GameObject r1 = Box("Roof_Slope_L", root, new Vector3(-1.3f, 2.95f, 0f), new Vector3(3f, 0.16f, 5.4f), roof, true);
            r1.transform.localRotation = Quaternion.Euler(0f, 0f, 22f);
            GameObject r2 = Box("Roof_Slope_R", root, new Vector3(1.3f, 2.95f, 0f), new Vector3(3f, 0.16f, 5.4f), roof, true);
            r2.transform.localRotation = Quaternion.Euler(0f, 0f, -22f);

            CreateHingedDoor(c, "Shrine_Wooden_Door", root, new Vector3(-0.56f, 0.2f, 2.04f), 0f, 1.12f, 2.15f, -102f, wood, false, "Open shrine door", "Close shrine door");

            Material stone = Mat(c, "Shrine_Idol_Stone", new Color(0.08f, 0.065f, 0.06f), 0.22f);
            Sphere("Weathered_Shrine_Stone", root, new Vector3(0f, 0.85f, -1.1f), new Vector3(0.7f, 1.15f, 0.55f), stone, true);
            Light lamp = PointLight("Shrine_Oil_Lamp", root, new Vector3(0f, 1.25f, -0.35f), new Color(1f, 0.58f, 0.22f), 380f, 11f, true);
            baseFlicker.Add(lamp);
            Material flame = Mat(c, "Oil_Lamp_Flame", new Color(1f, 0.55f, 0.15f), 0.2f, 0f, new Color(4f, 1.8f, 0.4f));
            Sphere("Lamp_Flame", root, new Vector3(0f, 1.05f, -0.35f), new Vector3(0.06f, 0.1f, 0.06f), flame, false);

            Box("Offering_Pedestal", root, new Vector3(1.1f, 0.48f, -0.2f), new Vector3(0.65f, 0.56f, 0.65f), concrete, true);
            CreateBatteryPickup(c, root, new Vector3(1.1f, 0.86f, -0.2f), "Take battery from shrine");
        }

        private static void BuildTeaStall(Context c, List<Light> baseFlicker)
        {
            Transform root = NewGroup("Abandoned_Konkan_Tea_Stall", c.Root.transform).transform;
            root.localPosition = new Vector3(16f, 0f, 11f);
            root.localRotation = Quaternion.Euler(0f, -72f, 0f);

            Material wood = Mat(c, "Stall_Damp_Planks", new Color(0.14f, 0.085f, 0.048f), 0.32f);
            Material darkWood = Mat(c, "Old_Dark_Wood", new Color(0.11f, 0.065f, 0.035f), 0.3f);
            Material tin = Mat(c, "Rusted_Corrugated_Tin", new Color(0.17f, 0.11f, 0.075f), 0.36f, 0.7f);
            Material counterMat = Mat(c, "Stall_Counter_Wood", new Color(0.22f, 0.14f, 0.075f), 0.38f);

            Box("Stall_Floor", root, new Vector3(0f, 0.06f, 0f), new Vector3(5.6f, 0.12f, 4.6f), wood, true);
            Box("Back_Wall", root, new Vector3(0f, 1.4f, -2.15f), new Vector3(5.4f, 2.6f, 0.16f), wood, true);
            Box("Left_Wall", root, new Vector3(-2.62f, 1.4f, 0f), new Vector3(0.16f, 2.6f, 4.3f), wood, true);
            Box("Right_Wall", root, new Vector3(2.62f, 1.4f, 0f), new Vector3(0.16f, 2.6f, 4.3f), wood, true);
            Box("Serving_Counter", root, new Vector3(0f, 0.58f, 2.05f), new Vector3(4.9f, 1.05f, 0.45f), counterMat, true);
            Box("Tin_Roof", root, new Vector3(0f, 2.85f, 0.1f), new Vector3(6f, 0.14f, 5.2f), tin, true);
            for (int x = -5; x <= 5; x++)
            {
                Box("Roof_Corrugation_Ridge", root, new Vector3(x * 0.5f, 2.94f, 0.1f), new Vector3(0.05f, 0.04f, 5.2f), tin, false);
            }

            // Back-room storeroom with an openable door.
            Box("Store_Room_Partition", root, new Vector3(0.85f, 1.4f, -1.0f), new Vector3(0.12f, 2.4f, 2.1f), wood, true);
            CreateHingedDoor(c, "Stall_StoreRoom_Door", root, new Vector3(-1.9f, 0.12f, -0.8f), 90f, 0.95f, 2.05f, 96f, darkWood, false, "Open storeroom door", "Close storeroom door");

            Light lantern = PointLight("Stall_Hanging_Lantern", root, new Vector3(-0.4f, 2.25f, 1.0f), new Color(1f, 0.68f, 0.34f), 300f, 12f, false);
            baseFlicker.Add(lantern);
            Material glass = Mat(c, "Lantern_Amber_Glass", new Color(0.9f, 0.58f, 0.2f), 0.7f, 0f, new Color(2.2f, 1.1f, 0.3f));
            Sphere("Hanging_Lantern_Glass", root, new Vector3(-0.4f, 2.25f, 1.0f), new Vector3(0.18f, 0.28f, 0.18f), glass, false);

            CreateBatteryPickup(c, root, new Vector3(0.5f, 1.17f, 2.02f), "Take battery from counter");
        }

        private static void BuildRustedGate(Context c)
        {
            Material rust = Mat(c, "Rusted_Forest_Gate", new Color(0.16f, 0.09f, 0.06f), 0.34f, 0.75f);
            CreateHingedDoor(c, "Rusted_Path_Gate", c.Root.transform, new Vector3(-8.6f, 0f, -10.5f), 32f, 2.7f, 1.9f, -94f, rust, true, "Push open forest gate", "Pull gate closed");

            Material post = Mat(c, "Gate_Concrete_Post", new Color(0.24f, 0.23f, 0.2f), 0.25f);
            Box("Gate_Post_L", c.Root.transform, new Vector3(-10.1f, 1.0f, -11.4f), new Vector3(0.28f, 2f, 0.28f), post, true);
            Box("Gate_Post_R", c.Root.transform, new Vector3(-5.6f, 1.0f, -9.6f), new Vector3(0.28f, 2f, 0.28f), post, true);
        }

        private static void CreateBatteryPickup(Context c, Transform parent, Vector3 localPos, string prompt)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = "Flashlight_Battery_Pickup";
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = new Vector3(0.055f, 0.06f, 0.055f);
            Material m = Mat(c, "Battery_Casing", new Color(0.12f, 0.2f, 0.3f), 0.55f, 0.35f);
            go.GetComponent<Renderer>().sharedMaterial = m;

            PickupInteractable pickup = go.AddComponent<PickupInteractable>();
            SerializedObject so = new SerializedObject(pickup);
            so.FindProperty("_type").enumValueIndex = (int)PickupType.FlashlightBattery;
            so.FindProperty("_amount").intValue = 1;
            so.FindProperty("_prompt").stringValue = prompt;
            so.FindProperty("_destroyOnPickup").boolValue = true;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void FootprintTrail(Context c, Transform parent, Vector3 from, Vector3 to, int count)
        {
            Material mud = Mat(c, "Barefoot_Mud_Prints", new Color(0.025f, 0.022f, 0.019f), 0.86f);
            for (int i = 0; i < count; i++)
            {
                float t = count > 1 ? (float)i / (count - 1) : 0f;
                Vector3 p = Vector3.Lerp(from, to, t);
                float side = (i % 2 == 0) ? -0.11f : 0.11f;
                p.x += side;
                GameObject print = Sphere("Bare_Footprint", parent, new Vector3(p.x, 0.022f, p.z), new Vector3(0.11f, 0.008f, 0.25f), mud, false);
                print.transform.localRotation = Quaternion.Euler(0f, c.Range(-12f, 12f), 0f);
            }
        }

        private static void BuildJackfruitLandmark(Context c, Transform parent, Vector3 localPos, string name)
        {
            Material bark = Mat(c, "Jackfruit_Old_Bark", new Color(0.11f, 0.08f, 0.055f), 0.24f);
            Material leaf = Mat(c, "Jackfruit_Heavy_Canopy", new Color(0.022f, 0.052f, 0.026f), 0.28f);
            Material fruit = Mat(c, "Jackfruit_Rind", new Color(0.25f, 0.29f, 0.08f), 0.36f);

            GameObject root = NewGroup(name, parent);
            root.transform.localPosition = localPos;
            CylinderBetween("Massive_Trunk", root.transform, Vector3.zero, new Vector3(0f, 7.5f, 0f), 1.35f, bark, false);
            CapsuleCollider col = root.AddComponent<CapsuleCollider>();
            col.center = new Vector3(0f, 3.5f, 0f);
            col.radius = 0.78f;
            col.height = 7f;

            for (int i = 0; i < 5; i++)
            {
                float a = i * 1.256f;
                CylinderBetween("Heavy_Limb", root.transform, new Vector3(0f, 4.5f, 0f), new Vector3(Mathf.Cos(a) * 4.2f, 7.8f, Mathf.Sin(a) * 4.2f), 0.5f, bark, false);
                Sphere("Dense_Crown", root.transform, new Vector3(Mathf.Cos(a) * 3.1f, 7.8f, Mathf.Sin(a) * 3.1f), new Vector3(7.5f, 4.4f, 7.5f), leaf, false);
            }
            for (int f = 0; f < 8; f++)
            {
                float a = f * 0.78f;
                Sphere("Jackfruit_On_Trunk", root.transform, new Vector3(Mathf.Cos(a) * 0.78f, 1.7f + (f % 4) * 0.45f, Mathf.Sin(a) * 0.78f), new Vector3(0.28f, 0.42f, 0.28f), fruit, false);
            }
        }

        private static StoryStopEnvironmentDirector.StopLayer NewLayer(Transform layersRoot, StoryStopId id, string name, out Transform group)
        {
            GameObject root = NewGroup("Layer_" + id, layersRoot);
            group = root.transform;
            return new StoryStopEnvironmentDirector.StopLayer
            {
                Id = id,
                DisplayName = name,
                OverlayRoot = root,
                ExposureEV = 8.5f,
                MoonColor = new Color(0.55f, 0.68f, 1f),
                MoonIntensity = 0.45f
            };
        }

        private static StoryStopEnvironmentDirector.StopLayer BuildHighwayJamLayer(Context c, Transform layersRoot)
        {
            Transform group;
            StoryStopEnvironmentDirector.StopLayer layer = NewLayer(layersRoot, StoryStopId.HighwayJam, "Highway jam — bumper to bumper before Ganpati", out group);
            Material bodyA = Mat(c, "Jam_Car_Paint_Dark", new Color(0.08f, 0.1f, 0.12f), 0.72f, 0.35f);
            Material bodyB = Mat(c, "Jam_Car_Paint_Beige", new Color(0.28f, 0.25f, 0.2f), 0.68f, 0.3f);
            Material glass = Mat(c, "Jam_Car_Glass_Dark", new Color(0.035f, 0.045f, 0.055f), 0.88f);
            Material tyre = Mat(c, "Rubber_Tyre", new Color(0.025f, 0.025f, 0.026f), 0.2f);
            Material tailMat = Mat(c, "Brake_Light_Red_Emissive", new Color(0.7f, 0.04f, 0.025f), 0.6f, 0f, new Color(3.5f, 0.08f, 0.03f));

            float[] positions = { -48f, -39f, -30f, -21f, -12f, 11f, 20f, 29f, 38f, 47f, 56f };
            for (int i = 0; i < positions.Length; i++)
            {
                float x = (i % 2 == 0) ? -1.95f : 1.95f;
                GameObject car = NewGroup("Jammed_Traffic_Vehicle", group);
                car.transform.localPosition = new Vector3(x, 0f, positions[i]);
                car.transform.localRotation = Quaternion.Euler(0f, (i % 3 == 0) ? 4f : -3f, 0f);
                Material paint = (i % 2 == 0) ? bodyA : bodyB;
                Box("Lower_Body", car.transform, new Vector3(0f, 0.52f, 0f), new Vector3(1.75f, 0.62f, 4.1f), paint, true);
                Box("Cabin", car.transform, new Vector3(0f, 1.05f, -0.1f), new Vector3(1.5f, 0.58f, 2.05f), glass, true);
                Box("Tail_Light_L", car.transform, new Vector3(-0.58f, 0.68f, -2.06f), new Vector3(0.32f, 0.14f, 0.04f), tailMat, false);
                Box("Tail_Light_R", car.transform, new Vector3(0.58f, 0.68f, -2.06f), new Vector3(0.32f, 0.14f, 0.04f), tailMat, false);
                if (i % 3 == 0) PointLight("Brake_Glow_Fog", car.transform, new Vector3(0f, 0.7f, -2.35f), new Color(1f, 0.12f, 0.05f), 120f, 7f, false);
                for (int w = -1; w <= 1; w += 2)
                {
                    CylinderBetween("Tyre", car.transform, new Vector3(w * 0.85f, 0.33f, -1.25f), new Vector3(w * 0.95f, 0.33f, -1.25f), 0.62f, tyre, false);
                    CylinderBetween("Tyre_F", car.transform, new Vector3(w * 0.85f, 0.33f, 1.25f), new Vector3(w * 0.95f, 0.33f, 1.25f), 0.62f, tyre, false);
                }
            }

            Material coneOrange = Mat(c, "Traffic_Cone_Orange", new Color(0.65f, 0.18f, 0.04f), 0.4f);
            for (int i = 0; i < 8; i++)
            {
                Box("Roadwork_Barrier_Block", group, new Vector3(0f, 0.35f, 6.5f + i * 0.65f), new Vector3(0.28f, 0.7f, 0.42f), i % 2 == 0 ? coneOrange : Mat(c, "Faded_Road_Paint", Color.white, 0.45f), true);
            }
            return layer;
        }

        private static StoryStopEnvironmentDirector.StopLayer BuildLoopLayer(Context c, Transform layersRoot)
        {
            Transform group;
            StoryStopEnvironmentDirector.StopLayer layer = NewLayer(layersRoot, StoryStopId.DevgaonSixLoop, "Devgaon 6 km — the loop that repeats", out group);
            CreateMilestone(c, group, new Vector3(-4.3f, 0f, -9f), true);
            CreateMilestone(c, group, new Vector3(4.3f, 0f, 15f), false);
            CreateMilestone(c, group, new Vector3(-4.3f, 0f, 33f), true);

            Material post = Mat(c, "Old_Dark_Wood", new Color(0.11f, 0.065f, 0.035f), 0.3f);
            Material blue = Mat(c, "Faded_Route_Sign_Blue", new Color(0.04f, 0.13f, 0.32f), 0.45f);
            Box("Wrong_Route_Signpost", group, new Vector3(4.1f, 1.15f, -4f), new Vector3(0.12f, 2.3f, 0.12f), post, true);
            GameObject sign = Box("Shortcut_Board_For_Devgaon", group, new Vector3(4.1f, 2.05f, -4f), new Vector3(1.45f, 0.45f, 0.06f), blue, false);
            sign.transform.localRotation = Quaternion.Euler(0f, -25f, 7f);
            FootprintTrail(c, group, new Vector3(-3.8f, 0f, -8f), new Vector3(-2.6f, 0f, -1.5f), 11);
            layer.ExposureEV = 8.9f;
            layer.MoonIntensity = 0.34f;
            return layer;
        }

        private static StoryStopEnvironmentDirector.StopLayer BuildFirstStopLayer(Context c, Transform layersRoot)
        {
            Transform group;
            StoryStopEnvironmentDirector.StopLayer layer = NewLayer(layersRoot, StoryStopId.JackfruitFirstStop, "First stop — behind the jackfruit tree", out group);
            BuildJackfruitLandmark(c, group, new Vector3(-12f, 0f, -16f), "The_Jackfruit_Tree");
            FootprintTrail(c, group, new Vector3(-2.2f, 0f, -0.85f), new Vector3(-10.8f, 0f, -15.5f), 22);
            FootprintTrail(c, group, new Vector3(-11.6f, 0f, -16.4f), new Vector3(-4.5f, 0f, -3.5f), 18);

            Material toyRed = Mat(c, "Chinu_Toy_Red", new Color(0.58f, 0.05f, 0.04f), 0.52f);
            Material tyre = Mat(c, "Rubber_Tyre", new Color(0.025f, 0.025f, 0.026f), 0.2f);
            GameObject toy = NewGroup("Dropped_Toy_Car", group);
            toy.transform.localPosition = new Vector3(-4.7f, 0.08f, -5.2f);
            toy.transform.localRotation = Quaternion.Euler(0f, 37f, 0f);
            Box("Toy_Body", toy.transform, Vector3.zero, new Vector3(0.16f, 0.07f, 0.32f), toyRed, false);
            Box("Toy_Cabin", toy.transform, new Vector3(0f, 0.05f, -0.02f), new Vector3(0.13f, 0.05f, 0.15f), toyRed, false);
            Sphere("Toy_Wheel_Shadow", toy.transform, new Vector3(0.07f, -0.02f, 0.1f), new Vector3(0.04f, 0.05f, 0.05f), tyre, false);

            // The phone torch light bobbing behind the tree, drifting away and blinking out.
            GameObject torch = NewGroup("Receding_Phone_Torch", group);
            torch.transform.localPosition = new Vector3(-10.6f, 1.25f, -18.2f);
            Material phoneGlow = Mat(c, "Phone_Torch_Glow", new Color(0.9f, 0.96f, 1f), 0.4f, 0f, new Color(3f, 3.3f, 3.6f));
            GameObject emitter = Box("Small_White_Screen", torch.transform, Vector3.zero, new Vector3(0.09f, 0.16f, 0.03f), phoneGlow, false);
            Light torchLight = PointLight("Bobbing_White_Light", torch.transform, Vector3.zero, new Color(0.86f, 0.94f, 1f), 680f, 18f, false);

            layer.MovingTorch = torch.transform;
            layer.TorchRenderer = emitter.GetComponent<Renderer>();
            layer.TorchLight = torchLight;
            layer.CarDoorOpen = true;
            layer.HeadlightsOn = true;
            layer.ExposureEV = 8.4f;
            return layer;
        }

        private static StoryStopEnvironmentDirector.StopLayer BuildLanternLayer(Context c, Transform layersRoot)
        {
            Transform group;
            StoryStopEnvironmentDirector.StopLayer layer = NewLayer(layersRoot, StoryStopId.LanternWomanFour, "Four — the woman with the dry lantern", out group);
            Material iron = Mat(c, "Rusted_Forest_Gate", new Color(0.16f, 0.09f, 0.06f), 0.34f, 0.75f);
            Material glass = Mat(c, "Lantern_Amber_Glass", new Color(0.9f, 0.58f, 0.2f), 0.7f, 0f, new Color(2.2f, 1.1f, 0.3f));
            Box("Old_Lantern_Stand", group, new Vector3(-3.2f, 1.1f, 4.8f), new Vector3(0.09f, 2.2f, 0.09f), iron, true);
            Box("Lantern_Crossbar", group, new Vector3(-2.85f, 2.12f, 4.8f), new Vector3(0.75f, 0.06f, 0.06f), iron, false);
            Sphere("Hanging_Dry_Lantern", group, new Vector3(-2.55f, 1.82f, 4.8f), new Vector3(0.24f, 0.36f, 0.24f), glass, false);
            Light lantern = PointLight("Lantern_Warm_Glow", group, new Vector3(-2.55f, 1.82f, 4.8f), new Color(1f, 0.55f, 0.2f), 460f, 16f, true);
            layer.FlickerLights.Add(lantern);

            Material sari = Mat(c, "White_Sari_Cloth", new Color(0.78f, 0.77f, 0.72f), 0.22f);
            Box("White_Cloth_Caught_On_Thorns", group, new Vector3(3.6f, 1.25f, 12.5f), new Vector3(0.55f, 1.7f, 0.035f), sari, false);

            Material mud = Mat(c, "Barefoot_Mud_Prints", new Color(0.025f, 0.022f, 0.019f), 0.86f);
            for (int i = 0; i < 28; i++)
            {
                float a = i * Mathf.PI * 2f / 28f;
                Sphere("Circle_Of_Footprints", group, new Vector3(Mathf.Cos(a) * 4.8f, 0.022f, Mathf.Sin(a) * 4.8f), new Vector3(0.11f, 0.008f, 0.25f), mud, false);
            }
            layer.ExposureEV = 9.35f;
            layer.MoonIntensity = 0.25f;
            layer.HeadlightsOn = true;
            return layer;
        }

        private static StoryStopEnvironmentDirector.StopLayer BuildPunctureLayer(Context c, Transform layersRoot)
        {
            Transform group;
            StoryStopEnvironmentDirector.StopLayer layer = NewLayer(layersRoot, StoryStopId.PunctureStop, "Puncture — tyre perfect, boot open", out group);
            Material tyre = Mat(c, "Rubber_Tyre", new Color(0.025f, 0.025f, 0.026f), 0.2f);
            Material rim = Mat(c, "Wheel_Rim_Steel", new Color(0.4f, 0.42f, 0.43f), 0.75f, 0.85f);
            Material redBox = Mat(c, "Toolbox_Red_Worn", new Color(0.34f, 0.045f, 0.035f), 0.4f, 0.4f);

            GameObject wheel = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            wheel.name = "Spare_Tyre_Not_Used";
            wheel.transform.SetParent(group, false);
            wheel.transform.localPosition = new Vector3(-2.6f, 0.18f, -3.2f);
            wheel.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            wheel.transform.localScale = new Vector3(0.66f, 0.16f, 0.66f);
            wheel.GetComponent<Renderer>().sharedMaterial = tyre;
            Sphere("Spare_Wheel_Rim", group, new Vector3(-2.6f, 0.18f, -3.37f), new Vector3(0.4f, 0.4f, 0.04f), rim, false);

            Box("Open_Toolbox", group, new Vector3(-2.2f, 0.12f, -1.8f), new Vector3(0.58f, 0.22f, 0.32f), redBox, true);
            CreateBatteryPickup(c, group, new Vector3(-2.15f, 0.3f, -1.8f), "Take spare battery beside toolkit");
            PointLight("Dropped_Torch_On_Road", group, new Vector3(-2.7f, 0.35f, -2.4f), new Color(1f, 0.92f, 0.75f), 520f, 14f, false);
            FootprintTrail(c, group, new Vector3(-1.8f, 0f, -0.4f), new Vector3(-3.4f, 0f, -5.5f), 10);
            FootprintTrail(c, group, new Vector3(-3.4f, 0f, -5.5f), new Vector3(-0.9f, 0f, -2.5f), 7);
            layer.CarDoorOpen = true;
            layer.ExposureEV = 9f;
            return layer;
        }

        private static StoryStopEnvironmentDirector.StopLayer BuildFinalClearingLayer(Context c, Transform layersRoot)
        {
            Transform group;
            StoryStopEnvironmentDirector.StopLayer layer = NewLayer(layersRoot, StoryStopId.FinalJackfruitClearing, "Two boys — the jackfruit clearing", out group);
            Vector3 center = new Vector3(17f, 0f, -23f);
            BuildJackfruitLandmark(c, group, center, "Final_Jackfruit_Tree");

            Material mud = Mat(c, "Barefoot_Mud_Prints", new Color(0.025f, 0.022f, 0.019f), 0.86f);
            for (int i = 0; i < 40; i++)
            {
                float a = i * Mathf.PI * 2f / 40f;
                Sphere("Footprint_Ring_1", group, center + new Vector3(Mathf.Cos(a) * 3.4f, 0.022f, Mathf.Sin(a) * 3.4f), new Vector3(0.11f, 0.008f, 0.24f), mud, false);
                Sphere("Footprint_Ring_2", group, center + new Vector3(Mathf.Cos(a + 0.07f) * 4.1f, 0.022f, Mathf.Sin(a + 0.07f) * 4.1f), new Vector3(0.11f, 0.008f, 0.24f), mud, false);
            }

            Material bark = Mat(c, "Wet_Bark", new Color(0.085f, 0.06f, 0.042f), 0.22f);
            CylinderBetween("Boy_Log_Left", group, center + new Vector3(-2.5f, 0.25f, 1.2f), center + new Vector3(-0.6f, 0.25f, 1.6f), 0.48f, bark, true);
            CylinderBetween("Boy_Log_Right", group, center + new Vector3(0.8f, 0.25f, 1.6f), center + new Vector3(2.6f, 0.25f, 1.1f), 0.48f, bark, true);

            Material glass = Mat(c, "Lantern_Amber_Glass", new Color(0.9f, 0.58f, 0.2f), 0.7f, 0f, new Color(2.2f, 1.1f, 0.3f));
            Sphere("Aaji_Lantern_At_Path", group, center + new Vector3(-4.2f, 0.25f, 4.8f), new Vector3(0.24f, 0.34f, 0.24f), glass, false);
            Light lantern = PointLight("Path_Lantern_Glow", group, center + new Vector3(-4.2f, 0.4f, 4.8f), new Color(1f, 0.56f, 0.2f), 520f, 18f, true);
            layer.FlickerLights.Add(lantern);
            PointLight("Cold_Clearing_Light", group, center + new Vector3(0f, 4f, 0f), new Color(0.38f, 0.5f, 0.8f), 190f, 22f, false);
            layer.MoonColor = new Color(0.42f, 0.5f, 0.86f);
            layer.MoonIntensity = 0.2f;
            layer.ExposureEV = 9.75f;
            layer.HeadlightsOn = false;
            layer.CarDoorOpen = false;
            return layer;
        }
    }
}
