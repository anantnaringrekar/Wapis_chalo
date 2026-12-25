using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.HighDefinition;

namespace WapisChalo.Core
{
    /// <summary>
    /// Wapis Chalo — First-Person 3D Car Horror Director.
    /// No menus, no multiple-choice popups. Player sits in Tanvi's rear-left window seat,
    /// looks around freely with the mouse, toggles phone torch with F, and interacts with
    /// things in the 3D car by LOOKING at them and pressing E.
    /// Physical actions (opening the door early vs pulling handbrake, saving battery vs torch,
    /// answering Chinu's call, going back to the jackfruit tree, picking which boy) drive endings.
    /// </summary>
    public sealed class CarHorrorSceneController : MonoBehaviour
    {
        public enum StoryPhase
        {
            ShortcutAndRules,
            FrogsAndRabbit,
            MilestoneLoop,
            FirstStop,
            LanternFour,
            OtherCar,
            PunctureThud,
            AlmostHomeDark,
            RunningBabaClimax,
            PostHandbrake,
            MorningHome,
            PhoneCall,
            AfterTheCall,
            FinalLevelTree,
            Ended
        }

        [Header("Core References (auto-found if left blank)")]
        [SerializeField] private Camera _playerCamera;
        [SerializeField] private Transform _carRoot;
        [SerializeField] private Transform _seatAnchor;
        [SerializeField] private Light _phoneTorchLight;

        [Header("Optional Rigged Character Heads (assign when character models are added)")]
        [SerializeField] private Transform _driverHead;
        [SerializeField] private Transform _chinuHead;
        [SerializeField] private Transform _boyTaiHead;
        [SerializeField] private Transform _boyDidiHead;

        [Header("Car Lights & Road Motion (optional)")]
        [SerializeField] private List<Light> _carHeadlights = new List<Light>();
        [SerializeField] private List<Transform> _roadsideProps = new List<Transform>(); // Trees/milestones that scroll past windows
        [SerializeField] private float _propWrapZ = 45f;

        [Header("Seated Camera Feel (Tanvi's seat)")]
        [SerializeField] private Vector3 _seatLocalOffsetFromCar = new Vector3(-0.62f, 1.15f, -0.25f);
        [SerializeField] private float _yawMin = -85f;
        [SerializeField] private float _yawMax = 135f;
        [SerializeField] private float _pitchMin = -42f;
        [SerializeField] private float _pitchMax = 42f;
        [SerializeField] private float _mouseSensitivity = 2.2f;

        [Header("Story Start")]
        [SerializeField] private bool _autoStart = true;
        [SerializeField] private float _currentPhaseDuration = 22f;

        [Header("Optional Temporary Primitive Cabin (off by default — use ONLY before car model is imported)")]
        [SerializeField] private bool _buildStagingCabinForPreview = false;
        [SerializeField] private bool _spawnPrimitiveCast = true;

        // External solo-character possession flags (owned by MultiCharacterDirector).
        public bool ExternalCameraControl { get; set; }
        public bool PauseStoryTimeline { get; set; }
        public bool PauseRoadScroll { get; set; }
        public Transform CarRootTransform => _carRoot;

        public void SetSeatAnchor(Transform seatAnchor)
        {
            if (seatAnchor != null) _seatAnchor = seatAnchor;
        }

        public void JumpToPhase(StoryPhase next)
        {
            EnterPhase(next);
        }

        private BatteryManager _battery;
        private ClueEvidenceSystem _evidence;
        private StoryPhase _phase = StoryPhase.ShortcutAndRules;
        private float _phaseTime;
        private float _yaw;
        private float _pitch;
        private bool _phoneTorchOn;
        private bool _handbrakePulled;
        private bool _driverExposed;
        private bool _finalCallMade;
        private bool _phaseEventsDone;
        private bool _uiReady;
        private GUIStyle _subtitleStyle;
        private GUIStyle _speakerStyle;
        private GUIStyle _promptStyle;
        private GUIStyle _batteryStyle;
        private GUIStyle _endingTitleStyle;
        private GUIStyle _endingSubStyle;
        private Texture2D _blackTex;

        private readonly List<string> _subSpeaker = new List<string>();
        private readonly List<string> _subText = new List<string>();
        private float _subTimer;

        // For timed head-turn scare in the climax
        private float _driverHeadTurnTimer = -1f;
        private Quaternion _driverOriginalRot;

        public StoryPhase Phase => _phase;
        public float PhaseTime => _phaseTime;
        public bool TorchOn => _phoneTorchOn;

        private bool _realBoyOnLeft;

        private struct InteractionPoint
        {
            public string id;
            public string label;
            public Vector3 carLocalPos;
            public bool enabled;
        }

        private void Start()
        {
            if (_playerCamera == null) _playerCamera = Camera.main;
            if (_playerCamera == null)
            {
                GameObject camGo = new GameObject("Tanvi Camera");
                camGo.tag = "MainCamera";
                _playerCamera = camGo.AddComponent<Camera>();
                camGo.AddComponent<AudioListener>();
            }
            if (_playerCamera.GetComponent<HDAdditionalCameraData>() == null)
            {
                _playerCamera.gameObject.AddComponent<HDAdditionalCameraData>();
            }

            _battery = GetComponent<BatteryManager>();
            if (_battery == null) _battery = gameObject.AddComponent<BatteryManager>();
            _evidence = GetComponent<ClueEvidenceSystem>();
            if (_evidence == null) _evidence = gameObject.AddComponent<ClueEvidenceSystem>();

            EnsureSeatAnchor();
            EnsureTorchLight();

            if (_buildStagingCabinForPreview)
            {
                BuildPreviewCabin();
            }

            _realBoyOnLeft = UnityEngine.Random.value < 0.5f;
            if (_spawnPrimitiveCast)
            {
                CabinCast cast = gameObject.AddComponent<CabinCast>();
                cast.Build(this, _playerCamera, _carRoot != null ? _carRoot : transform, _realBoyOnLeft);
                if (_driverHead == null) _driverHead = cast.DriverHead;
            }

            if (_autoStart)
            {
                EnterPhase(StoryPhase.ShortcutAndRules);
            }
        }

        private void EnsureSeatAnchor()
        {
            if (_seatAnchor != null) return;

            GameObject seatGo = new GameObject("Tanvi Seat Anchor");
            seatGo.transform.SetParent(transform, false);
            _seatAnchor = seatGo.transform;

            Vector3 basePos = _carRoot != null ? _carRoot.TransformPoint(_seatLocalOffsetFromCar) : _seatLocalOffsetFromCar;
            Quaternion baseRot = _carRoot != null ? _carRoot.rotation : Quaternion.identity;
            _seatAnchor.SetPositionAndRotation(basePos, baseRot);
        }

        private void EnsureTorchLight()
        {
            if (_phoneTorchLight != null) return;

            GameObject lightGo = new GameObject("Phone Torch Light");
            lightGo.transform.SetParent(_playerCamera.transform, false);
            lightGo.transform.localPosition = Vector3.zero;
            lightGo.transform.localRotation = Quaternion.identity;
            Light l = lightGo.AddComponent<Light>();
            l.type = LightType.Spot;
            l.range = 14f;
            l.spotAngle = 48f;
            l.innerSpotAngle = 28f;
            l.intensity = 900f;
            l.color = new Color(1f, 0.97f, 0.88f);
            l.shadows = LightShadows.Soft;
            lightGo.AddComponent<HDAdditionalLightData>();
            _phoneTorchLight = l;
            _phoneTorchLight.enabled = false;
        }

        private void Update()
        {
            if (!ExternalCameraControl) HandleInput();

            if (_phase != StoryPhase.Ended)
            {
                if (!PauseStoryTimeline)
                {
                    _phaseTime += Time.deltaTime;
                    UpdatePhaseTimeline();
                }
                ScrollRoadsideProps();
            }

            UpdateDriverHeadTurn();
            UpdateSubtitles();
        }

        private void HandleInput()
        {
            Keyboard keyboard = Keyboard.current;
            Mouse mouse = keyboard != null ? Mouse.current : null;

            if (mouse != null && Cursor.lockState != CursorLockMode.Locked)
            {
                // Click inside game view to capture mouse for seated look
                if (mouse.leftButton.wasPressedThisFrame && !IsPointerOverLeftBottomPromptOnly())
                {
                    Cursor.lockState = CursorLockMode.Locked;
                    Cursor.visible = false;
                }
            }

            if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame)
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }

            if (mouse != null && Cursor.lockState == CursorLockMode.Locked && _phase != StoryPhase.Ended)
            {
                Vector2 delta = mouse.delta.ReadValue() * _mouseSensitivity * 0.05f;
                _yaw = Mathf.Clamp(_yaw + delta.x, _yawMin, _yawMax);
                _pitch = Mathf.Clamp(_pitch - delta.y, _pitchMin, _pitchMax);
            }

            if (keyboard != null && keyboard.fKey.wasPressedThisFrame && _phase != StoryPhase.Ended)
            {
                _phoneTorchOn = !_phoneTorchOn && !_battery.IsPhoneDead;
                if (_battery.IsPhoneDead) _phoneTorchOn = false;
                _battery.SetTorchActive(_phoneTorchOn);
                if (_phoneTorchLight != null) _phoneTorchLight.enabled = _phoneTorchOn;
            }

            if (keyboard != null && keyboard.rKey.wasPressedThisFrame && _phase == StoryPhase.Ended)
            {
                UnityEngine.SceneManagement.SceneManager.LoadScene(
                    UnityEngine.SceneManagement.SceneManager.GetActiveScene().buildIndex);
            }

            if (_phase != StoryPhase.Ended)
            {
                ApplyCameraTransform();

                InteractionPoint point;
                if (keyboard != null && keyboard.eKey.wasPressedThisFrame && TryGetFocusedInteraction(out point))
                {
                    HandleInteraction(point.id);
                }
            }
        }

        private bool IsPointerOverLeftBottomPromptOnly()
        {
            return false;
        }

        private void ApplyCameraTransform()
        {
            if (ExternalCameraControl || _playerCamera == null) return;
            Transform camT = _playerCamera.transform;
            camT.position = _seatAnchor.position;
            Quaternion yawRot = Quaternion.AngleAxis(_yaw, Vector3.up);
            Quaternion pitchRot = Quaternion.AngleAxis(_pitch, Vector3.right);
            camT.rotation = _seatAnchor.rotation * yawRot * pitchRot;
        }

        private void LateUpdate()
        {
            if (_phase != StoryPhase.Ended) ApplyCameraTransform();
        }

        // ---------------- INTERACTION ZONES ----------------

        private List<InteractionPoint> GetActiveZones()
        {
            List<InteractionPoint> list = new List<InteractionPoint>();

            switch (_phase)
            {
                case StoryPhase.AlmostHomeDark:
                    list.Add(new InteractionPoint { id = "thepla", label = "Offer Baba a thepla with chilli pickle", carLocalPos = new Vector3(-0.25f, 0.95f, 0.15f), enabled = true });
                    list.Add(new InteractionPoint { id = "chinu_check", label = "Check why Chinu isn't kicking in his sleep", carLocalPos = new Vector3(0f, 1.05f, -0.72f), enabled = true });
                    break;

                case StoryPhase.RunningBabaClimax:
                    list.Add(new InteractionPoint { id = "handbrake", label = _driverExposed ? "PULL THE HANDBRAKE!" : "Pull the handbrake", carLocalPos = new Vector3(-0.05f, 0.72f, 0.35f), enabled = true });
                    list.Add(new InteractionPoint { id = "door_handle", label = "Open the door for the man outside", carLocalPos = new Vector3(-1.05f, 0.9f, -0.25f), enabled = true });
                    if (!_driverExposed)
                    {
                        list.Add(new InteractionPoint { id = "shout_trap", label = "Shout: 'Baba! Chinu's not breathing!'", carLocalPos = new Vector3(-0.49f, 1.25f, 0.2f), enabled = true });
                    }
                    break;

                case StoryPhase.PostHandbrake:
                    list.Add(new InteractionPoint { id = "pull_baba_in", label = "Drag real Baba into the car — GO!", carLocalPos = new Vector3(-1.05f, 0.95f, -0.25f), enabled = true });
                    break;

                case StoryPhase.PhoneCall:
                    if (!_finalCallMade)
                    {
                        list.Add(new InteractionPoint { id = "answer_phone", label = "Answer the phone on the seat", carLocalPos = new Vector3(-0.35f, 0.95f, -0.1f), enabled = true });
                    }
                    break;

                case StoryPhase.AfterTheCall:
                    list.Add(new InteractionPoint { id = "stay_home", label = "Hold the boy on your shoulder — it's morning, we're home", carLocalPos = new Vector3(-0.1f, 1.0f, -0.3f), enabled = true });
                    list.Add(new InteractionPoint { id = "take_keys", label = "Grab Aaji and the car keys — go back for Chinu!", carLocalPos = new Vector3(-0.9f, 0.9f, 0.2f), enabled = true });
                    break;

                case StoryPhase.FinalLevelTree:
                    float realX = _realBoyOnLeft ? -1.1f : 0.4f;
                    float otherX = _realBoyOnLeft ? 0.4f : -1.1f;
                    list.Add(new InteractionPoint { id = "pick_tai", label = "Take this boy's hand and run", carLocalPos = new Vector3(realX, 1.25f, 2f), enabled = true });
                    list.Add(new InteractionPoint { id = "pick_didi", label = "Take this boy's hand and run", carLocalPos = new Vector3(otherX, 1.25f, 2f), enabled = true });
                    break;
            }

            return list;
        }

        private bool TryGetFocusedInteraction(out InteractionPoint focused)
        {
            focused = new InteractionPoint();
            Camera cam = _playerCamera;
            if (cam == null) return false;

            List<InteractionPoint> zones = GetActiveZones();
            float bestAngle = 13f; // ~13 degree cone around crosshair
            bool found = false;

            for (int i = 0; i < zones.Count; i++)
            {
                Vector3 worldPos = CarLocalToWorld(zones[i].carLocalPos);
                Vector3 dir = worldPos - cam.transform.position;
                float dist = dir.magnitude;
                if (dist > 3.2f) continue;
                float angle = Vector3.Angle(cam.transform.forward, dir);
                if (angle < bestAngle)
                {
                    bestAngle = angle;
                    focused = zones[i];
                    found = true;
                }
            }
            return found;
        }

        private Vector3 CarLocalToWorld(Vector3 carLocal)
        {
            if (_carRoot != null) return _carRoot.TransformPoint(carLocal);
            return _seatAnchor.position + _seatAnchor.rotation * new Vector3(carLocal.x, carLocal.y - 1.15f, carLocal.z);
        }

        private void HandleInteraction(string id)
        {
            switch (id)
            {
                case "thepla":
                    if (!_evidence.HasClue(ClueType.ChilliPaperEaten))
                    {
                        _evidence.RecordClue(ClueType.ChilliPaperEaten);
                        QueueSub("Aai", "Prakash... eat, it'll calm you.");
                        QueueSub("Narrator", "Baba — who hasn't touched chilli for six years for his ulcer — eats it whole. Then the green chilli. Then, very slowly, the paper underneath. Aai turns her face to the window. Her shoulders shake.");
                    }
                    break;

                case "chinu_check":
                    if (!_evidence.HasClue(ClueType.KickingMissing))
                    {
                        _evidence.RecordClue(ClueType.KickingMissing);
                        QueueSub("Tanvi", "He's never slept still in his life... Why are his legs so straight?");
                    }
                    break;

                case "shout_trap":
                    QueueSub("Tanvi", "BABA! CHINU'S NOT BREATHING!");
                    _driverHeadTurnTimer = 0f;
                    _driverOriginalRot = _driverHead != null ? _driverHead.localRotation : Quaternion.identity;
                    StartCoroutine(ExposeDriverRoutine());
                    break;

                case "handbrake":
                    TriggerHandbrake();
                    break;

                case "door_handle":
                    QueueSub("Aaji", "OPEN FOR THE WRONG ONE AND WE ALL GO—");
                    TriggerEnding("FOUR", "You opened the door for the wrong one.", "The lock clicks. A hundred wet wings fill the car. Later, in the mirror, there are four shadows on the seats — and five on the road outside, where you run barefoot with a bleeding palm.");
                    break;

                case "pull_baba_in":
                    EnterPhase(StoryPhase.MorningHome);
                    break;

                case "answer_phone":
                    if (!_finalCallMade)
                    {
                        if (_battery != null && _battery.TryMakeFinalCall())
                        {
                            _finalCallMade = true;
                            _phoneTorchOn = false;
                            if (_phoneTorchLight != null) _phoneTorchLight.enabled = false;
                            _battery.SetTorchActive(false);
                            StartCoroutine(PlayChinuCallRoutine());
                        }
                        else
                        {
                            QueueSub("Tanvi", "Come on... connect—");
                            TriggerEnding("SILENCE", "The phone died before the call connected.", "0%. You never hear his voice. Downstairs Aai feeds modak to a sleeping boy, and late at night your dead phone lights up by itself — one missed call from 12:40 a.m.");
                        }
                    }
                    break;

                case "stay_home":
                    TriggerEnding("ONE", "Canon Ending — 'Who was that, Didi?'", "You lock your arms around him. 'Nothing. Go back to sleep, Chinu.' Across the marigolds, Aaji's prayer beads stop. Outside, three days later, searchers find one set of small footprints going round and round the jackfruit tree — still going.");
                    break;

                case "take_keys":
                    EnterPhase(StoryPhase.FinalLevelTree);
                    _yaw = 0f;
                    _pitch = 0f;
                    ApplyCameraTransform();
                    break;

                case "pick_tai":
                    // Real Chinu calls her Tai and met her eyes during torch check.
                    if (_evidence.HasClue(ClueType.MouthNotEyes) ||
                        (_evidence.HasClue(ClueType.ChilliPaperEaten) && _evidence.HasClue(ClueType.KickingMissing)))
                    {
                        TriggerEnding("WAPIS CHALO", "True Ending — All Five Came Home.", "You drag the muddy boy backwards out of the circle. One frog croaks — then a hundred. Dawn breaks over the ghats. Chinu kicks your shin under the table and says, 'Tai, phone de na.' All five of you. Home.");
                    }
                    else
                    {
                        TriggerEnding("FIVE SETS OF FEET", "Replacement Ending — Not Enough Proof.", "You grabbed on instinct, not certainty. At the threshold five sets of feet cross into the house, and nobody hears the fifth door open.");
                    }
                    break;

                case "pick_didi":
                    TriggerEnding("FIVE SETS OF FEET", "Replacement Ending — Wrong Boy", "His hand slips into yours — cool, dry, gentle. Behind you, a boy's voice screams 'TAI!' until the trees swallow it. In the family photo tonight, everyone looks at your mouth instead of the lens.");
                    break;
            }
        }

        private System.Collections.IEnumerator ExposeDriverRoutine()
        {
            yield return new WaitForSeconds(1.1f);
            QueueSub("Fake Baba", "\"He's fine, bala. He's one of us.\"");
            yield return new WaitForSeconds(1.4f);
            _driverHeadTurnTimer = 0f; // Start neck rotation timer
            if (_driverHead == null) { /* null-safe: narration carries the horror */ }
            _driverExposed = true;
            if (!_evidence.HasClue(ClueType.MouthNotEyes)) _evidence.RecordClue(ClueType.MouthNotEyes);
            QueueSub("Narrator", "His shoulders stay facing the road. His head turns past his shoulder, chin against the seat — and his eyes roll to your mouth, your ear, your neck. NEVER your eyes. Look at the handbrake and press E!");
            // Re-set timer sentinel so UpdateDriverHeadTurn animates
            _driverHeadTurnTimer = 0.01f;
        }

        private void UpdateDriverHeadTurn()
        {
            if (!_driverExposed || _driverHead == null || _phase != StoryPhase.RunningBabaClimax) return;
            Quaternion target = _driverOriginalRot * Quaternion.Euler(0f, 178f, 0f); // Twisted neck side-turn
            _driverHead.localRotation = Quaternion.Slerp(_driverHead.localRotation, target, Time.deltaTime * 2.5f);
        }

        private void TriggerHandbrake()
        {
            if (_handbrakePulled) return;
            _handbrakePulled = true;
            SetHeadlights(true);
            EnterPhase(StoryPhase.PostHandbrake);
        }

        // ---------------- TIMELINE ----------------

        private void EnterPhase(StoryPhase next)
        {
            _phase = next;
            _phaseTime = 0f;
            _phaseEventsDone = false;

            switch (next)
            {
                case StoryPhase.ShortcutAndRules:
                    QueueSub("Aaji", "Late hoga... Wapis chalo. Your father never took this road at night.");
                    QueueSub("Baba", "We'll reach by three, Aai. My phone says it saves forty minutes.");
                    break;
                case StoryPhase.FrogsAndRabbit:
                    QueueSub("Aaji", "Listen, Tanvi. One — it can take any face. Two — it can take any voice. Three — it CANNOT look into your eyes. It looks at your mouth, your neck, your ear. Never your eyes.");
                    _frozTimer = 0f;
                    break;
                case StoryPhase.MilestoneLoop:
                    QueueSub("Baba", "Devgaon 6 km! See, Aai? Ten minutes and we're home.");
                    QueueSub("Narrator", "Ten minutes later: Devgaon 6 km. Ten more: Devgaon 6 km — with a small wet handprint on the stone. On the map, the blue dot moves in a perfect circle.");
                    break;
                case StoryPhase.FirstStop:
                    QueueSub("Chinu", "Aai, I have to do susu — I can't hold it!");
                    QueueSub("Narrator", "He hops down with Aai's phone torch. The little white light bobs behind a jackfruit tree... then the OTHER door opens. Chinu climbs in, wet and cold. 'Goodnight, Didi,' he whispers. Didi. Behind the tree, his torch light is still burning.");
                    if (_evidence != null) _evidence.RecordClue(ClueType.ChinuSaysDidiSlip);
                    break;
                case StoryPhase.LanternFour:
                    QueueSub("Lantern Woman", "Four. ... Four.");
                    QueueSub("Baba", "We're five, Aaji. Look — five!");
                    QueueSub("Aaji", "Count your family, Tanvi. Never trust his number.");
                    if (_evidence != null) _evidence.RecordClue(ClueType.LanternLadyCountsFour);
                    break;
                case StoryPhase.OtherCar:
                    QueueSub("Narrator", "Headlights ahead. Another white hatchback — same dent on the left door, same number plate. The driver is Baba. The girl in the back window presses her palm to the glass and mouths one word: COUNT.");
                    if (_evidence != null) _evidence.RecordClue(ClueType.IdenticalOtherCar);
                    break;
                case StoryPhase.PunctureThud:
                    QueueSub("Baba", "Puncture. Don't get down. Both of you — don't get down.");
                    QueueSub("Narrator", "He takes the torch out. Ten seconds later the driver's door opens. 'Almost home,' he says. The tyre is perfectly round. He does NOT switch on the headlights. [Press F for phone torch — watch battery]");
                    SetHeadlights(false);
                    if (_evidence != null) _evidence.RecordClue(ClueType.TyreInstantlyFixed);
                    break;
                case StoryPhase.AlmostHomeDark:
                    QueueSub("Aai", "Lights, Prakash. Look at me when I'm talking to you.");
                    QueueSub("Fake Baba", "\"I'm driving.\" Look around the car with your mouse. Look at the thepla box or Chinu and press E to check habits. Find proof before you act.");
                    break;
                case StoryPhase.RunningBabaClimax:
                    QueueSub("Real Baba (Outside)", "TANVI! Open the door! That's NOT ME!");
                    QueueSub("Fake Baba", "Don't look, bala. It's the chakwa. Your Aaji told you — any face, any voice.");
                    QueueSub("Tanvi (Thought)", "Rule three... a real father cannot stop himself. Or pull the handbrake before it's too late. Opening the door for him right now could kill us all.");
                    break;
                case StoryPhase.PostHandbrake:
                    QueueSub("Narrator", "The car screams and spins. You kicked the door open and grabbed the running man by his torn collar. The driver's seat is EMPTY, soaking wet, smelling of pond water.");
                    break;
                case StoryPhase.MorningHome:
                    QueueSub("Narrator", "One frog croaks... then a hundred. Devgaon 1 km. Marigold garlands, hot modak, Aaji before Ganpati. Baba sits with his feet in warm water — and Chinu is still asleep on your shoulder. He hasn't kicked you once.");
                    break;
                case StoryPhase.PhoneCall:
                    QueueSub("Tanvi (Thought)", "A phone is buzzing on the seat — screen says 'Aai'. Across the room, Aai's phone is in her own pocket. Look at the buzzing phone and press E to answer — IF you saved at least 1% battery.");
                    break;
                case StoryPhase.FinalLevelTree:
                    QueueSub("Aaji", "It is still night on that road, balka. Both boys have his face. Remember: look at their eyes with your torch (F) — and only bring ONE of them back.");
                    QueueSub("Boy", "Tai! Tai, you came!");
                    QueueSub("Other Boy", "Tai! Don't leave me, Tai!");
                    break;
            }
        }

        private float _frozTimer = -1f;

        private void UpdatePhaseTimeline()
        {
            switch (_phase)
            {
                case StoryPhase.ShortcutAndRules:
                    if (_phaseTime > 14f) EnterPhase(StoryPhase.FrogsAndRabbit);
                    break;
                case StoryPhase.FrogsAndRabbit:
                    // Frogs stop all at once at 6s -> rabbit scare
                    if (_phaseTime > 6f && !_phaseEventsDone)
                    {
                        _phaseEventsDone = true;
                        QueueSub("Narrator", "Every frog stops croaking at the exact same instant. Silence hits your ears like water.");
                    }
                    if (_phaseTime > 10f && _phaseTime < 10.2f) SetHeadlights(false);
                    if (_phaseTime > 12.5f && _phaseTime < 12.7f)
                    {
                        SetHeadlights(true);
                        QueueSub("Tanvi", "In the mud... paw marks turning into bare human footprints. Going around us.");
                    }
                    if (_phaseTime > 16f) EnterPhase(StoryPhase.MilestoneLoop);
                    break;
                case StoryPhase.MilestoneLoop:
                    if (_phaseTime > 20f) EnterPhase(StoryPhase.FirstStop);
                    break;
                case StoryPhase.FirstStop:
                    if (_phaseTime > 24f) EnterPhase(StoryPhase.LanternFour);
                    break;
                case StoryPhase.LanternFour:
                    if (_phaseTime > 16f) EnterPhase(StoryPhase.OtherCar);
                    break;
                case StoryPhase.OtherCar:
                    if (_phaseTime > 18f) EnterPhase(StoryPhase.PunctureThud);
                    break;
                case StoryPhase.PunctureThud:
                    if (_phaseTime > 16f) EnterPhase(StoryPhase.AlmostHomeDark);
                    break;
                case StoryPhase.AlmostHomeDark:
                    if (_phaseTime > 40f) EnterPhase(StoryPhase.RunningBabaClimax);
                    break;
                case StoryPhase.RunningBabaClimax:
                    // Tension timer — fake driver grows restless, but never auto-kills without player action for 60s grace.
                    if (_phaseTime > 35f && !_phaseEventsDone)
                    {
                        _phaseEventsDone = true;
                        QueueSub("Fake Baba", "\"We have to keep moving, bala. Let me just drive to the highway. Sit back.\" His foot presses the accelerator.");
                    }
                    if (_phaseTime > 75f)
                    {
                        TriggerEnding("FOUR", "Too Late — The Car Never Stopped", "You waited too long. He drove straight through the milestone loop until the road belonged to him.");
                    }
                    break;
                case StoryPhase.PostHandbrake:
                    // Also allow player E prompt pull_baba_in; auto-advance after 25s so story never stalls.
                    if (_phaseTime > 25f) EnterPhase(StoryPhase.MorningHome);
                    break;
                case StoryPhase.MorningHome:
                    if (_phaseTime > 28f) EnterPhase(StoryPhase.PhoneCall);
                    break;
            }
        }

        private System.Collections.IEnumerator PlayChinuCallRoutine()
        {
            QueueSub("Chinu (Phone)", "Tai? ...Tai, I came back and the car was gone. Why is it still night, Tai? My torch is getting dim...");
            yield return new WaitForSeconds(5.5f);
            QueueSub("Tanvi", "Chinu, stay there! Stay EXACTLY where you are!");
            yield return new WaitForSeconds(3f);
            QueueSub("Chinu (Phone)", "There's an Aaji here with a lantern. She says I'm—");
            yield return new WaitForSeconds(3.5f);
            _battery.SpendInstant(100f); // Phone drains/dies after call just like the script
            QueueSub("Narrator", "The phone dies in your palm. On your shoulder, the boy opens his eyes and looks at your mouth, your ear — never your eyes. 'Who was that, Didi?'");
            yield return new WaitForSeconds(5.5f);

            EnterPhase(StoryPhase.AfterTheCall);
        }

        private void TriggerEnding(string title, string subtitle, string body)
        {
            _phase = StoryPhase.Ended;
            _endingTitleText = title;
            _endingSubText = subtitle;
            _endingBodyText = body;
            _phoneTorchOn = false;
            if (_phoneTorchLight != null) _phoneTorchLight.enabled = false;
            _battery.SetTorchActive(false);
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            _subSpeaker.Clear();
            _subText.Clear();
        }

        private string _endingTitleText = string.Empty;
        private string _endingSubText = string.Empty;
        private string _endingBodyText = string.Empty;

        // ---------------- WORLD HELPERS ----------------

        private void SetHeadlights(bool on)
        {
            // NightCarAtmosphere creates the headlights at runtime, so pick them up here.
            if (_carHeadlights.Count == 0)
            {
                foreach (string lightName in new[] { "Car Headlight -1", "Car Headlight 1" })
                {
                    GameObject go = GameObject.Find(lightName);
                    if (go != null) _carHeadlights.Add(go.GetComponent<Light>());
                }
            }

            for (int i = 0; i < _carHeadlights.Count; i++)
            {
                if (_carHeadlights[i] != null) _carHeadlights[i].enabled = on;
            }
        }

        private void ScrollRoadsideProps()
        {
            if (PauseRoadScroll) return;
            // Moving the world past a stationary car keeps camera stable and cheap on GPU
            if (_phase == StoryPhase.RunningBabaClimax || _phase == StoryPhase.PostHandbrake) return;
            float speed = 16f * Time.deltaTime;
            for (int i = 0; i < _roadsideProps.Count; i++)
            {
                Transform p = _roadsideProps[i];
                if (p == null) continue;
                p.position += Vector3.back * speed;
                if (p.position.z < -_propWrapZ)
                {
                    p.position += Vector3.forward * (_propWrapZ * 2f);
                }
            }
        }

        private void QueueSub(string speaker, string text)
        {
            _subSpeaker.Add(speaker);
            _subText.Add(text);
        }

        private void UpdateSubtitles()
        {
            if (_subText.Count == 0) return;
            _subTimer += Time.deltaTime;
            // Approx 13 chars per second reading speed, min 4s
            float duration = Mathf.Max(4.2f, _subText[0].Length / 12.5f);
            if (_subTimer >= duration)
            {
                _subTimer = 0f;
                _subSpeaker.RemoveAt(0);
                _subText.RemoveAt(0);
            }
        }

        // ---------------- PREVIEW CABIN (OPTIONAL ONLY) ----------------

        private void BuildPreviewCabin()
        {
            GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.name = "PreviewFloor";
            floor.transform.position = new Vector3(0f, 0.25f, 0f);
            floor.transform.localScale = new Vector3(1.9f, 0.1f, 4.2f);
        }

        // ---------------- CLEAN DIEGEETIC HUD (SUBTITLES ONLY — NO MENUS) ----------------

        private void InitUI()
        {
            if (_uiReady) return;
            _uiReady = true;
            _blackTex = new Texture2D(1, 1);
            _blackTex.SetPixel(0, 0, new Color(0, 0, 0, 0.72f));
            _blackTex.Apply();

            _speakerStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 18, fontStyle = FontStyle.Bold,
                alignment = TextAnchor.LowerCenter,
                normal = { textColor = new Color(0.96f, 0.76f, 0.42f) }
            };
            _subtitleStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 20, wordWrap = true,
                alignment = TextAnchor.UpperCenter,
                normal = { textColor = Color.white }
            };
            _promptStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 17, fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = new Color(0.85f, 0.96f, 0.88f) }
            };
            _batteryStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 16, fontStyle = FontStyle.Bold,
                normal = { textColor = _battery != null && _battery.CurrentBattery < 3f ? new Color(1f, 0.45f, 0.4f) : new Color(0.7f, 0.95f, 0.75f) }
            };
            _endingTitleStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 48, fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = new Color(0.96f, 0.89f, 0.78f) }
            };
            _endingSubStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 21, fontStyle = FontStyle.Italic,
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = new Color(0.85f, 0.7f, 0.5f) }
            };
        }

        private void OnGUI()
        {
            InitUI();

            // Minimal phone battery indicator (diegetic HUD corner text, no panels)
            if (_battery != null)
            {
                GUI.Label(new Rect(24, 18, 700, 30), $"PHONE BATTERY   {_battery.CurrentBattery:0.0}%     [F] Torch   [Click] Look", _batteryStyle);
            }

            if (_phase == StoryPhase.Ended)
            {
                GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), _blackTex);
                float w = Mathf.Min(1000f, Screen.width - 120f);
                float x = (Screen.width - w) * 0.5f;
                GUI.Label(new Rect(x, Screen.height * 0.22f, w, 80f), _endingTitleText, _endingTitleStyle);
                GUI.Label(new Rect(x, Screen.height * 0.22f + 82f, w, 50f), _endingSubText, _endingSubStyle);
                GUIStyle body = new GUIStyle(_subtitleStyle) { fontSize = 22, alignment = TextAnchor.UpperCenter };
                GUI.Label(new Rect(x + 60f, Screen.height * 0.22f + 170f, w - 120f, 220f), _endingBodyText, body);
                GUI.Label(new Rect(x, Screen.height - 110f, w, 40f), "[ Press R to play again ]", _promptStyle);
                return;
            }

            // Tiny center crosshair dot
            GUI.Label(new Rect(Screen.width * 0.5f - 6f, Screen.height * 0.5f - 12f, 20f, 20f), "•", _promptStyle);

            // Contextual interaction prompt (only when looking at a physical object)
            InteractionPoint focused;
            if (TryGetFocusedInteraction(out focused))
            {
                GUI.Label(new Rect(Screen.width * 0.5f - 360f, Screen.height * 0.5f + 24f, 720f, 34f), $"[E]  {focused.label}", _promptStyle);
            }

            // Subtitles at bottom
            if (_subText.Count > 0)
            {
                float w = Mathf.Min(1150f, Screen.width - 160f);
                float x = (Screen.width - w) * 0.5f;
                float y = Screen.height - 165f;
                GUI.DrawTexture(new Rect(x - 20f, y - 12f, w + 40f, 132f), _blackTex);
                GUI.Label(new Rect(x, y, w, 30f), _subSpeaker[0], _speakerStyle);
                GUI.Label(new Rect(x, y + 34f, w, 90f), _subText[0], _subtitleStyle);
            }
        }
    }
}
