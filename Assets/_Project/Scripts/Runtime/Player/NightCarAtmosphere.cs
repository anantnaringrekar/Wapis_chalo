using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace WapisChalo.Core
{
    /// <summary>
    /// Adds night lighting (fixed HDRP exposure + blue moonlight), wet reflective asphalt road,
    /// headlight spot beams, and looping roadside trees + yellow milestones outside the car windows.
    /// Drop on any GameObject in the CarHorror_Test scene. Press Play to run.
    /// </summary>
    public sealed class NightCarAtmosphere : MonoBehaviour
    {
        public bool ScrollEnabled { get; set; } = true;

        [Header("Car Root (auto-finds 'Car_Hatchback' if blank)")]
        [SerializeField] private Transform _carRoot;

        [Header("Night Lighting")]
        [Tooltip("Higher = darker image in HDRP fixed exposure (try 6 for brighter, 11 for darker).")]
        [SerializeField] private float _nightExposureEV = 8.5f;
        [SerializeField] private float _moonlightIntensity = 0.6f;

        [Header("Driving Road & Forest Scroll")]
        [SerializeField] private float _scrollSpeed = 15f;
        [Tooltip("+1 scrolls along +Z, -1 along -Z. Flip sign if scenery moves backwards.")]
        [SerializeField] private float _scrollDirection = -1f;
        [Tooltip("Which way is the car's FRONT bumper? -1 if nose faces -Z, +1 if nose faces +Z.")]
        [SerializeField] private float _carFrontSign = -1f;
        [SerializeField] private bool _buildPrimitiveForest = true;

        private readonly List<Transform> _movers = new List<Transform>();
        private Material _roadMat;
        private Material _trunkMat;
        private Material _leafMat;
        private Material _yellowMat;
        private Material _whiteMat;
        private float _boundsMinY;
        private float _boundsMinZ;
        private float _boundsMaxZ;

        private void Start()
        {
            SetupLighting();

            if (_carRoot == null)
            {
                GameObject carGo = GameObject.Find("Car_Hatchback");
                if (carGo != null) _carRoot = carGo.transform;
            }

            Bounds b = new Bounds(Vector3.zero, new Vector3(2f, 1.5f, 4.5f));
            bool hasBounds = false;
            if (_carRoot != null)
            {
                Renderer[] rends = _carRoot.GetComponentsInChildren<Renderer>();
                foreach (Renderer r in rends)
                {
                    if (!hasBounds) { b = r.bounds; hasBounds = true; }
                    else b.Encapsulate(r.bounds);
                }
            }
            _boundsMinY = b.min.y;
            _boundsMinZ = b.min.z;
            _boundsMaxZ = b.max.z;

            CreateMaterials();
            BuildRoad();
            BuildHeadlights();
            if (_buildPrimitiveForest) BuildForestAndMilestones(b.center.x);
        }

        private void SetupLighting()
        {
            Volume vol = FindAnyObjectByType<Volume>();
            if (vol != null && vol.sharedProfile != null)
            {
                VolumeProfile profile = vol.profile;
                Exposure exposure;
                if (profile.TryGet<Exposure>(out exposure) && exposure != null)
                {
                    exposure.mode.overrideState = true;
                    exposure.mode.value = ExposureMode.Fixed;
                    exposure.fixedExposure.overrideState = true;
                    exposure.fixedExposure.value = _nightExposureEV;
                }
            }

            Light[] allLights = FindObjectsByType<Light>(FindObjectsSortMode.None);
            // HDRP allows only one shadow-casting directional light.
            // Keep the one pointing most downward as moonlight and switch the others off.
            Light moon = null;
            foreach (Light l in allLights)
            {
                if (l.type != LightType.Directional) continue;
                if (moon == null || l.transform.forward.y < moon.transform.forward.y) moon = l;
            }

            foreach (Light l in allLights)
            {
                if (l.type != LightType.Directional) continue;
                l.shadows = LightShadows.None;
                l.enabled = l == moon;
            }

            if (moon != null)
            {
                moon.intensity = _moonlightIntensity;
                moon.color = new Color(0.55f, 0.68f, 1f);
                moon.shadows = LightShadows.Soft;
            }
        }

        private Material MakeLit(Color color, float smoothness)
        {
            Shader sh = Shader.Find("HDRP/Lit");
            Material m = new Material(sh != null ? sh : Shader.Find("Standard"));
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
            if (m.HasProperty("_Color")) m.SetColor("_Color", color);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
            return m;
        }

        private void CreateMaterials()
        {
            _roadMat = MakeLit(new Color(0.035f, 0.04f, 0.05f), 0.88f);
            _trunkMat = MakeLit(new Color(0.06f, 0.05f, 0.04f), 0.2f);
            _leafMat = MakeLit(new Color(0.025f, 0.05f, 0.03f), 0.25f);
            _yellowMat = MakeLit(new Color(0.95f, 0.72f, 0.06f), 0.35f);
            _whiteMat = MakeLit(new Color(0.85f, 0.86f, 0.82f), 0.3f);
        }

        private void BuildRoad()
        {
            GameObject road = GameObject.CreatePrimitive(PrimitiveType.Cube);
            road.name = "Wet_Road";
            road.transform.position = new Vector3(0f, _boundsMinY - 0.06f, 0f);
            road.transform.localScale = new Vector3(10f, 0.1f, 360f);
            road.GetComponent<Renderer>().sharedMaterial = _roadMat;

            for (int z = -150; z <= 150; z += 8)
            {
                GameObject dash = GameObject.CreatePrimitive(PrimitiveType.Cube);
                dash.name = "CenterDash";
                dash.transform.position = new Vector3(0f, _boundsMinY + 0.002f, z);
                dash.transform.localScale = new Vector3(0.14f, 0.01f, 3f);
                dash.GetComponent<Renderer>().sharedMaterial = _whiteMat;
                Destroy(dash.GetComponent<Collider>());
                _movers.Add(dash.transform);
            }
        }

        private void BuildHeadlights()
        {
            float zFront = (_carFrontSign < 0f ? _boundsMinZ : _boundsMaxZ) - (_carFrontSign * 0.15f);
            float yLight = _boundsMinY + 0.85f;

            for (int side = -1; side <= 1; side += 2)
            {
                GameObject hl = new GameObject("Car Headlight " + side);
                hl.transform.position = new Vector3(side * 0.68f, yLight, zFront);
                Vector3 dir = new Vector3(side * 0.04f, -0.06f, _carFrontSign).normalized;
                hl.transform.rotation = Quaternion.LookRotation(dir, Vector3.up);

                Light l = hl.AddComponent<Light>();
                l.type = LightType.Spot;
                l.range = 85f;
                l.spotAngle = 62f;
                l.innerSpotAngle = 32f;
                l.intensity = 18000f;
                l.color = new Color(1f, 0.94f, 0.82f);
                l.shadows = LightShadows.Soft;
                HDAdditionalLightData hdl = hl.AddComponent<HDAdditionalLightData>();
                hdl.volumetricDimmer = 1.2f;
            }
        }

        private void BuildForestAndMilestones(float centerX)
        {
            for (int i = 0; i < 64; i++)
            {
                float side = (i % 2 == 0) ? -1f : 1f;
                float x = centerX + side * Random.Range(4.2f, 15f);
                float z = Random.Range(-115f, 115f);
                CreateTree(new Vector3(x, _boundsMinY, z));
            }

            for (int i = 0; i < 6; i++)
            {
                float z = -100f + i * 38f;
                CreateMilestone(new Vector3(centerX - 3.4f, _boundsMinY, z));
            }
        }

        private void CreateTree(Vector3 groundPos)
        {
            GameObject root = new GameObject("RoadsideTree");
            root.transform.position = groundPos;
            float h = Random.Range(8f, 15f);
            float w = Random.Range(0.35f, 0.7f);

            GameObject trunk = GameObject.CreatePrimitive(PrimitiveType.Cube);
            trunk.transform.SetParent(root.transform, false);
            trunk.transform.localPosition = new Vector3(0f, h * 0.5f, 0f);
            trunk.transform.localScale = new Vector3(w, h, w);
            trunk.GetComponent<Renderer>().sharedMaterial = _trunkMat;
            Destroy(trunk.GetComponent<Collider>());

            GameObject canopy = GameObject.CreatePrimitive(PrimitiveType.Cube);
            canopy.transform.SetParent(root.transform, false);
            canopy.transform.localPosition = new Vector3(0f, h * 0.85f, 0f);
            canopy.transform.localScale = new Vector3(Random.Range(4.5f, 7.5f), h * 0.45f, Random.Range(4.5f, 7.5f));
            canopy.GetComponent<Renderer>().sharedMaterial = _leafMat;
            Destroy(canopy.GetComponent<Collider>());

            _movers.Add(root.transform);
        }

        private void CreateMilestone(Vector3 groundPos)
        {
            GameObject root = new GameObject("Milestone_Devgaon6");
            root.transform.position = groundPos;

            GameObject body = GameObject.CreatePrimitive(PrimitiveType.Cube);
            body.transform.SetParent(root.transform, false);
            body.transform.localPosition = new Vector3(0f, 0.38f, 0f);
            body.transform.localScale = new Vector3(0.26f, 0.75f, 0.22f);
            body.GetComponent<Renderer>().sharedMaterial = _yellowMat;
            Destroy(body.GetComponent<Collider>());

            GameObject cap = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cap.transform.SetParent(root.transform, false);
            cap.transform.localPosition = new Vector3(0f, 0.79f, 0f);
            cap.transform.localScale = new Vector3(0.28f, 0.12f, 0.24f);
            cap.GetComponent<Renderer>().sharedMaterial = _whiteMat;
            Destroy(cap.GetComponent<Collider>());

            _movers.Add(root.transform);
        }

        private void Update()
        {
            if (!ScrollEnabled) return;
            float step = _scrollSpeed * _scrollDirection * Time.deltaTime;
            for (int i = 0; i < _movers.Count; i++)
            {
                Transform t = _movers[i];
                if (t == null) continue;
                Vector3 p = t.position;
                p.z += step;
                if (p.z < -115f) p.z += 230f;
                else if (p.z > 115f) p.z -= 230f;
                t.position = p;
            }
        }
    }
}
