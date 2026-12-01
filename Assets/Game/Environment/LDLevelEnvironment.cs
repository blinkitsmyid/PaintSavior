using UnityEngine;
using UnityEngine.Rendering;

/// <summary>Applies the LD level's scene-wide sky and ambient settings when its root is enabled.</summary>
[ExecuteAlways]
[DisallowMultipleComponent]
public sealed class LDLevelEnvironment : MonoBehaviour
{
    [SerializeField] private Material skybox;
    [SerializeField] private Light sun;
    [SerializeField, Range(0f, 2f)] private float ambientIntensity = 0.55f;
    [SerializeField, Range(0f, 2f)] private float reflectionIntensity = 0.65f;

    private void OnEnable() => Apply();

    public void Apply()
    {
        if (skybox != null)
            RenderSettings.skybox = skybox;

        RenderSettings.ambientMode = AmbientMode.Skybox;
        RenderSettings.ambientIntensity = ambientIntensity;
        RenderSettings.reflectionIntensity = reflectionIntensity;

        if (sun != null)
            RenderSettings.sun = sun;

        DynamicGI.UpdateEnvironment();
    }
}
