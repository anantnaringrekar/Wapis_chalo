using System.Collections.Generic;
using UnityEngine;

namespace WapisChalo.Core
{
    /// <summary>
    /// Stand-in passengers, boys for the final level, and generated sound.
    /// Added automatically by CarHorrorSceneController. Swap the primitives for real models later.
    /// </summary>
    public sealed class CabinCast : MonoBehaviour
    {
        private CarHorrorSceneController _story;
        private Camera _cam;
        private NightCarAtmosphere _atmosphere;
        private GameObject _driver, _aai, _aaji, _chinu, _runner, _phone, _boyLeft, _boyRight;
        private readonly List<Transform> _leftPupils = new List<Transform>();
        private readonly List<Transform> _rightPupils = new List<Transform>();
        private AudioSource _engine, _frogs, _thud;
        private float _thapTimer;
        private bool _realBoyOnLeft;

        public Transform DriverHead { get; private set; }

        public void Build(CarHorrorSceneController story, Camera cam, Transform car, bool realBoyOnLeft)
        {
            _story = story;
            _cam = cam;
            _realBoyOnLeft = realBoyOnLeft;
            _atmosphere = FindAnyObjectByType<NightCarAtmosphere>();

            // This car model is left-hand drive: the wheel is at x = -0.49.
            Transform head;
            _driver = Person("Baba", car, new Vector3(-0.49f, 1.25f, 0.2f), new Color(0.6f, 0.55f, 0.4f), 1f, out head, null);
            DriverHead = head;
            _aai = Person("Aai", car, new Vector3(0.49f, 1.22f, 0.2f), new Color(0.4f, 0.07f, 0.1f), 1f, out head, null);
            _aaji = Person("Aaji", car, new Vector3(0.5f, 1.18f, -0.75f), new Color(0.75f, 0.73f, 0.68f), 0.95f, out head, null);
            _chinu = Person("Chinu", car, new Vector3(0f, 1.05f, -0.72f), new Color(0.1f, 0.2f, 0.45f), 0.75f, out head, null);
            _runner = Person("Man Outside", car, new Vector3(-1.4f, 1.25f, -0.55f), new Color(0.6f, 0.55f, 0.4f), 1f, out head, null);
            _runner.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
            _boyLeft = Person("Boy Left", car, new Vector3(-1.1f, 1.25f, 2f), new Color(0.1f, 0.2f, 0.45f), 0.9f, out head, _leftPupils);
            _boyRight = Person("Boy Right", car, new Vector3(0.4f, 1.25f, 2f), new Color(0.1f, 0.2f, 0.45f), 0.9f, out head, _rightPupils);
            _boyLeft.transform.localRotation = _boyRight.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);

            _phone = Part(PrimitiveType.Cube, "Phone", car, new Vector3(-0.35f, 0.95f, -0.1f), new Vector3(0.08f, 0.02f, 0.15f), new Color(0.3f, 0.6f, 0.9f));

            if (FindAnyObjectByType<AudioListener>() == null) _cam.gameObject.AddComponent<AudioListener>();
            _engine = Source("Engine", MakeEngine(), true, 0.25f);
            _frogs = Source("Frogs", MakeFrogs(), true, 0.3f);
            _thud = Source("Thap", MakeThap(), false, 0.9f);
        }

        private static GameObject Part(PrimitiveType type, string name, Transform parent, Vector3 pos, Vector3 scale, Color color)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            Material m = new Material(Shader.Find("HDRP/Lit"));
            m.SetColor("_BaseColor", color);
            m.SetFloat("_Smoothness", 0.15f);
            go.GetComponent<Renderer>().material = m;
            return go;
        }

        // pos is the head position. The figure faces its own +Z.
        private static GameObject Person(string name, Transform car, Vector3 pos, Color shirt, float size, out Transform head, List<Transform> pupils)
        {
            GameObject root = new GameObject(name);
            root.transform.SetParent(car, false);
            root.transform.localPosition = pos;
            root.transform.localScale = Vector3.one * size;

            Part(PrimitiveType.Capsule, "Body", root.transform, new Vector3(0f, -0.4f, 0f), new Vector3(0.34f, 0.27f, 0.24f), shirt);

            GameObject neck = new GameObject("Head");
            neck.transform.SetParent(root.transform, false);
            head = neck.transform;
            Color skin = new Color(0.45f, 0.27f, 0.17f);
            Part(PrimitiveType.Sphere, "Skull", head, Vector3.zero, new Vector3(0.22f, 0.25f, 0.22f), skin);
            Part(PrimitiveType.Sphere, "Hair", head, new Vector3(0f, 0.06f, -0.02f), new Vector3(0.23f, 0.17f, 0.23f), new Color(0.02f, 0.015f, 0.01f));

            for (int side = -1; side <= 1; side += 2)
            {
                Part(PrimitiveType.Sphere, "Eye", head, new Vector3(side * 0.045f, 0.01f, 0.1f), Vector3.one * 0.04f, new Color(0.8f, 0.8f, 0.75f));
                GameObject pupil = Part(PrimitiveType.Sphere, "Pupil", head, new Vector3(side * 0.045f, 0.01f, 0.122f), Vector3.one * 0.017f, Color.black);
                if (pupils != null) pupils.Add(pupil.transform);
            }
            return root;
        }

        private void Update()
        {
            if (_story == null) return;
            CarHorrorSceneController.StoryPhase phase = _story.Phase;
            float t = _story.PhaseTime;
            bool finalLevel = phase == CarHorrorSceneController.StoryPhase.FinalLevelTree;
            bool climax = phase == CarHorrorSceneController.StoryPhase.RunningBabaClimax;
            bool afterStop = phase >= CarHorrorSceneController.StoryPhase.PostHandbrake;
            bool morning = phase >= CarHorrorSceneController.StoryPhase.MorningHome;
            bool ended = phase == CarHorrorSceneController.StoryPhase.Ended;

            if (!ended)
            {
                // The driver's seat is empty right after the handbrake.
                _driver.SetActive(!finalLevel && phase != CarHorrorSceneController.StoryPhase.PostHandbrake);
                if (morning) DriverHead.localRotation = Quaternion.identity;
                _aai.SetActive(!finalLevel);
                _aaji.SetActive(true);
                _chinu.SetActive(!finalLevel);
                _runner.SetActive(climax || phase == CarHorrorSceneController.StoryPhase.PostHandbrake);
                _boyLeft.SetActive(finalLevel);
                _boyRight.SetActive(finalLevel);
                _phone.SetActive(phase == CarHorrorSceneController.StoryPhase.PhoneCall);
                if (_atmosphere != null) _atmosphere.enabled = !afterStop;
            }

            if (climax)
            {
                Vector3 p = _runner.transform.localPosition;
                p.y = 1.25f + Mathf.Abs(Mathf.Sin(Time.time * 8f)) * 0.07f;
                _runner.transform.localPosition = p;

                _thapTimer -= Time.deltaTime;
                if (_thapTimer <= 0f)
                {
                    _thud.Play();
                    _thapTimer = Random.Range(0.7f, 1.4f);
                }
            }

            if (finalLevel)
            {
                Gaze(_boyLeft, _leftPupils, _realBoyOnLeft);
                Gaze(_boyRight, _rightPupils, !_realBoyOnLeft);
            }

            _engine.mute = morning || ended;
            bool silence = (phase == CarHorrorSceneController.StoryPhase.FrogsAndRabbit && t > 6f)
                || (phase > CarHorrorSceneController.StoryPhase.FrogsAndRabbit && !morning);
            _frogs.mute = silence || finalLevel || ended;
        }

        // Under the torch the real boy looks into your eyes. The other one never does.
        private void Gaze(GameObject boy, List<Transform> pupils, bool real)
        {
            Vector3 toBoy = boy.transform.position - _cam.transform.position;
            bool lit = _story.TorchOn && Vector3.Angle(_cam.transform.forward, toBoy) < 10f;
            for (int i = 0; i < pupils.Count; i++)
            {
                float side = i == 0 ? -1f : 1f;
                float drop = lit && !real ? -0.013f : 0f;
                float shift = lit && !real ? 0.012f : 0f;
                pupils[i].localPosition = new Vector3(side * 0.045f + shift, 0.01f + drop, 0.122f);
            }
        }

        private AudioSource Source(string name, AudioClip clip, bool loop, float volume)
        {
            GameObject go = new GameObject(name + " Sound");
            go.transform.SetParent(transform, false);
            AudioSource s = go.AddComponent<AudioSource>();
            s.clip = clip;
            s.loop = loop;
            s.volume = volume;
            s.spatialBlend = 0f;
            s.playOnAwake = false;
            if (loop) s.Play();
            return s;
        }

        private const int Rate = 44100;

        private static AudioClip Clip(string name, float[] data)
        {
            AudioClip c = AudioClip.Create(name, data.Length, 1, Rate, false);
            c.SetData(data, 0);
            return c;
        }

        private static AudioClip MakeEngine()
        {
            float[] d = new float[Rate * 2];
            float noise = 0f;
            for (int i = 0; i < d.Length; i++)
            {
                float t = (float)i / Rate;
                noise = Mathf.Lerp(noise, Random.Range(-1f, 1f), 0.02f);
                d[i] = Mathf.Sin(2f * Mathf.PI * 48f * t) * 0.35f + Mathf.Sin(2f * Mathf.PI * 96f * t) * 0.15f + noise * 0.8f;
            }
            return Clip("engine", d);
        }

        private static AudioClip MakeFrogs()
        {
            float[] d = new float[Rate * 4];
            for (int n = 0; n < 45; n++)
            {
                int start = Random.Range(0, d.Length);
                int length = Rate / 6;
                float pitch = Random.Range(500f, 1400f);
                float loud = Random.Range(0.08f, 0.25f);
                for (int i = 0; i < length; i++)
                {
                    float t = (float)i / Rate;
                    float envelope = Mathf.Sin(Mathf.PI * i / length) * (Mathf.Sin(2f * Mathf.PI * 30f * t) > 0f ? 1f : 0.1f);
                    int at = (start + i) % d.Length;
                    d[at] = Mathf.Clamp(d[at] + Mathf.Sin(2f * Mathf.PI * pitch * t) * envelope * loud, -1f, 1f);
                }
            }
            return Clip("frogs", d);
        }

        private static AudioClip MakeThap()
        {
            float[] d = new float[Rate / 5];
            for (int i = 0; i < d.Length; i++)
            {
                float t = (float)i / Rate;
                float decay = Mathf.Exp(-t * 35f);
                d[i] = (Mathf.Sin(2f * Mathf.PI * 90f * t) * 0.7f + Random.Range(-0.4f, 0.4f)) * decay;
            }
            return Clip("thap", d);
        }
    }
}
