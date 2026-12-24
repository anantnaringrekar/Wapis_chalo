using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace WapisChalo.Editor
{
    /// <summary>
    /// Phase 1 setup & validation tool for Wapis Chalo (HDRP 17.7, GTX 1660 / RTX 2060 1080p60 target).
    /// Creates horror baseline Volume Profiles using Unity's native HDRP API so serialization
    /// always matches the installed HDRP version.
    /// </summary>
    public sealed class Phase1SetupWindow : EditorWindow
    {
        private const string VolumeProfileFolder = "Assets/_Project/Settings/HDRP";

        private Vector2 _scroll;
        private string _lastStatus = string.Empty;

        [MenuItem("Wapis Chalo/Setup/Phase 1 Horror Baseline")]
        public static void Open()
        {
            Phase1SetupWindow window = GetWindow<Phase1SetupWindow>("Phase 1 Setup");
            window.minSize = new Vector2(460f, 360f);
            window.Show();
        }

        private void OnGUI()
        {
            _scroll = EditorGUILayout.BeginScrollView(_scroll);
            try
            {
                EditorGUILayout.LabelField("Wapis Chalo — Phase 1 HDRP Baseline", EditorStyles.boldLabel);
                EditorGUILayout.HelpBox(
                    "Target: 1080p @ 60 FPS on GTX 1660 / RTX 2060 (6 GB VRAM).\n" +
                    "Twinmotion Pipeline: FBX -> Assets/_Project/Art/Environment/TwinmotionImports/",
                    MessageType.Info);

                EditorGUILayout.Space(8f);
                EditorGUILayout.LabelField("1. Horror Baseline Volume Profiles", EditorStyles.boldLabel);
                if (GUILayout.Button("Create / Refresh Horror Volume Profiles", GUILayout.Height(30f)))
                {
                    CreateHorrorVolumeProfiles();
                }

                EditorGUILayout.Space(10f);
                EditorGUILayout.LabelField("2. Project Health Audit", EditorStyles.boldLabel);
                DrawCheck("Color Space == Linear", PlayerSettings.colorSpace == ColorSpace.Linear,
                    PlayerSettings.colorSpace.ToString());
                DrawCheck("Company Name == WapisChalo", PlayerSettings.companyName == "WapisChalo",
                    PlayerSettings.companyName);
                DrawCheck("Application ID == com.wapischalo.game",
                    PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.Standalone) == "com.wapischalo.game",
                    PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.Standalone));

                HDRenderPipelineAsset hdrp = GraphicsSettings.currentRenderPipeline as HDRenderPipelineAsset;
                DrawCheck("Active RP is HDRenderPipelineAsset", hdrp != null,
                    hdrp != null ? hdrp.name : "None");

                if (hdrp != null)
                {
                    RenderPipelineSettings settings = hdrp.currentPlatformRenderPipelineSettings;
                    DrawCheck("Ray Tracing Disabled (GTX 1660 safe)", !settings.supportRayTracing,
                        settings.supportRayTracing ? "ON" : "OFF");
                    DrawCheck("SSGI Disabled (1080p60 budget)", !settings.supportSSGI,
                        settings.supportSSGI ? "ON" : "OFF");
                    DrawCheck("Distance Shadowmask Enabled", settings.supportShadowMask,
                        settings.supportShadowMask ? "ON" : "OFF");
                    DrawCheck("Decal Layers Enabled", settings.supportDecalLayers,
                        settings.supportDecalLayers ? "ON" : "OFF");
                    DrawCheck("APV Memory <= 512 MB",
                        settings.probeVolumeMemoryBudget == ProbeVolumeTextureMemoryBudget.MemoryBudgetLow,
                        settings.probeVolumeMemoryBudget.ToString());
                }

                if (!string.IsNullOrEmpty(_lastStatus))
                {
                    EditorGUILayout.Space(8f);
                    EditorGUILayout.HelpBox(_lastStatus, MessageType.None);
                }
            }
            finally
            {
                EditorGUILayout.EndScrollView();
            }
        }

        private static void DrawCheck(string label, bool passed, string detail)
        {
            EditorGUILayout.BeginHorizontal();
            GUIStyle style = new GUIStyle(EditorStyles.label)
            {
                richText = true
            };
            string badge = passed ? "<color=#58C472>[OK]</color>" : "<color=#E06C75>[WARN]</color>";
            EditorGUILayout.LabelField($"{badge} {label}", style);
            GUILayout.Label(detail, EditorStyles.miniLabel, GUILayout.Width(170f));
            EditorGUILayout.EndHorizontal();
        }

        private void CreateHorrorVolumeProfiles()
        {
            if (!Directory.Exists(VolumeProfileFolder))
            {
                Directory.CreateDirectory(VolumeProfileFolder);
            }

            CreateNightExteriorProfile($"{VolumeProfileFolder}/NightExteriorProfile.asset");
            CreateDimInteriorProfile($"{VolumeProfileFolder}/DimInteriorProfile.asset");
            CreateFlashlightFocusProfile($"{VolumeProfileFolder}/FlashlightFocusProfile.asset");
            CreatePanicOverlayProfile($"{VolumeProfileFolder}/PanicOverlayProfile.asset");

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            _lastStatus = $"Created/refreshed 4 horror Volume Profiles in {VolumeProfileFolder}/.";
            Debug.Log($"[WapisChalo] {_lastStatus}");
        }

        private static VolumeProfile GetOrCreateProfile(string assetPath)
        {
            if (AssetDatabase.LoadAssetAtPath<VolumeProfile>(assetPath) != null)
            {
                AssetDatabase.DeleteAsset(assetPath);
            }

            VolumeProfile profile = CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, assetPath);
            return profile;
        }

        private static T GetOrAdd<T>(VolumeProfile profile) where T : VolumeComponent
        {
            if (!profile.TryGet(out T component) || component == null)
            {
                component = profile.Add<T>(overrides: true);
                component.name = typeof(T).Name;
                component.hideFlags = HideFlags.HideInInspector | HideFlags.HideInHierarchy;
                if (EditorUtility.IsPersistent(profile) && !EditorUtility.IsPersistent(component))
                {
                    AssetDatabase.AddObjectToAsset(component, profile);
                }
            }

            component.active = true;
            return component;
        }

        private static void CreateNightExteriorProfile(string path)
        {
            VolumeProfile profile = GetOrCreateProfile(path);

            VisualEnvironment visualEnv = GetOrAdd<VisualEnvironment>(profile);
            visualEnv.skyType.Override((int)SkyType.PhysicallyBased);
            visualEnv.skyAmbientMode.Override(SkyAmbientMode.Dynamic);

            Exposure exposure = GetOrAdd<Exposure>(profile);
            exposure.mode.Override(ExposureMode.AutomaticHistogram);
            exposure.limitMin.Override(-1.0f);
            exposure.limitMax.Override(6.0f);
            exposure.compensation.Override(0.0f);
            exposure.adaptationSpeedDarkToLight.Override(3.0f);
            exposure.adaptationSpeedLightToDark.Override(1.2f);

            Fog fog = GetOrAdd<Fog>(profile);
            fog.enabled.Override(true);
            fog.enableVolumetricFog.Override(true);
            fog.colorMode.Override(FogColorMode.ConstantColor);
            fog.color.Override(new Color(0.05f, 0.07f, 0.11f));
            fog.meanFreePath.Override(70f);
            fog.anisotropy.Override(0.6f);
            fog.depthExtent.Override(56f);
            fog.directionalLightsOnly.Override(false);

            Tonemapping tone = GetOrAdd<Tonemapping>(profile);
            tone.mode.Override(TonemappingMode.ACES);

            Bloom bloom = GetOrAdd<Bloom>(profile);
            bloom.threshold.Override(1.1f);
            bloom.intensity.Override(0.18f);
            bloom.scatter.Override(0.65f);

            ColorAdjustments color = GetOrAdd<ColorAdjustments>(profile);
            color.saturation.Override(-18f);
            color.contrast.Override(12f);
            color.colorFilter.Override(new Color(0.84f, 0.90f, 1.0f));

            ScreenSpaceAmbientOcclusion ao = GetOrAdd<ScreenSpaceAmbientOcclusion>(profile);
            ao.intensity.Override(1.15f);
            ao.radius.Override(1.25f);

            Vignette vignette = GetOrAdd<Vignette>(profile);
            vignette.intensity.Override(0.24f);
            vignette.smoothness.Override(0.45f);

            FilmGrain grain = GetOrAdd<FilmGrain>(profile);
            grain.type.Override(FilmGrainLookup.Thin1);
            grain.intensity.Override(0.18f);
            grain.response.Override(0.8f);

            EditorUtility.SetDirty(profile);
        }

        private static void CreateDimInteriorProfile(string path)
        {
            VolumeProfile profile = GetOrCreateProfile(path);

            Exposure exposure = GetOrAdd<Exposure>(profile);
            exposure.mode.Override(ExposureMode.AutomaticHistogram);
            exposure.limitMin.Override(-2.0f);
            exposure.limitMax.Override(5.0f);
            exposure.compensation.Override(-0.15f);

            Fog fog = GetOrAdd<Fog>(profile);
            fog.enabled.Override(true);
            fog.enableVolumetricFog.Override(true);
            fog.colorMode.Override(FogColorMode.ConstantColor);
            fog.color.Override(new Color(0.06f, 0.055f, 0.05f));
            fog.meanFreePath.Override(38f);
            fog.anisotropy.Override(0.55f);
            fog.depthExtent.Override(32f);

            Tonemapping tone = GetOrAdd<Tonemapping>(profile);
            tone.mode.Override(TonemappingMode.ACES);

            Bloom bloom = GetOrAdd<Bloom>(profile);
            bloom.threshold.Override(1.0f);
            bloom.intensity.Override(0.22f);
            bloom.scatter.Override(0.7f);

            ColorAdjustments color = GetOrAdd<ColorAdjustments>(profile);
            color.saturation.Override(-14f);
            color.contrast.Override(15f);

            ScreenSpaceAmbientOcclusion ao = GetOrAdd<ScreenSpaceAmbientOcclusion>(profile);
            ao.intensity.Override(1.4f);
            ao.radius.Override(1.0f);

            Vignette vignette = GetOrAdd<Vignette>(profile);
            vignette.intensity.Override(0.30f);
            vignette.smoothness.Override(0.42f);

            FilmGrain grain = GetOrAdd<FilmGrain>(profile);
            grain.type.Override(FilmGrainLookup.Thin1);
            grain.intensity.Override(0.22f);
            grain.response.Override(0.82f);

            EditorUtility.SetDirty(profile);
        }

        private static void CreateFlashlightFocusProfile(string path)
        {
            VolumeProfile profile = GetOrCreateProfile(path);

            Exposure exposure = GetOrAdd<Exposure>(profile);
            exposure.compensation.Override(0.25f);

            Vignette vignette = GetOrAdd<Vignette>(profile);
            vignette.intensity.Override(0.34f);
            vignette.smoothness.Override(0.5f);

            EditorUtility.SetDirty(profile);
        }

        private static void CreatePanicOverlayProfile(string path)
        {
            VolumeProfile profile = GetOrCreateProfile(path);

            Vignette vignette = GetOrAdd<Vignette>(profile);
            vignette.color.Override(new Color(0.18f, 0.0f, 0.0f));
            vignette.intensity.Override(0.52f);
            vignette.smoothness.Override(0.35f);

            ChromaticAberration chroma = GetOrAdd<ChromaticAberration>(profile);
            chroma.intensity.Override(0.45f);

            ColorAdjustments color = GetOrAdd<ColorAdjustments>(profile);
            color.saturation.Override(-45f);
            color.contrast.Override(24f);

            FilmGrain grain = GetOrAdd<FilmGrain>(profile);
            grain.type.Override(FilmGrainLookup.Medium1);
            grain.intensity.Override(0.48f);
            grain.response.Override(0.75f);

            EditorUtility.SetDirty(profile);
        }
    }
}
