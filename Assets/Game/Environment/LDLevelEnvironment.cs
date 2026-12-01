using UnityEngine;
using UnityEngine.Rendering;

/// <summary>Applies the LD level's scene-wide sky and ambient settings when its root is enabled.</summary>
[ExecuteAlways]
[DisallowMultipleComponent]
public sealed class LDLevelEnvironment : MonoBehaviour
{
    [SerializeField] private Material skybox;
    [SerializeField] private Light sun;
    [SerializeField, Range(0f, 2f)] private float ambientIntensity = 0.9f;
    [SerializeField, Range(0f, 2f)] private float reflectionIntensity = 0.8f;

    private void OnEnable() => Apply();

    public void Apply()
    {
        if (skybox != null)
            RenderSettings.skybox = skybox;

        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.64f, 0.77f, 0.93f);
        RenderSettings.ambientEquatorColor = new Color(0.54f, 0.63f, 0.69f);
        RenderSettings.ambientGroundColor = new Color(0.39f, 0.42f, 0.31f);
        RenderSettings.ambientIntensity = ambientIntensity;
        RenderSettings.reflectionIntensity = reflectionIntensity;
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogColor = new Color(0.69f, 0.82f, 0.88f, 1f);
        RenderSettings.fogDensity = 0.0041f;

        if (sun != null)
        {
            sun.transform.rotation = Quaternion.Euler(22f, 115f, 0f);
            sun.intensity = 1.5f;
            sun.bounceIntensity = 1.2f;
            sun.useColorTemperature = true;
            sun.colorTemperature = 4950f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.78f;
            RenderSettings.sun = sun;
        }

        SetAccentIntensity("Dawn Peach Key", 2f);
        SetAccentIntensity("Dawn Rose Fill", 0f);
        SetAccentIntensity("Dawn Warm Rim", 1f);

        DynamicGI.UpdateEnvironment();
    }

    private void SetAccentIntensity(string lightName, float intensity)
    {
        var child = transform.Find(lightName);
        if (child != null && child.TryGetComponent<Light>(out var light))
            light.intensity = intensity;
    }
}
