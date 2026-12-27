using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

// Play mode: [ ] = scene brighter / darker,  - = : torch weaker / stronger
[DefaultExecutionOrder(10001)]
public class NightLook : MonoBehaviour
{
    float exposureValue = 6.5f;   // lower = brighter
    float torch = 5000f;
    Exposure exposure;

    [RuntimeInitializeOnLoadMethod]
    static void Init() => DontDestroyOnLoad(new GameObject("NightLook").AddComponent<NightLook>().gameObject);

    void Start()
    {
        var volume = gameObject.AddComponent<Volume>();
        volume.isGlobal = true;
        volume.priority = 1000f;
        volume.profile = ScriptableObject.CreateInstance<VolumeProfile>();
        exposure = volume.profile.Add<Exposure>();
        exposure.mode.Override(ExposureMode.Fixed);
        exposure.fixedExposure.Override(exposureValue);
        volume.profile.Add<Fog>().enableVolumetricFog.Override(false);
    }

    void LateUpdate()
    {
        var k = Keyboard.current;
        if (k != null)
        {
            bool changed = true;
            if (k.leftBracketKey.wasPressedThisFrame) exposureValue -= 0.5f;
            else if (k.rightBracketKey.wasPressedThisFrame) exposureValue += 0.5f;
            else if (k.minusKey.wasPressedThisFrame) torch *= 0.7f;
            else if (k.equalsKey.wasPressedThisFrame) torch *= 1.4f;
            else changed = false;
            if (changed) Debug.Log($"NightLook: exposure={exposureValue} torch={torch:F0}");
        }
        exposure.fixedExposure.value = exposureValue;

        var cam = Camera.main;
        if (!cam) return;
        var body = cam.GetComponentInParent<CharacterController>();
        Transform root = body ? body.transform : cam.transform;

        foreach (var light in FindObjectsByType<Light>())
        {
            if (light.type != LightType.Spot || !light.transform.IsChildOf(root)) continue;
            // Respect FlashlightController intensity/flicker and the car's scripted phone torch.
            if (light.GetComponent<WapisChalo.Player.FlashlightController>() != null) continue;
            if (light.name.Contains("Phone Torch") || light.name.Contains("Car Headlight")) continue;
            light.intensity = torch;
            light.range = 45f;
            light.spotAngle = 65f;
            light.innerSpotAngle = 18f;
            var hd = light.GetComponent<HDAdditionalLightData>();
            if (hd) hd.affectsVolumetric = false; // stops the grainy dust beam
            light.color = new Color(0.93f, 0.96f, 1f);
        }
    }
}
