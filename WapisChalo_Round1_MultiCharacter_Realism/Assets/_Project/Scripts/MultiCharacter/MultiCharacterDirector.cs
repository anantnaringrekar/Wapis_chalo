using System;
using System.Collections;
using System.IO;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using WapisChalo.Core;
using WapisChalo.Interaction;
using WapisChalo.Player;

namespace WapisChalo.MultiCharacter
{
    /// <summary>
    /// Solo multi-character possession, car seat/free-roam transitions, camera ownership
    /// and hotkeys. Story timers pause during free roam so exploration is never forced.
    /// </summary>
    public sealed class MultiCharacterDirector : MonoBehaviour
    {
        [Header("Scene References")]
        [SerializeField] private InputReader _inputReader;
        [SerializeField] private Camera _mainCamera;
        [SerializeField] private Transform _carRoot;
        [SerializeField] private CarHorrorSceneController _carStory;
        [SerializeField] private NightCarAtmosphere _carAtmosphere;
        [SerializeField] private StoryStopEnvironmentDirector _environment;
        [SerializeField] private PlayerInteractor _playerInteractor;
        [SerializeField] private List<CharacterActor> _characters = new List<CharacterActor>();

        [Header("Start & Free Roam")]
        [SerializeField] private StartBehavior _startBehavior = StartBehavior.FreeRoamAtFirstStop;
        [SerializeField] private CharacterId _initialCharacter = CharacterId.Tanvi;
        [SerializeField] private float _reenterCarDistance = 4.2f;

        [Header("Free-Look Seated Camera")]
        [SerializeField] private float _seatedMouseSensitivity = 0.11f;
        [SerializeField] private float _seatedYawMin = -115f;
        [SerializeField] private float _seatedYawMax = 145f;
        [SerializeField] private float _seatedPitchMin = -45f;
        [SerializeField] private float _seatedPitchMax = 45f;

        [Header("Debug / Test Controls")]
        [SerializeField] private bool _enableHotkeys = true;
        [SerializeField] private bool _showHud = true;
        [SerializeField] private bool _enableReviewCapture = true;

        private readonly HashSet<CharacterId> _seatedCharacters = new HashSet<CharacterId>();
        private PlayerControlMode _mode = PlayerControlMode.OnFootFree;
        private CharacterActor _activeActor;
        private float _lookYaw;
        private float _lookPitch;
        private CarHorrorSceneController.StoryPhase _lastStoryPhase;
        private bool _manualEnvironmentOverride;
        private bool _suppressHud;

        public CharacterActor ActiveCharacter => _activeActor;
        public CharacterId ActiveCharacterId => _activeActor != null ? _activeActor.Id : _initialCharacter;
        public PlayerControlMode Mode => _mode;
        public bool EnableHotkeys { get => _enableHotkeys; set => _enableHotkeys = value; }

        public void Configure(
            InputReader inputReader,
            Camera mainCamera,
            Transform carRoot,
            CarHorrorSceneController carStory,
            NightCarAtmosphere carAtmosphere,
            StoryStopEnvironmentDirector environment,
            PlayerInteractor playerInteractor,
            List<CharacterActor> characters)
        {
            _inputReader = inputReader;
            _mainCamera = mainCamera;
            _carRoot = carRoot;
            _carStory = carStory;
            _carAtmosphere = carAtmosphere;
            _environment = environment;
            _playerInteractor = playerInteractor;
            _characters = characters ?? new List<CharacterActor>();
        }

        private void Awake()
        {
            ResolveReferences();
            // CarHorror_Test has no GameStateManager to enable the Player action map.
            if (_inputReader != null) _inputReader.EnablePlayerInput();
            _seatedCharacters.Clear();
            for (int i = 0; i < _characters.Count; i++)
            {
                CharacterActor actor = _characters[i];
                if (actor == null) continue;
                actor.EnsureInitialized();
                actor.DisableAllControl();
                actor.SetPresentationControlled(false);
                _seatedCharacters.Add(actor.Id);
            }
        }

        private void ResolveReferences()
        {
            if (_mainCamera == null) _mainCamera = Camera.main;
            if (_mainCamera == null) _mainCamera = FindAnyObjectByType<Camera>();
            if (_carStory == null) _carStory = FindAnyObjectByType<CarHorrorSceneController>();
            if (_carRoot == null)
            {
                if (_carStory != null && _carStory.CarRootTransform != null) _carRoot = _carStory.CarRootTransform;
                else
                {
                    GameObject car = GameObject.Find("Car_Hatchback");
                    if (car != null) _carRoot = car.transform;
                }
            }
            if (_carAtmosphere == null) _carAtmosphere = FindAnyObjectByType<NightCarAtmosphere>();
            if (_environment == null) _environment = FindAnyObjectByType<StoryStopEnvironmentDirector>();
            if (_playerInteractor == null) _playerInteractor = GetComponent<PlayerInteractor>();
        }

        private IEnumerator Start()
        {
            // Let CarHorrorSceneController and NightCarAtmosphere finish their Start setup first.
            yield return null;
            ApplyStartBehavior();
        }

        private void ApplyStartBehavior()
        {
            switch (_startBehavior)
            {
                case StartBehavior.FreeRoamAtFirstStop:
                    if (_environment != null) _environment.ActivateStop(StoryStopId.JackfruitFirstStop);
                    _manualEnvironmentOverride = true;
                    ExitCarAndRoam(_initialCharacter);
                    break;
                case StartBehavior.SeatedPausedAtCurrentPhase:
                    SitInSeat(_initialCharacter, false);
                    break;
                case StartBehavior.SeatedStoryLive:
                    ResumeStory(_initialCharacter);
                    break;
            }
        }

        public CharacterActor FindActor(CharacterId id)
        {
            for (int i = 0; i < _characters.Count; i++)
            {
                if (_characters[i] != null && _characters[i].Id == id) return _characters[i];
            }
            return null;
        }

        public void SwitchCharacter(CharacterId id)
        {
            CharacterActor target = FindActor(id);
            if (target == null) return;

            if (_mode == PlayerControlMode.OnFootFree || !_seatedCharacters.Contains(id))
            {
                CharacterActor previous = _activeActor;
                Vector3 position;
                Quaternion rotation;
                if (_seatedCharacters.Contains(id))
                {
                    position = FindSafeExitWorldPoint(id);
                    rotation = ExitFacingRotation(position);
                }
                else
                {
                    position = target.transform.position;
                    rotation = target.transform.rotation;
                }

                if (previous != null && previous != target && !_seatedCharacters.Contains(previous.Id))
                {
                    previous.PlaceStanding(previous.transform.position, previous.transform.rotation, false, false);
                }

                _mode = PlayerControlMode.OnFootFree;
                ApplyOnFootPauseState();
                target.PlaceStanding(position, rotation, true, true);
                AttachCameraToPivot(target);
                SetActiveActor(target);
                _seatedCharacters.Remove(id);
            }
            else
            {
                SitInSeat(id, _mode == PlayerControlMode.SeatedStoryLive);
            }
        }

        public void ExitCarAndRoam(CharacterId id)
        {
            CharacterActor target = FindActor(id);
            if (target == null) return;

            Vector3 position = FindSafeExitWorldPoint(id);
            Quaternion rotation = ExitFacingRotation(position);
            _mode = PlayerControlMode.OnFootFree;
            ApplyOnFootPauseState();
            target.PlaceStanding(position, rotation, true, true);
            AttachCameraToPivot(target);
            SetActiveActor(target);
            _seatedCharacters.Remove(id);
        }

        public void SitInSeat(CharacterId id, bool resumeStory)
        {
            CharacterActor target = FindActor(id);
            if (target == null || target.SeatEyeAnchor == null) return;

            Vector3 rootWorld = _carRoot != null
                ? _carRoot.TransformPoint(target.SeatRootLocalPosition)
                : target.SeatEyeAnchor.position + Vector3.down;
            Quaternion seatRotation = _carRoot != null ? Quaternion.Euler(0f, _carRoot.eulerAngles.y, 0f) : target.SeatEyeAnchor.rotation;
            target.SetSeatedPose(rootWorld, seatRotation);
            _seatedCharacters.Add(id);
            SetActiveActor(target);

            if (resumeStory)
            {
                _mode = PlayerControlMode.SeatedStoryLive;
                _manualEnvironmentOverride = false;
                if (_carStory != null)
                {
                    _carStory.ExternalCameraControl = false;
                    _carStory.PauseStoryTimeline = false;
                    _carStory.PauseRoadScroll = false;
                    _carStory.SetSeatAnchor(target.SeatEyeAnchor);
                    _lastStoryPhase = _carStory.Phase;
                }
                if (_carAtmosphere != null) _carAtmosphere.ScrollEnabled = true;
                if (_mainCamera != null)
                    _mainCamera.transform.SetParent(_carRoot, true);
                if (_environment != null && _carStory != null)
                    _environment.ActivateStop(MapPhaseToStop(_carStory.Phase));
            }
            else
            {
                _mode = PlayerControlMode.SeatedPaused;
                ApplyOnFootPauseState(); // Keeps story timeline and road scrolling paused.

                if (_mainCamera != null)
                {
                    _mainCamera.transform.SetParent(target.SeatEyeAnchor, false);
                    _mainCamera.transform.localPosition = Vector3.zero;
                    _mainCamera.transform.localRotation = Quaternion.identity;
                }
                _lookYaw = 0f;
                _lookPitch = 0f;
                target.EnableFreeSeatedTorch(true);
            }

            if (_playerInteractor != null)
            {
                _playerInteractor.InteractorBody = target.gameObject;
                // Live story mode owns E/F prompts through CarHorrorSceneController.
                _playerInteractor.enabled = !resumeStory;
            }
        }

        public void ResumeStory(CharacterId asCharacter)
        {
            // Gather the family into their canonical seats so live story phases make physical sense.
            for (int i = 0; i < _characters.Count; i++)
            {
                CharacterActor actor = _characters[i];
                if (actor == null || actor.SeatEyeAnchor == null) continue;
                Vector3 rootWorld = _carRoot != null
                    ? _carRoot.TransformPoint(actor.SeatRootLocalPosition)
                    : actor.SeatEyeAnchor.position + Vector3.down;
                Quaternion rot = _carRoot != null ? Quaternion.Euler(0f, _carRoot.eulerAngles.y, 0f) : Quaternion.identity;
                actor.SetSeatedPose(rootWorld, rot);
                _seatedCharacters.Add(actor.Id);
            }
            SitInSeat(asCharacter, true);
        }

        private void ApplyOnFootPauseState()
        {
            if (_carStory != null)
            {
                _carStory.ExternalCameraControl = true;
                _carStory.PauseStoryTimeline = true;
                _carStory.PauseRoadScroll = true;
            }
            if (_carAtmosphere != null) _carAtmosphere.ScrollEnabled = false;
        }

        private void SetActiveActor(CharacterActor activeTarget)
        {
            _activeActor = activeTarget;
            for (int i = 0; i < _characters.Count; i++)
            {
                if (_characters[i] != null)
                    _characters[i].SetPresentationControlled(ReferenceEquals(_characters[i], activeTarget));
            }
            if (_playerInteractor != null)
            {
                _playerInteractor.InteractorBody = activeTarget.gameObject;
                _playerInteractor.enabled = _mode != PlayerControlMode.SeatedStoryLive;
            }
        }

        private void AttachCameraToPivot(CharacterActor actor)
        {
            if (_mainCamera == null || actor == null || actor.CameraPivot == null) return;
            _mainCamera.transform.SetParent(actor.CameraPivot, false);
            _mainCamera.transform.localPosition = Vector3.zero;
            _mainCamera.transform.localRotation = Quaternion.identity;
        }

        private void LateUpdate()
        {
            // Keep the active character's light aligned to the camera (FPC is disabled while seated).
            if (_mode != PlayerControlMode.SeatedStoryLive && _activeActor != null && _mainCamera != null)
            {
                FlashlightController torch = _activeActor.Flashlight;
                if (torch != null && torch.enabled)
                {
                    Transform t = torch.transform;
                    t.position = _mainCamera.transform.position + _mainCamera.transform.forward * 0.05f;
                    t.rotation = _mainCamera.transform.rotation;
                }
            }
        }

        public void CaptureReviewScreenshot()
        {
            if (isActiveAndEnabled) StartCoroutine(CaptureReviewRoutine());
        }

        private IEnumerator CaptureReviewRoutine()
        {
            _suppressHud = true;
            yield return new WaitForEndOfFrame();

            string folder = Path.Combine(Directory.GetCurrentDirectory(), "ReviewShots");
            Directory.CreateDirectory(folder);
            string fileName = "Wapis_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".png";
            string fullPath = Path.Combine(folder, fileName);

            Texture2D shot = ScreenCapture.CaptureScreenshotAsTexture();
            byte[] png = shot.EncodeToPNG();
            File.WriteAllBytes(fullPath, png);
            Destroy(shot);

            _suppressHud = false;
            Debug.Log("[WapisChalo][Review] Saved clean review screenshot: " + fullPath);
        }

        private void Update()
        {
            if (_enableReviewCapture && Keyboard.current != null && Keyboard.current.f9Key.wasPressedThisFrame)
                CaptureReviewScreenshot();

            HandleHotkeys();

            if (_mode == PlayerControlMode.SeatedPaused) UpdatePausedSeatedLook();
            UpdateLiveStoryDrivingState();
            SyncEnvironmentWithStoryPhase();
        }

        private void HandleHotkeys()
        {
            if (!_enableHotkeys) return;
            if (GameStateManager.Instance != null && GameStateManager.Instance.CurrentState != GameState.Playing) return;
            Keyboard keyboard = Keyboard.current;
            if (keyboard == null) return;

            if (keyboard.tabKey.wasPressedThisFrame) CycleCharacter();
            if (keyboard.digit1Key.wasPressedThisFrame) SwitchCharacter(CharacterId.Tanvi);
            if (keyboard.digit2Key.wasPressedThisFrame) SwitchCharacter(CharacterId.Baba);
            if (keyboard.digit3Key.wasPressedThisFrame) SwitchCharacter(CharacterId.Aai);
            if (keyboard.digit4Key.wasPressedThisFrame) SwitchCharacter(CharacterId.Aaji);
            if (keyboard.digit5Key.wasPressedThisFrame) SwitchCharacter(CharacterId.Chinu);

            if (keyboard.gKey.wasPressedThisFrame)
            {
                if (_mode != PlayerControlMode.OnFootFree)
                    ExitCarAndRoam(ActiveCharacterId);
                else if (IsNearCar())
                    SitInSeat(ActiveCharacterId, false);
            }

            if (keyboard.hKey.wasPressedThisFrame)
            {
                if (_mode != PlayerControlMode.SeatedStoryLive) ResumeStory(ActiveCharacterId);
            }

            if (keyboard.nKey.wasPressedThisFrame && _environment != null)
            {
                _environment.NextStop();
                _manualEnvironmentOverride = true;
                if (_mode == PlayerControlMode.OnFootFree) ApplyOnFootPauseState();
            }

            Mouse mouse = Mouse.current;
            if (mouse != null && _mode != PlayerControlMode.SeatedStoryLive)
            {
                if (mouse.leftButton.wasPressedThisFrame && Cursor.lockState != CursorLockMode.Locked)
                {
                    Cursor.lockState = CursorLockMode.Locked;
                    Cursor.visible = false;
                }
            }
            if (keyboard.escapeKey.wasPressedThisFrame)
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
        }

        private void CycleCharacter()
        {
            if (_characters.Count == 0 || _activeActor == null) return;
            int current = _characters.IndexOf(_activeActor);
            for (int step = 1; step <= _characters.Count; step++)
            {
                CharacterActor candidate = _characters[(current + step) % _characters.Count];
                if (candidate != null)
                {
                    SwitchCharacter(candidate.Id);
                    return;
                }
            }
        }

        private void UpdatePausedSeatedLook()
        {
            if (_mainCamera == null || _activeActor == null) return;
            Mouse mouse = Mouse.current;
            if (mouse != null && Cursor.lockState == CursorLockMode.Locked)
            {
                Vector2 delta = mouse.delta.ReadValue();
                _lookYaw = Mathf.Clamp(_lookYaw + delta.x * _seatedMouseSensitivity, _seatedYawMin, _seatedYawMax);
                _lookPitch = Mathf.Clamp(_lookPitch - delta.y * _seatedMouseSensitivity, _seatedPitchMin, _seatedPitchMax);
            }
            _mainCamera.transform.localRotation = Quaternion.Euler(_lookPitch, _lookYaw, 0f);
        }

        private void UpdateLiveStoryDrivingState()
        {
            if (_mode != PlayerControlMode.SeatedStoryLive || _carStory == null) return;
            bool moving = IsDrivingPhase(_carStory.Phase);
            if (_carAtmosphere != null) _carAtmosphere.ScrollEnabled = moving;
            if (_carStory.PauseRoadScroll == moving) _carStory.PauseRoadScroll = !moving;
        }

        private void SyncEnvironmentWithStoryPhase()
        {
            if (_mode != PlayerControlMode.SeatedStoryLive || _manualEnvironmentOverride || _environment == null || _carStory == null)
                return;
            if (_carStory.Phase != _lastStoryPhase)
            {
                _lastStoryPhase = _carStory.Phase;
                _environment.ActivateStop(MapPhaseToStop(_lastStoryPhase));
            }
        }

        private bool IsNearCar()
        {
            if (_activeActor == null || _carRoot == null) return true;
            Vector3 delta = _activeActor.transform.position - _carRoot.position;
            delta.y = 0f;
            return delta.magnitude <= _reenterCarDistance;
        }

        public static bool IsDrivingPhase(CarHorrorSceneController.StoryPhase phase)
        {
            switch (phase)
            {
                case CarHorrorSceneController.StoryPhase.ShortcutAndRules:
                case CarHorrorSceneController.StoryPhase.FrogsAndRabbit:
                case CarHorrorSceneController.StoryPhase.MilestoneLoop:
                case CarHorrorSceneController.StoryPhase.OtherCar:
                case CarHorrorSceneController.StoryPhase.AlmostHomeDark:
                case CarHorrorSceneController.StoryPhase.RunningBabaClimax:
                    return true;
                default:
                    return false;
            }
        }

        public static StoryStopId MapPhaseToStop(CarHorrorSceneController.StoryPhase phase)
        {
            switch (phase)
            {
                case CarHorrorSceneController.StoryPhase.ShortcutAndRules:
                case CarHorrorSceneController.StoryPhase.FrogsAndRabbit:
                    return StoryStopId.HighwayJam;
                case CarHorrorSceneController.StoryPhase.MilestoneLoop:
                    return StoryStopId.DevgaonSixLoop;
                case CarHorrorSceneController.StoryPhase.FirstStop:
                    return StoryStopId.JackfruitFirstStop;
                case CarHorrorSceneController.StoryPhase.LanternFour:
                case CarHorrorSceneController.StoryPhase.OtherCar:
                    return StoryStopId.LanternWomanFour;
                case CarHorrorSceneController.StoryPhase.FinalLevelTree:
                    return StoryStopId.FinalJackfruitClearing;
                default:
                    return StoryStopId.PunctureStop;
            }
        }

        private Vector3 FindSafeExitWorldPoint(CharacterId id)
        {
            Vector3 local;
            switch (id)
            {
                case CharacterId.Baba: local = new Vector3(-1.85f, 0f, 0.32f); break;
                case CharacterId.Aai: local = new Vector3(1.85f, 0f, 0.32f); break;
                case CharacterId.Aaji: local = new Vector3(1.85f, 0f, -0.78f); break;
                case CharacterId.Chinu: local = new Vector3(-1.85f, 0f, -0.85f); break;
                default: local = new Vector3(-1.85f, 0f, -0.62f); break;
            }

            Vector3[] offsets =
            {
                Vector3.zero, new Vector3(0f, 0f, 0.55f), new Vector3(0f, 0f, -0.55f), new Vector3(-0.45f, 0f, 0f), new Vector3(0.45f, 0f, 0f)
            };

            for (int i = 0; i < offsets.Length; i++)
            {
                Vector3 world = _carRoot != null ? _carRoot.TransformPoint(local + offsets[i]) : local + offsets[i];
                Vector3 ground = ProjectToGround(world);
                Vector3 probe = ground + Vector3.up * 0.9f;
                if (!Physics.CheckSphere(probe, 0.3f, ~0, QueryTriggerInteraction.Ignore)) return ground;
            }

            return ProjectToGround(_carRoot != null ? _carRoot.TransformPoint(local) : local);
        }

        private Vector3 ProjectToGround(Vector3 position)
        {
            Vector3 origin = position + Vector3.up * 4f;
            RaycastHit hit;
            if (Physics.Raycast(origin, Vector3.down, out hit, 12f, ~0, QueryTriggerInteraction.Ignore))
            {
                bool onCar = _carRoot != null && hit.transform.IsChildOf(_carRoot);
                if (!onCar) return hit.point;
            }
            return new Vector3(position.x, _carRoot != null ? _carRoot.position.y : 0f, position.z);
        }

        private Quaternion ExitFacingRotation(Vector3 exitPosition)
        {
            Vector3 away = _carRoot != null ? exitPosition - _carRoot.position : Vector3.left;
            away.y = 0f;
            if (away.sqrMagnitude < 0.001f) away = Vector3.left;
            return Quaternion.LookRotation(away.normalized, Vector3.up);
        }

        private void OnGUI()
        {
            if (!_showHud || _suppressHud || _activeActor == null) return;

            string modeText = _mode == PlayerControlMode.OnFootFree
                ? "FREE ROAM (story paused)"
                : (_mode == PlayerControlMode.SeatedPaused ? "IN CAR — FREE LOOK (story paused)" : "IN CAR — STORY LIVE");

            string line1 = _activeActor.DisplayName + "  |  " + modeText;
            string line2 = "Tab / 1-5 Switch person   G Get out / Get in car   H Resume story   N Preview stop   E Interact   F Light";
            string line3 = _environment != null ? "Location: " + _environment.ActiveStopName : string.Empty;

            DrawShadowLabel(new Vector2(16f, 12f), line1);
            DrawShadowLabel(new Vector2(16f, 34f), line2);
            if (!string.IsNullOrEmpty(line3)) DrawShadowLabel(new Vector2(16f, 56f), line3);

            if (_playerInteractor != null && !string.IsNullOrEmpty(_playerInteractor.CurrentPrompt))
            {
                string prompt = "[E] " + _playerInteractor.CurrentPrompt;
                GUIStyle style = new GUIStyle(GUI.skin.label)
                {
                    fontSize = 18,
                    fontStyle = FontStyle.Bold,
                    alignment = TextAnchor.MiddleCenter
                };
                GUI.color = Color.black;
                GUI.Label(new Rect(Screen.width * 0.5f - 299f, Screen.height - 91f, 600f, 30f), prompt, style);
                GUI.color = new Color(0.95f, 0.86f, 0.62f);
                GUI.Label(new Rect(Screen.width * 0.5f - 300f, Screen.height - 92f, 600f, 30f), prompt, style);
                GUI.color = Color.white;
            }
        }

        private static void DrawShadowLabel(Vector2 position, string text)
        {
            GUI.color = Color.black;
            GUI.Label(new Rect(position.x + 1f, position.y + 1f, 1100f, 26f), text);
            GUI.color = Color.white;
            GUI.Label(new Rect(position.x, position.y, 1100f, 26f), text);
        }
    }
}
