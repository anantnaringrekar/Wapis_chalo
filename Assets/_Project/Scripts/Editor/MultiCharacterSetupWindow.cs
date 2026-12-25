using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.HighDefinition;
using WapisChalo.Core;
using WapisChalo.Interaction;
using WapisChalo.MultiCharacter;
using WapisChalo.Player;

namespace WapisChalo.Editor
{
    public sealed class MultiCharacterSetupWindow : EditorWindow
    {
        private const string DataFolder = "Assets/_Project/Data";
        private const string CharacterConfigFolder = DataFolder + "/CharacterMovement";
        private const string InputReaderPath = DataFolder + "/DefaultInputReader.asset";
        private const string PlayerConfigPath = DataFolder + "/DefaultPlayerConfig.asset";
        private const string FlashlightConfigPath = DataFolder + "/DefaultFlashlightConfig.asset";
        private const string ActionsPath = "Assets/InputSystem_Actions.inputactions";
        private const string TanviGlbPath = "Assets/_Project/Models/AI/Tanvi_Photoreal.glb";

        [SerializeField] private GameObject _treePrefabOverride;
        [SerializeField] private GameObject _rockPrefabOverride;

        private sealed class SeatSpec
        {
            public CharacterId Id;
            public string Name;
            public Vector3 EyeLocal;
            public Vector3 RootLocal;
            public float StandingHeight;
            public float StandingEye;
            public float CrouchHeight;
            public float CrouchEye;
            public float WalkSpeed;
            public float SprintSpeed;
        }

        private static readonly SeatSpec[] Specs =
        {
            new SeatSpec { Id = CharacterId.Tanvi, Name = "Tanvi", EyeLocal = new Vector3(-0.5f, 1.22f, -0.7f), RootLocal = new Vector3(-0.5f, 0.2f, -0.7f), StandingHeight = 1.66f, StandingEye = 1.52f, CrouchHeight = 1.05f, CrouchEye = 0.88f, WalkSpeed = 2.5f, SprintSpeed = 4.8f },
            new SeatSpec { Id = CharacterId.Baba, Name = "Baba_Prakash", EyeLocal = new Vector3(-0.49f, 1.2f, 0.2f), RootLocal = new Vector3(-0.49f, 0.2f, 0.2f), StandingHeight = 1.78f, StandingEye = 1.63f, CrouchHeight = 1.12f, CrouchEye = 0.96f, WalkSpeed = 2.5f, SprintSpeed = 4.7f },
            new SeatSpec { Id = CharacterId.Aai, Name = "Aai_Meena", EyeLocal = new Vector3(0.49f, 1.2f, 0.2f), RootLocal = new Vector3(0.49f, 0.2f, 0.2f), StandingHeight = 1.62f, StandingEye = 1.48f, CrouchHeight = 1.0f, CrouchEye = 0.84f, WalkSpeed = 2.35f, SprintSpeed = 4.4f },
            new SeatSpec { Id = CharacterId.Aaji, Name = "Aaji", EyeLocal = new Vector3(0.5f, 1.17f, -0.75f), RootLocal = new Vector3(0.5f, 0.2f, -0.75f), StandingHeight = 1.58f, StandingEye = 1.42f, CrouchHeight = 0.98f, CrouchEye = 0.82f, WalkSpeed = 1.85f, SprintSpeed = 3.2f },
            new SeatSpec { Id = CharacterId.Chinu, Name = "Chinu", EyeLocal = new Vector3(0f, 1.06f, -0.72f), RootLocal = new Vector3(0f, 0.2f, -0.72f), StandingHeight = 1.38f, StandingEye = 1.22f, CrouchHeight = 0.92f, CrouchEye = 0.72f, WalkSpeed = 2.35f, SprintSpeed = 4.4f }
        };

        [MenuItem("Wapis Chalo/Setup/Multi-Character Solo Scene Window")]
        public static void OpenWindow()
        {
            MultiCharacterSetupWindow window = GetWindow<MultiCharacterSetupWindow>("Multi-Character Setup");
            window.minSize = new Vector2(420f, 330f);
            window.Show();
        }

        [MenuItem("Wapis Chalo/Setup/Build Multi-Character Solo Scene")]
        public static void BuildMenuCommand()
        {
            BuildInCurrentScene(false, null, null);
        }

        private void OnGUI()
        {
            EditorGUILayout.LabelField("Wapis Chalo — Multi-Character Solo Scene", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "Builds or repairs the complete setup in the OPEN scene:\n" +
                "• 5 possessable family members + shared Main Camera\n" +
                "• Free roam (story timer paused) + car get-out/get-in + story resume\n" +
                "• Door_L_JNT car door + interactable shrine, stall and forest-gate doors\n" +
                "• Persistent Konkan roadside world + 6 story-stop layers\n" +
                "• Disables legacy primitive passengers and unassigned test rigs\n\n" +
                "Controls: WASD move | Shift sprint | C crouch | Space jump | Z/X lean\n" +
                "E interact/open door | F torch | Tab or 1-5 switch | G in/out car | H story | N stop layer",
                MessageType.Info);

            _treePrefabOverride = (GameObject)EditorGUILayout.ObjectField("Optional Tree Prefab Override", _treePrefabOverride, typeof(GameObject), false);
            _rockPrefabOverride = (GameObject)EditorGUILayout.ObjectField("Optional Rock Prefab Override", _rockPrefabOverride, typeof(GameObject), false);

            if (GUILayout.Button("1. Build / Repair Everything In Open Scene", GUILayout.Height(36f)))
            {
                BuildInCurrentScene(false, _treePrefabOverride, _rockPrefabOverride);
            }

            EditorGUILayout.Space(6f);
            if (GUILayout.Button("2. Build / Repair And Enter Play Mode", GUILayout.Height(30f)))
            {
                if (BuildInCurrentScene(false, _treePrefabOverride, _rockPrefabOverride)) EditorApplication.EnterPlaymode();
            }
        }

        public static bool BuildInCurrentScene(bool silent, GameObject treePrefab, GameObject rockPrefab)
        {
            try
            {
                InputReader inputReader = EnsureInputReader();
                PlayerMovementConfig defaultMovement = GetOrCreate<PlayerMovementConfig>(PlayerConfigPath);
                FlashlightConfig flashlightConfig = GetOrCreate<FlashlightConfig>(FlashlightConfigPath);
                AssetDatabase.SaveAssets();

                Transform carTransform = FindCarTransform();
                if (carTransform == null)
                {
                    EditorUtility.DisplayDialog("Multi-Character Setup Stopped", "Could not find Car_Hatchback (or an object with Impala in its name) in the open scene. Open CarHorror_Test first, then run this command.", "OK");
                    return false;
                }

                Camera mainCamera = FindOrCreateMainCamera();
                GameObject systemsGo = GameObject.Find("MultiCharacterSystems");
                if (systemsGo == null) systemsGo = new GameObject("MultiCharacterSystems");
                MultiCharacterDirector director = systemsGo.GetComponent<MultiCharacterDirector>();
                if (director == null) director = systemsGo.AddComponent<MultiCharacterDirector>();

                PlayerInteractor interactor = systemsGo.GetComponent<PlayerInteractor>();
                if (interactor == null) interactor = systemsGo.AddComponent<PlayerInteractor>();
                interactor.enabled = true;
                interactor.Configure(inputReader, mainCamera);

                CarHorrorSceneController carStory = Object.FindAnyObjectByType<CarHorrorSceneController>();
                if (carStory == null)
                {
                    GameObject directorGo = GameObject.Find("CarDirector");
                    if (directorGo == null) directorGo = new GameObject("CarDirector");
                    carStory = directorGo.AddComponent<CarHorrorSceneController>();
                }

                SerializedObject carStorySo = new SerializedObject(carStory);
                carStorySo.FindProperty("_carRoot").objectReferenceValue = carTransform;
                carStorySo.FindProperty("_playerCamera").objectReferenceValue = mainCamera;
                carStorySo.FindProperty("_spawnPrimitiveCast").boolValue = false;
                carStorySo.FindProperty("_autoStart").boolValue = true;
                carStorySo.ApplyModifiedPropertiesWithoutUndo();
                carStory.enabled = true;

                NightCarAtmosphere atmosphere = Object.FindAnyObjectByType<NightCarAtmosphere>();
                if (atmosphere == null)
                {
                    GameObject atmGo = GameObject.Find("NightAtmosphere");
                    if (atmGo == null) atmGo = new GameObject("NightAtmosphere");
                    atmosphere = atmGo.AddComponent<NightCarAtmosphere>();
                }
                SerializedObject atmSo = new SerializedObject(atmosphere);
                atmSo.FindProperty("_carRoot").objectReferenceValue = carTransform;
                atmSo.FindProperty("_carFrontSign").floatValue = 1f;
                atmSo.FindProperty("_buildPrimitiveForest").boolValue = false;
                atmSo.ApplyModifiedPropertiesWithoutUndo();

                BuildCarPhysicalColliders(carTransform);
                CarDoorInteractable carDoor = BuildCarDoor(carTransform);

                // Find an existing scene Tanvi before we create actor hierarchies so no duplicate is left outside.
                GameObject existingTanvi = FindExistingTanviInScene();
                Light moon = FindOrCreateMoonLight();

                StopEnvironmentBuildResult world = StopEnvironmentSceneBuilder.Build(carTransform, carDoor, moon, treePrefab, rockPrefab);
                StoryStopEnvironmentDirector envDirector = systemsGo.GetComponent<StoryStopEnvironmentDirector>();
                if (envDirector == null) envDirector = systemsGo.AddComponent<StoryStopEnvironmentDirector>();
                envDirector.Configure(world.Layers, StoryStopId.JackfruitFirstStop, moon, carDoor, world.BaseFlickerLights);
                EditorUtility.SetDirty(envDirector);

                Transform anchorsRoot = GetOrCreateChild(carTransform, "CharacterSeatEyeAnchors");
                Dictionary<CharacterId, Transform> seatAnchors = new Dictionary<CharacterId, Transform>();
                for (int i = 0; i < Specs.Length; i++)
                {
                    SeatSpec s = Specs[i];
                    Transform anchor = GetOrCreateChild(anchorsRoot, "SeatEye_" + s.Id);
                    anchor.localPosition = s.EyeLocal;
                    anchor.localRotation = Quaternion.identity;
                    anchor.localScale = Vector3.one;
                    seatAnchors[s.Id] = anchor;

                    BuildSeatProxy(carTransform, director, s);
                }

                if (mainCamera.transform.parent != null) mainCamera.transform.SetParent(null, true);
                GameObject oldGeneratedActors = GameObject.Find("PlayableCharacters");
                if (oldGeneratedActors != null) DestroyImmediate(oldGeneratedActors);
                GameObject actorsRoot = new GameObject("PlayableCharacters");

                List<CharacterActor> actors = new List<CharacterActor>();
                foreach (SeatSpec s in Specs)
                {
                    actors.Add(CreateCharacterActor(actorsRoot.transform, carTransform, s, seatAnchors[s.Id], inputReader, flashlightConfig, s.Id == CharacterId.Tanvi ? existingTanvi : null));
                }

                // Reuse existing Tanvi instance was consumed; if it came from outside actorsRoot it is now parented under Tanvi.
                DisableUnassignedLegacyControllers(actors, interactor);
                ConfigureGameStateManagers(inputReader);

                interactor.InteractorBody = actors.Count > 0 ? actors[0].gameObject : systemsGo;
                director.Configure(inputReader, mainCamera, carTransform, carStory, atmosphere, envDirector, interactor, actors);
                SerializedObject directorSo = new SerializedObject(director);
                directorSo.FindProperty("_startBehavior").intValue = (int)StartBehavior.FreeRoamAtFirstStop;
                directorSo.FindProperty("_initialCharacter").intValue = (int)CharacterId.Tanvi;
                directorSo.FindProperty("_enableHotkeys").boolValue = true;
                directorSo.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(director);

                AssetDatabase.SaveAssets();
                UnityEngine.SceneManagement.Scene scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
                EditorSceneManager.MarkSceneDirty(scene);
                if (!string.IsNullOrEmpty(scene.path)) EditorSceneManager.SaveScene(scene);

                Selection.activeGameObject = systemsGo;
                Debug.Log("[WapisChalo][MultiCharacter] Build complete. Scene configured with 5 possessable characters, story/free-roam handoff and persistent stop environments.", systemsGo);

                if (!silent)
                {
                    EditorUtility.DisplayDialog("Multi-Character Build Complete",
                        "Setup finished and scene saved.\n\n" +
                        "Starts in FREE ROAM at First Stop as Tanvi (story timer paused).\n" +
                        "Tab / 1-5: switch person  |  G: get out / get in car  |  H: resume story  |  N: preview stop layer\n" +
                        "E: doors & pickups  |  F: torch  |  WASD/Shift/C/Space: move.\n\n" +
                        "Your unrigged Tanvi model appears as a standing body when she is an NPC, and stays hidden in seated/first-person modes until you supply a rigged sitting model.",
                        "OK");
                }
                return true;
            }
            catch (System.Exception ex)
            {
                Debug.LogException(ex);
                EditorUtility.DisplayDialog("Multi-Character Build Error", ex.Message, "OK");
                return false;
            }
        }

        private static void EnsureCharacterFolder()
        {
            if (!AssetDatabase.IsValidFolder(CharacterConfigFolder))
                AssetDatabase.CreateFolder(DataFolder, "CharacterMovement");
        }

        private static PlayerMovementConfig CreateCharacterMovementConfig(SeatSpec spec, PlayerMovementConfig source)
        {
            EnsureCharacterFolder();
            string path = CharacterConfigFolder + "/" + spec.Id + "_Movement.asset";
            PlayerMovementConfig cfg = AssetDatabase.LoadAssetAtPath<PlayerMovementConfig>(path);
            if (cfg == null)
            {
                cfg = ScriptableObject.CreateInstance<PlayerMovementConfig>();
                AssetDatabase.CreateAsset(cfg, path);
            }

            cfg.walkSpeed = spec.WalkSpeed;
            cfg.sprintSpeed = spec.SprintSpeed;
            cfg.crouchSpeed = source.crouchSpeed;
            cfg.acceleration = source.acceleration;
            cfg.deceleration = source.deceleration;
            cfg.allowJump = source.allowJump && spec.Id != CharacterId.Aaji;
            cfg.jumpHeight = spec.Id == CharacterId.Chinu ? 0.65f : source.jumpHeight;
            cfg.gravity = source.gravity;
            cfg.toggleCrouch = source.toggleCrouch;
            cfg.standingHeight = spec.StandingHeight;
            cfg.crouchHeight = spec.CrouchHeight;
            cfg.standingCameraHeight = spec.StandingEye;
            cfg.crouchCameraHeight = spec.CrouchEye;
            cfg.crouchTransitionSpeed = source.crouchTransitionSpeed;
            cfg.ceilingMask = source.ceilingMask;
            cfg.maxStamina = source.maxStamina;
            cfg.sprintDrainPerSecond = source.sprintDrainPerSecond;
            cfg.regenPerSecond = source.regenPerSecond;
            cfg.regenDelay = source.regenDelay;
            cfg.exhaustedRecoverThreshold = source.exhaustedRecoverThreshold;
            cfg.mouseSensitivity = source.mouseSensitivity;
            cfg.gamepadSensitivity = source.gamepadSensitivity;
            cfg.minPitch = source.minPitch;
            cfg.maxPitch = source.maxPitch;
            cfg.invertY = source.invertY;
            cfg.enableHeadBob = source.enableHeadBob;
            cfg.walkBobFrequency = source.walkBobFrequency;
            cfg.sprintBobFrequency = source.sprintBobFrequency;
            cfg.crouchBobFrequency = source.crouchBobFrequency;
            cfg.bobHorizontalAmplitude = source.bobHorizontalAmplitude;
            cfg.bobVerticalAmplitude = source.bobVerticalAmplitude;
            cfg.enableLean = source.enableLean;
            cfg.leanRollAngle = source.leanRollAngle;
            cfg.leanHorizontalOffset = source.leanHorizontalOffset;
            cfg.leanSpeed = source.leanSpeed;
            EditorUtility.SetDirty(cfg);
            return cfg;
        }

        private static CharacterActor CreateCharacterActor(
            Transform actorsRoot,
            Transform car,
            SeatSpec spec,
            Transform seatEyeAnchor,
            InputReader inputReader,
            FlashlightConfig flashlightConfig,
            GameObject existingTanvi)
        {
            PlayerMovementConfig defaultMovement = AssetDatabase.LoadAssetAtPath<PlayerMovementConfig>(PlayerConfigPath);
            PlayerMovementConfig config = CreateCharacterMovementConfig(spec, defaultMovement);

            GameObject go = new GameObject("Character_" + spec.Name);
            go.transform.SetParent(actorsRoot, false);
            go.transform.position = car.TransformPoint(spec.RootLocal);
            go.transform.rotation = Quaternion.Euler(0f, car.eulerAngles.y, 0f);

            CharacterController cc = go.AddComponent<CharacterController>();
            cc.radius = spec.Id == CharacterId.Chinu ? 0.22f : 0.28f;
            cc.height = spec.StandingHeight;
            cc.center = new Vector3(0f, spec.StandingHeight * 0.5f, 0f);
            cc.stepOffset = 0.27f;
            cc.slopeLimit = 48f;
            cc.skinWidth = 0.03f;
            cc.minMoveDistance = 0f;
            cc.enabled = false;

            GameObject pivotGo = new GameObject("CameraPivot");
            pivotGo.transform.SetParent(go.transform, false);
            pivotGo.transform.localPosition = new Vector3(0f, spec.StandingEye, 0f);
            pivotGo.transform.localRotation = Quaternion.identity;

            FirstPersonController fpc = go.AddComponent<FirstPersonController>();
            SerializedObject fpcSo = new SerializedObject(fpc);
            fpcSo.FindProperty("_inputReader").objectReferenceValue = inputReader;
            fpcSo.FindProperty("_config").objectReferenceValue = config;
            fpcSo.FindProperty("_cameraPivot").objectReferenceValue = pivotGo.transform;
            fpcSo.ApplyModifiedPropertiesWithoutUndo();
            fpc.enabled = false;

            GameObject torchGo = new GameObject("CharacterTorchSpot");
            torchGo.transform.SetParent(pivotGo.transform, false);
            torchGo.transform.localPosition = Vector3.zero;
            torchGo.transform.localRotation = Quaternion.identity;
            Light spot = torchGo.AddComponent<Light>();
            spot.type = LightType.Spot;
            spot.intensity = flashlightConfig.intensityLumens;
            spot.range = flashlightConfig.range;
            spot.spotAngle = flashlightConfig.spotAngle;
            spot.innerSpotAngle = flashlightConfig.innerSpotAngle;
            spot.useColorTemperature = true;
            spot.colorTemperature = flashlightConfig.colorTemperature;
            spot.shadows = LightShadows.Soft;
            spot.enabled = false;
            HDAdditionalLightData hd = torchGo.AddComponent<HDAdditionalLightData>();
            hd.volumetricDimmer = flashlightConfig.volumetricDimmer;

            // Component sits on the light itself, so _followTarget must remain null.
            FlashlightController torch = torchGo.AddComponent<FlashlightController>();
            SerializedObject torchSo = new SerializedObject(torch);
            torchSo.FindProperty("_inputReader").objectReferenceValue = inputReader;
            torchSo.FindProperty("_config").objectReferenceValue = flashlightConfig;
            torchSo.FindProperty("_spotLight").objectReferenceValue = spot;
            torchSo.FindProperty("_followTarget").objectReferenceValue = null;
            torchSo.ApplyModifiedPropertiesWithoutUndo();
            torch.enabled = false;

            Transform visual = null;
            if (spec.Id == CharacterId.Tanvi)
            {
                GameObject visualGo = existingTanvi;
                if (visualGo == null)
                {
                    GameObject asset = AssetDatabase.LoadAssetAtPath<GameObject>(TanviGlbPath);
                    if (asset != null) visualGo = PrefabUtility.InstantiatePrefab(asset) as GameObject;
                    if (visualGo == null && asset != null) visualGo = Object.Instantiate(asset);
                }
                if (visualGo != null)
                {
                    visualGo.name = "Tanvi_StandingVisual_Unrigged";
                    visualGo.transform.SetParent(go.transform, false);
                    AlignStandingVisualFeet(visualGo, go.transform, 1.62f);
                    visual = visualGo.transform;
                }
            }

            CharacterActor actor = go.AddComponent<CharacterActor>();
            actor.Configure(spec.Id, FriendlyName(spec.Id), fpc, cc, torch, pivotGo.transform, seatEyeAnchor, spec.RootLocal, visual, true);
            actor.SetVisualVisible(false);
            EditorUtility.SetDirty(actor);
            return actor;
        }

        private static string FriendlyName(CharacterId id)
        {
            switch (id)
            {
                case CharacterId.Baba: return "Baba (Prakash)";
                case CharacterId.Aai: return "Aai (Meena)";
                default: return id.ToString();
            }
        }

        private static void AlignStandingVisualFeet(GameObject visual, Transform actorRoot, float targetHeight)
        {
            visual.transform.localPosition = Vector3.zero;
            visual.transform.localRotation = Quaternion.Euler(0f, -90f, 0f); // Mesh faces local +X; turn to actor +Z.
            visual.transform.localScale = Vector3.one;

            Bounds bounds;
            if (!TryGetRendererBounds(visual, out bounds) || bounds.size.y < 0.01f) return;
            float factor = targetHeight / bounds.size.y;
            visual.transform.localScale = Vector3.one * factor;

            Bounds fitted;
            TryGetRendererBounds(visual, out fitted);
            Vector3 shift = new Vector3(actorRoot.position.x - fitted.center.x, actorRoot.position.y - fitted.min.y, actorRoot.position.z - fitted.center.z);
            visual.transform.position += shift;
            visual.SetActive(false);
        }

        private static bool TryGetRendererBounds(GameObject root, out Bounds result)
        {
            Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
            result = new Bounds(root.transform.position, Vector3.one);
            bool any = false;
            for (int i = 0; i < renderers.Length; i++)
            {
                if (!any) { result = renderers[i].bounds; any = true; }
                else result.Encapsulate(renderers[i].bounds);
            }
            return any;
        }

        private static void BuildCarPhysicalColliders(Transform car)
        {
            Transform existing = car.Find("Car_PhysicalCollision");
            if (existing != null) Object.DestroyImmediate(existing.gameObject);
            GameObject root = new GameObject("Car_PhysicalCollision");
            root.transform.SetParent(car, false);
            root.layer = 2;

            AddCarBox(root.transform, "Floor_Stepable", new Vector3(0f, 0.12f, 0f), new Vector3(1.72f, 0.12f, 3.5f));
            AddCarBox(root.transform, "Roof_Block", new Vector3(0f, 1.52f, -0.05f), new Vector3(1.68f, 0.08f, 2.8f));
            AddCarBox(root.transform, "Bonnet_Block", new Vector3(0f, 0.46f, 2.12f), new Vector3(1.85f, 0.76f, 1.05f));
            AddCarBox(root.transform, "Boot_Block", new Vector3(0f, 0.5f, -2.15f), new Vector3(1.85f, 0.8f, 0.95f));
            AddCarBox(root.transform, "Rear_Bench", new Vector3(0f, 0.46f, -0.88f), new Vector3(1.48f, 0.5f, 0.62f));
            AddCarBox(root.transform, "Front_Seat_L", new Vector3(-0.46f, 0.46f, 0.25f), new Vector3(0.52f, 0.52f, 0.52f));
            AddCarBox(root.transform, "Front_Seat_R", new Vector3(0.46f, 0.46f, 0.25f), new Vector3(0.52f, 0.52f, 0.52f));
        }

        private static void AddCarBox(Transform parent, string name, Vector3 localPos, Vector3 localSize)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = Vector3.one;
            go.layer = 2;
            BoxCollider col = go.AddComponent<BoxCollider>();
            col.size = localSize;
        }

        private static CarDoorInteractable BuildCarDoor(Transform car)
        {
            Transform old = car.Find("Car_LeftDoor_Interaction");
            if (old != null) Object.DestroyImmediate(old.gameObject);

            GameObject proxy = new GameObject("Car_LeftDoor_Interaction");
            proxy.transform.SetParent(car, false);
            proxy.transform.localPosition = new Vector3(-1.12f, 0.88f, -0.3f);
            proxy.transform.localScale = Vector3.one;
            proxy.layer = 0;
            BoxCollider col = proxy.AddComponent<BoxCollider>();
            col.size = new Vector3(0.16f, 0.78f, 1.05f);

            Transform hinge = FindDeepChild(car, "Door_L_JNT");
            if (hinge == null)
            {
                GameObject fallback = new GameObject("Door_L_JNT_FallbackPivot");
                fallback.transform.SetParent(car, false);
                fallback.transform.localPosition = new Vector3(-1.0f, 0.32f, -0.72f);
                hinge = fallback.transform;
                Debug.LogWarning("[WapisChalo] Door_L_JNT was not found in car FBX hierarchy; using fallback pivot. Adjust door angle if needed.", proxy);
            }

            CarDoorInteractable door = proxy.AddComponent<CarDoorInteractable>();
            door.Configure(hinge, -62f, true);
            EditorUtility.SetDirty(door);
            return door;
        }

        private static void BuildSeatProxy(Transform car, MultiCharacterDirector director, SeatSpec spec)
        {
            string name = "SeatInteract_" + spec.Id;
            Transform old = car.Find(name);
            if (old != null) Object.DestroyImmediate(old.gameObject);

            GameObject proxy = new GameObject(name);
            proxy.transform.SetParent(car, false);
            proxy.transform.localPosition = new Vector3(spec.EyeLocal.x, 0.67f, spec.EyeLocal.z);
            proxy.transform.localRotation = Quaternion.identity;
            proxy.transform.localScale = Vector3.one;
            proxy.layer = 0;
            BoxCollider col = proxy.AddComponent<BoxCollider>();
            col.isTrigger = true;
            col.size = new Vector3(0.44f, 0.42f, 0.44f);

            SeatInteractable seat = proxy.AddComponent<SeatInteractable>();
            seat.Configure(director, spec.Id, "Sit in " + FriendlyName(spec.Id) + "'s seat");
            EditorUtility.SetDirty(seat);
        }

        private static InputReader EnsureInputReader()
        {
            InputReader reader = GetOrCreate<InputReader>(InputReaderPath);
            InputActionAsset actions = AssetDatabase.LoadAssetAtPath<InputActionAsset>(ActionsPath);
            if (actions != null)
            {
                SerializedObject so = new SerializedObject(reader);
                so.FindProperty("_actionsAsset").objectReferenceValue = actions;
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(reader);
            }
            else
            {
                Debug.LogError("[WapisChalo] Missing input asset at " + ActionsPath + "; check your Project's input actions file.");
            }
            return reader;
        }

        private static T GetOrCreate<T>(string path) where T : ScriptableObject
        {
            T asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset == null)
            {
                asset = ScriptableObject.CreateInstance<T>();
                AssetDatabase.CreateAsset(asset, path);
            }
            return asset;
        }

        private static Transform FindCarTransform()
        {
            GameObject named = GameObject.Find("Car_Hatchback");
            if (named != null) return named.transform;
            foreach (Transform t in Resources.FindObjectsOfTypeAll<Transform>())
            {
                if (!t.gameObject.scene.IsValid()) continue;
                string n = t.name.ToLowerInvariant();
                if (n.Contains("impala") || n.Contains("car_chevy")) return t;
            }
            return null;
        }

        private static Camera FindOrCreateMainCamera()
        {
            Camera cam = Camera.main;
            if (cam == null)
            {
                foreach (Camera candidate in Resources.FindObjectsOfTypeAll<Camera>())
                {
                    if (candidate.gameObject.scene.IsValid()) { cam = candidate; break; }
                }
            }
            if (cam == null)
            {
                GameObject go = new GameObject("Main Camera");
                go.tag = "MainCamera";
                cam = go.AddComponent<Camera>();
            }
            cam.gameObject.tag = "MainCamera";
            cam.enabled = true;
            cam.nearClipPlane = 0.05f;
            if (cam.GetComponent<HDAdditionalCameraData>() == null) cam.gameObject.AddComponent<HDAdditionalCameraData>();

            AudioListener[] listeners = Resources.FindObjectsOfTypeAll<AudioListener>();
            AudioListener keep = cam.GetComponent<AudioListener>();
            for (int i = 0; i < listeners.Length; i++)
            {
                if (!listeners[i].gameObject.scene.IsValid()) continue;
                if (listeners[i] == keep) continue;
                Object.DestroyImmediate(listeners[i]);
            }
            if (keep == null) cam.gameObject.AddComponent<AudioListener>();
            return cam;
        }

        private static Light FindOrCreateMoonLight()
        {
            Light found = null;
            foreach (Light l in Resources.FindObjectsOfTypeAll<Light>())
            {
                if (!l.gameObject.scene.IsValid() || l.type != LightType.Directional) continue;
                if (found == null || l.transform.forward.y < found.transform.forward.y) found = l;
            }
            if (found == null)
            {
                GameObject go = new GameObject("Moon_Directional");
                go.transform.rotation = Quaternion.Euler(38f, -32f, 0f);
                found = go.AddComponent<Light>();
                found.type = LightType.Directional;
                found.color = new Color(0.55f, 0.68f, 1f);
                found.intensity = 0.4f;
                found.shadows = LightShadows.Soft;
            }
            found.enabled = true;
            return found;
        }

        private static GameObject FindExistingTanviInScene()
        {
            foreach (GameObject go in Resources.FindObjectsOfTypeAll<GameObject>())
            {
                if (!go.scene.IsValid()) continue;
                if (IsUnderNamed(go.transform, "PlayableCharacters")) continue;
                string n = go.name.ToLowerInvariant();
                if (n.StartsWith("tanvi") && n != "tanviseat" && !n.Contains("camera") && !n.Contains("anchor"))
                    return go;
            }
            return null;
        }

        private static bool IsUnderNamed(Transform t, string objectName)
        {
            while (t != null)
            {
                if (t.name == objectName) return true;
                t = t.parent;
            }
            return false;
        }

        private static Transform FindDeepChild(Transform root, string childName)
        {
            if (root.name == childName) return root;
            for (int i = 0; i < root.childCount; i++)
            {
                Transform found = FindDeepChild(root.GetChild(i), childName);
                if (found != null) return found;
            }
            return null;
        }

        private static Transform GetOrCreateChild(Transform parent, string name)
        {
            Transform existing = parent.Find(name);
            if (existing != null) return existing;
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            return go.transform;
        }

        private static void DisableUnassignedLegacyControllers(List<CharacterActor> ownedActors, PlayerInteractor keepInteractor)
        {
            List<FirstPersonController> ownedFpc = new List<FirstPersonController>();
            List<FlashlightController> ownedTorch = new List<FlashlightController>();
            for (int i = 0; i < ownedActors.Count; i++)
            {
                if (ownedActors[i].FirstPerson != null) ownedFpc.Add(ownedActors[i].FirstPerson);
                if (ownedActors[i].Flashlight != null) ownedTorch.Add(ownedActors[i].Flashlight);
            }

            foreach (FirstPersonController fpc in Resources.FindObjectsOfTypeAll<FirstPersonController>())
            {
                if (fpc.gameObject.scene.IsValid() && !ownedFpc.Contains(fpc)) fpc.enabled = false;
            }
            foreach (FlashlightController torch in Resources.FindObjectsOfTypeAll<FlashlightController>())
            {
                if (torch.gameObject.scene.IsValid() && !ownedTorch.Contains(torch))
                {
                    torch.ForceOff();
                    torch.enabled = false;
                }
            }
            foreach (PlayerInteractor pi in Resources.FindObjectsOfTypeAll<PlayerInteractor>())
            {
                if (pi.gameObject.scene.IsValid() && pi != keepInteractor) pi.enabled = false;
            }
        }

        private static void ConfigureGameStateManagers(InputReader inputReader)
        {
            foreach (GameStateManager manager in Resources.FindObjectsOfTypeAll<GameStateManager>())
            {
                if (!manager.gameObject.scene.IsValid()) continue;
                SerializedObject so = new SerializedObject(manager);
                so.FindProperty("_inputReader").objectReferenceValue = inputReader;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }
    }
}
