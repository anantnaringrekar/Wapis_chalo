using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.HighDefinition;
using WapisChalo.Core;
using WapisChalo.Player;

namespace WapisChalo.Editor
{
    /// <summary>
    /// Creates default Phase 2 ScriptableObject configs and spawns a first-person
    /// movement + camera + flashlight test rig in the current scene.
    /// </summary>
    public sealed class Phase2SetupWindow : EditorWindow
    {
        private const string DataFolder = "Assets/_Project/Data";
        private const string DefaultActionsPath = "Assets/InputSystem_Actions.inputactions";
        private const string InputReaderPath = DataFolder + "/DefaultInputReader.asset";
        private const string PlayerConfigPath = DataFolder + "/DefaultPlayerConfig.asset";
        private const string FlashlightConfigPath = DataFolder + "/DefaultFlashlightConfig.asset";

        private string _status = string.Empty;

        [MenuItem("Wapis Chalo/Setup/Phase 2 Player & Sandbox")]
        public static void Open()
        {
            Phase2SetupWindow window = GetWindow<Phase2SetupWindow>("Phase 2 Setup");
            window.minSize = new Vector2(440f, 260f);
            window.Show();
        }

        private void OnGUI()
        {
            EditorGUILayout.LabelField("Wapis Chalo — Phase 2 Sandbox Setup", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "Controls:\n" +
                "WASD Move | Shift Sprint | C / Ctrl Crouch | Space Jump | Z/X Lean\n" +
                "F Flashlight | R Reload Battery | Esc Unlock Cursor",
                MessageType.Info);

            EditorGUILayout.Space(8f);
            if (GUILayout.Button("1. Create / Refresh Default Phase 2 Data Assets", GUILayout.Height(30f)))
            {
                EnsureDataAssets();
                _status = $"Default configs ready in {DataFolder}/.";
            }

            if (GUILayout.Button("2. Spawn First-Person Test Rig", GUILayout.Height(30f)))
            {
                SpawnSandboxRig();
            }

            if (!string.IsNullOrEmpty(_status))
            {
                EditorGUILayout.Space(8f);
                EditorGUILayout.HelpBox(_status, MessageType.None);
            }
        }

        private static (InputReader, PlayerMovementConfig, FlashlightConfig) EnsureDataAssets()
        {
            if (!Directory.Exists(DataFolder))
            {
                Directory.CreateDirectory(DataFolder);
            }

            InputReader inputReader = GetOrCreate<InputReader>(InputReaderPath);
            InputActionAsset actionsAsset = AssetDatabase.LoadAssetAtPath<InputActionAsset>(DefaultActionsPath);
            if (actionsAsset != null)
            {
                SerializedObject so = new SerializedObject(inputReader);
                SerializedProperty actionsProp = so.FindProperty("_actionsAsset");
                if (actionsProp != null)
                {
                    actionsProp.objectReferenceValue = actionsAsset;
                    so.ApplyModifiedPropertiesWithoutUndo();
                    EditorUtility.SetDirty(inputReader);
                }
            }

            PlayerMovementConfig playerConfig = GetOrCreate<PlayerMovementConfig>(PlayerConfigPath);
            FlashlightConfig flashlightConfig = GetOrCreate<FlashlightConfig>(FlashlightConfigPath);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            return (inputReader, playerConfig, flashlightConfig);
        }

        private static T GetOrCreate<T>(string path) where T : ScriptableObject
        {
            T asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset == null)
            {
                asset = CreateInstance<T>();
                AssetDatabase.CreateAsset(asset, path);
            }
            return asset;
        }

        private void SpawnSandboxRig()
        {
            var (inputReader, playerConfig, flashlightConfig) = EnsureDataAssets();

            int playerLayer = LayerMask.NameToLayer("Player");

            // 1. GameManagers
            GameObject managersGo = new GameObject("GameManagers");
            Undo.RegisterCreatedObjectUndo(managersGo, "Create GameManagers");
            GameStateManager stateManager = managersGo.AddComponent<GameStateManager>();
            managersGo.AddComponent<SceneFlowService>();
            SetRef(stateManager, "_inputReader", inputReader);

            // 2. Player root
            GameObject playerGo = new GameObject("Player");
            Undo.RegisterCreatedObjectUndo(playerGo, "Create Player Rig");
            playerGo.tag = "Player";
            if (playerLayer >= 0)
            {
                playerGo.layer = playerLayer;
            }
            playerGo.transform.position = new Vector3(0f, 0.05f, -3f);

            CharacterController cc = playerGo.AddComponent<CharacterController>();
            cc.height = playerConfig.standingHeight;
            cc.center = new Vector3(0f, playerConfig.standingHeight * 0.5f, 0f);
            cc.radius = 0.32f;

            AudioSource playerAudio = playerGo.AddComponent<AudioSource>();
            playerAudio.playOnAwake = false;
            playerAudio.spatialBlend = 0f;

            // 3. Camera Pivot & Camera
            GameObject pivotGo = new GameObject("CameraPivot");
            pivotGo.transform.SetParent(playerGo.transform, worldPositionStays: false);
            pivotGo.transform.localPosition = new Vector3(0f, playerConfig.standingCameraHeight, 0f);

            GameObject camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            camGo.transform.SetParent(pivotGo.transform, worldPositionStays: false);
            Camera cam = camGo.AddComponent<Camera>();
            cam.nearClipPlane = 0.08f;
            cam.fieldOfView = 68f;
            camGo.AddComponent<AudioListener>();
            camGo.AddComponent<HDAdditionalCameraData>();

            // 4. Flashlight Rig
            GameObject flashlightGo = new GameObject("FlashlightRig");
            flashlightGo.transform.SetParent(playerGo.transform, worldPositionStays: false);
            flashlightGo.transform.position = camGo.transform.position;
            Light spotLight = flashlightGo.AddComponent<Light>();
            spotLight.type = LightType.Spot;
            spotLight.shadows = LightShadows.Soft;
            spotLight.intensity = flashlightConfig.intensityLumens;
            spotLight.range = flashlightConfig.range;
            spotLight.spotAngle = flashlightConfig.spotAngle;
            spotLight.innerSpotAngle = flashlightConfig.innerSpotAngle;
            spotLight.useColorTemperature = true;
            spotLight.colorTemperature = flashlightConfig.colorTemperature;
            HDAdditionalLightData hdLight = flashlightGo.AddComponent<HDAdditionalLightData>();
            hdLight.volumetricDimmer = flashlightConfig.volumetricDimmer;

            FlashlightController flashlight = flashlightGo.AddComponent<FlashlightController>();
            SetRef(flashlight, "_inputReader", inputReader);
            SetRef(flashlight, "_config", flashlightConfig);
            SetRef(flashlight, "_spotLight", spotLight);
            SetRef(flashlight, "_followTarget", camGo.transform);
            SetRef(flashlight, "_audioSource", playerAudio);

            // 5. Player movement controller
            FirstPersonController fpc = playerGo.AddComponent<FirstPersonController>();
            SetRef(fpc, "_inputReader", inputReader);
            SetRef(fpc, "_config", playerConfig);
            SetRef(fpc, "_cameraPivot", pivotGo.transform);

            // 6. Test Environment (simple floor + walls + boxes to walk into)
            GameObject testEnv = new GameObject("SandboxEnvironment");
            Undo.RegisterCreatedObjectUndo(testEnv, "Create SandboxEnvironment");

            GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.name = "Floor";
            floor.transform.SetParent(testEnv.transform, false);
            floor.transform.position = new Vector3(0f, -0.25f, 0f);
            floor.transform.localScale = new Vector3(24f, 0.5f, 24f);

            CreateBox(testEnv.transform, "Wall_North", new Vector3(0f, 1.5f, 11.5f), new Vector3(24f, 3f, 0.5f));
            CreateBox(testEnv.transform, "Wall_South", new Vector3(0f, 1.5f, -11.5f), new Vector3(24f, 3f, 0.5f));
            CreateBox(testEnv.transform, "Wall_East", new Vector3(11.5f, 1.5f, 0f), new Vector3(0.5f, 3f, 24f));
            CreateBox(testEnv.transform, "Wall_West", new Vector3(-11.5f, 1.5f, 0f), new Vector3(0.5f, 3f, 24f));
            CreateBox(testEnv.transform, "TestPillar", new Vector3(2f, 1f, 3f), new Vector3(1f, 2f, 1f));

            Selection.activeGameObject = playerGo;
            _status = "Spawned GameManagers, Player Rig (Camera + Flashlight) and test room.\n" +
                      "Tip: Disable/delete any extra template 'Main Camera' already in the scene so there aren't two cameras.";
            Debug.Log($"[WapisChalo] {_status}");
        }

        private static void CreateBox(Transform parent, string name, Vector3 position, Vector3 scale)
        {
            GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name = name;
            box.transform.SetParent(parent, false);
            box.transform.position = position;
            box.transform.localScale = scale;
        }

        private static void SetRef(Object target, string fieldName, Object value)
        {
            SerializedObject so = new SerializedObject(target);
            SerializedProperty prop = so.FindProperty(fieldName);
            if (prop != null)
            {
                prop.objectReferenceValue = value;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }
    }
}
