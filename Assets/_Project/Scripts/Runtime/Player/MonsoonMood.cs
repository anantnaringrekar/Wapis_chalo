using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

// Cold monsoon mist. M toggles it, , and . make the mist thicker or thinner.
public class MonsoonMood : MonoBehaviour
{
    Volume volume;
    Fog fog;
    float viewDistance = 28f; // lower = thicker mist

    [RuntimeInitializeOnLoadMethod]
    static void Init() => DontDestroyOnLoad(new GameObject("MonsoonMood").AddComponent<MonsoonMood>().gameObject);

    void Start()
    {
        volume = gameObject.AddComponent<Volume>();
        volume.isGlobal = true;
        volume.priority = 2000f;
        volume.profile = ScriptableObject.CreateInstance<VolumeProfile>();

        fog = volume.profile.Add<Fog>();
        fog.enabled.Override(true);
        fog.enableVolumetricFog.Override(false);
        fog.colorMode.Override(FogColorMode.ConstantColor);
        fog.color.Override(new Color(5f, 8f, 11f));
        fog.meanFreePath.Override(viewDistance);
        fog.maximumHeight.Override(30f);
        fog.maxFogDistance.Override(200f);

        var grade = volume.profile.Add<ColorAdjustments>();
        grade.saturation.Override(-30f);
        grade.contrast.Override(15f);
        grade.colorFilter.Override(new Color(0.75f, 0.88f, 1f));

        volume.profile.Add<Vignette>().intensity.Override(0.35f);

        // Pale opening far down the road
        var glow = new GameObject("FarGlow").AddComponent<Light>();
        glow.transform.SetParent(transform);
        glow.transform.position = new Vector3(0f, 5f, 40f);
        glow.type = LightType.Point;
        glow.color = new Color(0.7f, 0.85f, 1f);
        glow.range = 45f;
        glow.intensity = 60000f;
    }

    void Update()
    {
        var k = Keyboard.current;
        if (k == null) return;
        if (k.mKey.wasPressedThisFrame)
        {
            volume.enabled = !volume.enabled;
            var glow = transform.GetChild(0).gameObject;
            glow.SetActive(volume.enabled);
        }
        if (k.commaKey.wasPressedThisFrame) viewDistance *= 0.8f;
        if (k.periodKey.wasPressedThisFrame) viewDistance *= 1.25f;
        fog.meanFreePath.value = viewDistance;
    }
}
