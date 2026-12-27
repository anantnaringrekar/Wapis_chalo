using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace WapisChalo.MultiCharacter
{
    /// <summary>
    /// Activates one story-stop storytelling layer on top of the persistent explorable
    /// forest/road/shrine world. Handles wet-night exposure, moonlight, door state,
    /// flickering lamps and the First Stop receding phone-torch phenomenon.
    /// </summary>
    public sealed class StoryStopEnvironmentDirector : MonoBehaviour
    {
        [Serializable]
        public sealed class StopLayer
        {
            public StoryStopId Id;
            public string DisplayName;
            public GameObject OverlayRoot;
            public float ExposureEV = 8.5f;
            public Color MoonColor = new Color(0.55f, 0.68f, 1f);
            public float MoonIntensity = 0.45f;
            public bool HeadlightsOn = true;
            public bool CarDoorOpen;
            public List<Light> FlickerLights = new List<Light>();
            public Transform MovingTorch;
            public Renderer TorchRenderer;
            public Light TorchLight;
        }

        [SerializeField] private List<StopLayer> _stops = new List<StopLayer>();
        [SerializeField] private StoryStopId _activeStop = StoryStopId.JackfruitFirstStop;
        [SerializeField] private Light _moonLight;
        [SerializeField] private CarDoorInteractable _carDoor;
        [SerializeField] private List<Light> _baseFlickerLights = new List<Light>();
        [SerializeField] private float _windVolume = 0.11f;
        [SerializeField] private bool _playAmbientAudio = true;

        private readonly Dictionary<Light, float> _baseLightIntensities = new Dictionary<Light, float>();
        private readonly Dictionary<Transform, Vector3> _torchBaseLocalPositions = new Dictionary<Transform, Vector3>();
        private readonly List<Light> _carHeadlights = new List<Light>();
        private StopLayer _currentLayer;
        private float _headlightRefreshTimer;
        private AudioSource _windSource;
        private Volume _exposureVolume;
        private Exposure _exposure;
        private float _baseExposureEV = 8.5f;
        private float _exposureOffsetEV;

        public StoryStopId ActiveStop => _activeStop;
        public string ActiveStopName => _currentLayer != null ? _currentLayer.DisplayName : _activeStop.ToString();
        public int StopCount => _stops.Count;

        public void Configure(
            List<StopLayer> stops,
            StoryStopId initialStop,
            Light moonLight,
            CarDoorInteractable carDoor,
            List<Light> baseFlickerLights)
        {
            _stops = stops ?? new List<StopLayer>();
            _activeStop = initialStop;
            _moonLight = moonLight;
            _carDoor = carDoor;
            _baseFlickerLights = baseFlickerLights ?? new List<Light>();
        }

        private void Awake()
        {
            EnsureOverlayRootsDetached();
            EnsureExposureVolume();
            foreach (StopLayer layer in _stops)
            {
                if (layer == null) continue;
                CacheLightIntensities(layer.FlickerLights);
                if (layer.MovingTorch != null) _torchBaseLocalPositions[layer.MovingTorch] = layer.MovingTorch.localPosition;
                if (layer.TorchLight != null && !_baseLightIntensities.ContainsKey(layer.TorchLight))
                {
                    _baseLightIntensities.Add(layer.TorchLight, layer.TorchLight.intensity);
                }
            }
            CacheLightIntensities(_baseFlickerLights);
        }

        private void Start()
        {
            ApplyAtmosphere(ResolveLayer(_activeStop));
            if (_playAmbientAudio) BuildAmbientWind();
            ActivateStop(_activeStop);
        }

        /// <summary>
        /// Moves only story-specific stop layers out from under an inactive parent such as
        /// WapisChalo_StoryWorld. The legacy ground/cube-forest world stays untouched and disabled.
        /// </summary>
        public void EnsureOverlayRootsDetached()
        {
            Transform container = null;
            for (int i = 0; i < _stops.Count; i++)
            {
                GameObject overlay = _stops[i] != null ? _stops[i].OverlayRoot : null;
                if (overlay == null) continue;

                Transform parent = overlay.transform.parent;
                bool inactiveParent = parent != null && !parent.gameObject.activeInHierarchy;
                bool underLegacyWorld = overlay.transform.root != null && overlay.transform.root.name == "WapisChalo_StoryWorld";
                if (!inactiveParent && !underLegacyWorld) continue;

                if (container == null)
                {
                    Transform existing = transform.Find("Story_Stop_Overlays_Active");
                    if (existing != null) container = existing;
                    else
                    {
                        GameObject go = new GameObject("Story_Stop_Overlays_Active");
                        go.transform.SetParent(transform, false);
                        container = go.transform;
                    }
                }
                overlay.transform.SetParent(container, true);
            }
        }

        private void EnsureExposureVolume()
        {
            if (_exposure != null) return;
            GameObject go = new GameObject("Story_Exposure_Control");
            go.transform.SetParent(transform, false);
            _exposureVolume = go.AddComponent<Volume>();
            _exposureVolume.isGlobal = true;
            _exposureVolume.priority = 1200f; // Above NightLook (1000); MonsoonMood (2000) has no Exposure override.
            _exposureVolume.profile = ScriptableObject.CreateInstance<VolumeProfile>();
            _exposure = _exposureVolume.profile.Add<Exposure>();
            _exposure.mode.Override(ExposureMode.Fixed);
            ApplyExposureValue();
        }

        private void ApplyExposureValue()
        {
            if (_exposure == null) return;
            _exposure.mode.Override(ExposureMode.Fixed);
            _exposure.fixedExposure.Override(_baseExposureEV + _exposureOffsetEV);
        }

        private void HandleExposureHotkeys()
        {
            Keyboard k = Keyboard.current;
            if (k == null) return;
            bool changed = false;
            if (k.leftBracketKey.wasPressedThisFrame) { _exposureOffsetEV = Mathf.Clamp(_exposureOffsetEV - 0.25f, -4f, 4f); changed = true; }
            else if (k.rightBracketKey.wasPressedThisFrame) { _exposureOffsetEV = Mathf.Clamp(_exposureOffsetEV + 0.25f, -4f, 4f); changed = true; }
            if (changed)
            {
                ApplyExposureValue();
                Debug.Log($"[WapisChalo] Stop exposure EV {_baseExposureEV + _exposureOffsetEV:F2} (offset {_exposureOffsetEV:+0.00;-0.00;0.00})");
            }
        }

        private void CacheLightIntensities(List<Light> lights)
        {
            if (lights == null) return;
            for (int i = 0; i < lights.Count; i++)
            {
                Light l = lights[i];
                if (l != null && !_baseLightIntensities.ContainsKey(l))
                    _baseLightIntensities.Add(l, l.intensity);
            }
        }

        public void ActivateStop(StoryStopId stopId)
        {
            _activeStop = stopId;
            StopLayer target = ResolveLayer(stopId);
            if (target == null) return;

            for (int i = 0; i < _stops.Count; i++)
            {
                StopLayer other = _stops[i];
                if (other == null) continue;
                bool active = ReferenceEquals(other, target);
                if (other.OverlayRoot != null) other.OverlayRoot.SetActive(active);
                if (!active)
                {
                    RestoreLightGroup(other.FlickerLights);
                    RestoreMovingTorch(other);
                }
            }

            _currentLayer = target;
            ApplyAtmosphere(target);
            if (_carDoor != null) _carDoor.SetOpen(target.CarDoorOpen);
            ApplyHeadlights(target.HeadlightsOn);
            _headlightRefreshTimer = 0.3f;
        }

        public void NextStop()
        {
            if (_stops.Count == 0) return;
            int index = 0;
            for (int i = 0; i < _stops.Count; i++)
            {
                if (_stops[i] != null && _stops[i].Id == _activeStop)
                {
                    index = i;
                    break;
                }
            }
            StopLayer next = _stops[(index + 1) % _stops.Count];
            if (next != null) ActivateStop(next.Id);
        }

        private StopLayer ResolveLayer(StoryStopId id)
        {
            for (int i = 0; i < _stops.Count; i++)
            {
                if (_stops[i] != null && _stops[i].Id == id) return _stops[i];
            }
            return _stops.Count > 0 ? _stops[0] : null;
        }

        private void ApplyAtmosphere(StopLayer layer)
        {
            if (layer == null) return;

            EnsureExposureVolume();
            _baseExposureEV = layer.ExposureEV;
            ApplyExposureValue();

            if (_moonLight != null)
            {
                _moonLight.color = layer.MoonColor;
                _moonLight.intensity = layer.MoonIntensity;
                _moonLight.shadows = LightShadows.Soft;
            }
        }

        private void ApplyHeadlights(bool on)
        {
            if (_carHeadlights.Count == 0)
            {
                string[] names = { "Car Headlight -1", "Car Headlight 1" };
                for (int i = 0; i < names.Length; i++)
                {
                    GameObject go = GameObject.Find(names[i]);
                    if (go != null)
                    {
                        Light l = go.GetComponent<Light>();
                        if (l != null) _carHeadlights.Add(l);
                    }
                }
            }
            for (int i = 0; i < _carHeadlights.Count; i++)
            {
                if (_carHeadlights[i] != null) _carHeadlights[i].enabled = on;
            }
        }

        private void Update()
        {
            HandleExposureHotkeys();
            float dt = Time.deltaTime;
            if (_headlightRefreshTimer > 0f)
            {
                _headlightRefreshTimer -= dt;
                if (_headlightRefreshTimer <= 0f && _currentLayer != null)
                    ApplyHeadlights(_currentLayer.HeadlightsOn);
            }

            FlickerLights(_baseFlickerLights);

            if (_currentLayer == null) return;
            FlickerLights(_currentLayer.FlickerLights);
            UpdateMovingTorch(_currentLayer);
        }

        private void FlickerLights(List<Light> lights)
        {
            if (lights == null) return;
            for (int i = 0; i < lights.Count; i++)
            {
                Light l = lights[i];
                if (l == null || !l.gameObject.activeInHierarchy) continue;
                float baseIntensity;
                if (!_baseLightIntensities.TryGetValue(l, out baseIntensity)) continue;
                float n = Mathf.PerlinNoise(i * 7.13f, Time.time * 4.5f);
                float dip = n > 0.82f ? 0.45f : 1f;
                l.intensity = baseIntensity * (0.86f + n * 0.24f) * dip;
            }
        }

        private void UpdateMovingTorch(StopLayer layer)
        {
            if (layer.MovingTorch == null || !_torchBaseLocalPositions.ContainsKey(layer.MovingTorch)) return;
            Vector3 basePos = _torchBaseLocalPositions[layer.MovingTorch];
            // A 13-second loop: light drifts deeper behind the trees, vanishes in the dark, then appears again.
            float cycle = Mathf.Repeat(Time.time, 13f);
            float progress = Mathf.Clamp01(cycle / 12f);
            float travel = Mathf.SmoothStep(0f, 4.5f, progress);
            float bob = Mathf.Abs(Mathf.Sin(Time.time * 2.1f)) * 0.22f;
            layer.MovingTorch.localPosition = basePos + new Vector3(Mathf.Sin(Time.time * 0.5f) * 0.25f, bob, -travel);

            bool visible = cycle < 11.4f;
            if (layer.TorchRenderer != null) layer.TorchRenderer.enabled = visible;
            if (layer.TorchLight != null)
            {
                float baseIntensity = _baseLightIntensities.ContainsKey(layer.TorchLight)
                    ? _baseLightIntensities[layer.TorchLight]
                    : 800f;
                layer.TorchLight.enabled = visible;
                layer.TorchLight.intensity = baseIntensity * (0.8f + 0.2f * Mathf.Sin(Time.time * 9f));
            }
        }

        private void RestoreMovingTorch(StopLayer layer)
        {
            if (layer.MovingTorch != null && _torchBaseLocalPositions.ContainsKey(layer.MovingTorch))
                layer.MovingTorch.localPosition = _torchBaseLocalPositions[layer.MovingTorch];
            if (layer.TorchRenderer != null) layer.TorchRenderer.enabled = false;
            if (layer.TorchLight != null) layer.TorchLight.enabled = false;
        }

        private void RestoreLightGroup(List<Light> lights)
        {
            if (lights == null) return;
            for (int i = 0; i < lights.Count; i++)
            {
                Light l = lights[i];
                float value;
                if (l != null && _baseLightIntensities.TryGetValue(l, out value)) l.intensity = value;
            }
        }

        private void BuildAmbientWind()
        {
            GameObject go = new GameObject("Forest Wind Ambience");
            go.transform.SetParent(transform, false);
            _windSource = go.AddComponent<AudioSource>();
            const int sampleRate = 22050;
            int length = sampleRate * 5;
            float[] samples = new float[length];
            float smooth = 0f;
            for (int i = 0; i < samples.Length; i++)
            {
                float noise = UnityEngine.Random.Range(-1f, 1f);
                smooth = Mathf.Lerp(smooth, noise, 0.035f);
                float gust = 0.55f + 0.45f * Mathf.Sin((float)i / sampleRate * Mathf.PI * 0.7f);
                samples[i] = smooth * gust * 0.8f;
            }
            AudioClip clip = AudioClip.Create("KonkanNightWind", length, 1, sampleRate, false);
            clip.SetData(samples, 0);
            _windSource.clip = clip;
            _windSource.loop = true;
            _windSource.spatialBlend = 0f;
            _windSource.volume = _windVolume;
            _windSource.Play();
        }
    }
}
