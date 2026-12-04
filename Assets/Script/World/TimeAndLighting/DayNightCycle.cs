using UnityEngine;
using UnityEngine.Serialization;

[DisallowMultipleComponent]
public class DayNightCycle : MonoBehaviour
{
    [Header("Day and night only")]
    [FormerlySerializedAs("noonSky")]
    public Material daySky;
    public Material nightSky;
    [Tooltip("Material using the Skybox/DayNightSkyBlend shader.")]
    public Material blendedSky;

    // Preserve the old scene references for recovery, but never use these skies.
    [HideInInspector] public Material morningSky, eveningSky;

    [Header("Clock")]
    [Range(0f, 24f)] public float hour = 8f;
    [Min(0.1f)] public float minutesPerDay = 10f;
    public bool runClock = true;
    public bool useComputerClock = false;

    [Header("Smooth transition")]
    [Tooltip("Game hours per transition. 2 means dawn 05:00-07:00 and dusk 17:00-19:00. No separate sunset image is used.")]
    [Range(0.1f, 6f)] public float transitionHours = 2f;
    [Tooltip("Brightness of the sky only. Night Brightness below controls the map.")]
    [Range(0f, 2f)] public float nightExposure = 0.15f;

    [Header("Night map lighting (keep visible)")]
    public bool dimCityAtNight = true;
    public Light sun;
    [Tooltip("Night light strength relative to daytime. Lower is darker; ambient light always keeps a visibility floor.")]
    [Range(0.2f, 1f)] public float nightBrightness = 0.45f;
    [Tooltip("A subtle cool tint for moonlit buildings and roads. Textures are not recolored.")]
    public Color nightLightTint = new Color(0.65f, 0.75f, 1f);

    Material runtimeSky;
    Material previousSky;
    Light activeSun;
    float daySunIntensity;
    Color daySunColor;
    Color dayAmbientColor;
    float dayReflectionIntensity;
    UnityEngine.Rendering.AmbientMode previousAmbientMode;
    bool lightingCaptured;

    public float NightBlend => EvaluateNightBlend(hour, transitionHours);

    void OnEnable()
    {
        if (!Application.isPlaying)
            return;

        if (daySky == null || nightSky == null || blendedSky == null ||
            !daySky.HasProperty("_Tex") || !nightSky.HasProperty("_Tex") ||
            daySky.GetTexture("_Tex") == null || nightSky.GetTexture("_Tex") == null ||
            !blendedSky.HasProperty("_DayTex") || !blendedSky.HasProperty("_NightTex") ||
            !blendedSky.HasProperty("_Blend"))
        {
            Debug.LogError("Assign Day Sky, Night Sky and a DayNightSkyBlend material.", this);
            enabled = false;
            return;
        }

        previousSky = RenderSettings.skybox;
        runtimeSky = new Material(blendedSky)
        {
            name = "DayNightSky (Runtime)",
            hideFlags = HideFlags.DontSave
        };
        runtimeSky.SetTexture("_DayTex", daySky.GetTexture("_Tex"));
        runtimeSky.SetTexture("_NightTex", nightSky.GetTexture("_Tex"));
        runtimeSky.SetColor("_DayTint", daySky.HasProperty("_Tint") ? daySky.GetColor("_Tint") : Color.gray);
        runtimeSky.SetColor("_NightTint", nightSky.HasProperty("_Tint") ? nightSky.GetColor("_Tint") : Color.gray);
        runtimeSky.SetFloat("_DayExposure", daySky.HasProperty("_Exposure") ? daySky.GetFloat("_Exposure") : 1f);
        runtimeSky.SetFloat("_Rotation", daySky.HasProperty("_Rotation") ? daySky.GetFloat("_Rotation") : 0f);
        CaptureCityLighting();
        ApplySky();
    }

    void Update()
    {
        if (PauseMenuController.InputBlocked)
            return;
        if (!Application.isPlaying || runtimeSky == null)
            return;

        if (useComputerClock)
            hour = (float)System.DateTime.Now.TimeOfDay.TotalHours;
        else if (runClock)
            hour += Time.deltaTime * 24f / (Mathf.Max(0.1f, minutesPerDay) * 60f);

        hour = Mathf.Repeat(hour, 24f);
        ApplySky();
    }

    void ApplySky()
    {
        float blend = NightBlend;
        runtimeSky.SetFloat("_Blend", blend);
        runtimeSky.SetFloat("_NightExposure", Mathf.Max(0f, nightExposure));
        RenderSettings.skybox = runtimeSky;
        ApplyCityLighting(blend);
    }

    void CaptureCityLighting()
    {
        activeSun = sun != null ? sun : RenderSettings.sun;
        if (activeSun != null)
        {
            daySunIntensity = activeSun.intensity;
            daySunColor = activeSun.color;
        }
        dayAmbientColor = RenderSettings.ambientLight;
        dayReflectionIntensity = RenderSettings.reflectionIntensity;
        previousAmbientMode = RenderSettings.ambientMode;
        lightingCaptured = true;
    }

    void ApplyCityLighting(float blend)
    {
        if (!lightingCaptured)
            return;
        if (!dimCityAtNight)
        {
            RestoreCityLighting();
            return;
        }

        float strength = Mathf.Clamp(nightBrightness, 0.2f, 1f);
        float multiplier = Mathf.Lerp(1f, strength, blend);
        if (activeSun != null)
        {
            activeSun.intensity = daySunIntensity * multiplier;
            activeSun.color = Color.Lerp(daySunColor, daySunColor * nightLightTint, blend);
        }

        Color nightAmbient = dayAmbientColor * nightLightTint * strength;
    
        nightAmbient = new Color(Mathf.Max(0.16f, nightAmbient.r),
                                 Mathf.Max(0.19f, nightAmbient.g),
                                 Mathf.Max(0.25f, nightAmbient.b), 1f);
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = Color.Lerp(dayAmbientColor, nightAmbient, blend);
        RenderSettings.reflectionIntensity = dayReflectionIntensity * multiplier;
    }

    void RestoreCityLighting()
    {
        if (!lightingCaptured)
            return;
        if (activeSun != null)
        {
            activeSun.intensity = daySunIntensity;
            activeSun.color = daySunColor;
        }
        RenderSettings.ambientMode = previousAmbientMode;
        RenderSettings.ambientLight = dayAmbientColor;
        RenderSettings.reflectionIntensity = dayReflectionIntensity;
    }

    public static float EvaluateNightBlend(float currentHour, float durationHours)
    {
        float h = Mathf.Repeat(currentHour, 24f);
        float half = Mathf.Clamp(durationHours, 0.1f, 6f) * 0.5f;

        if (h < 6f - half || h >= 18f + half)
            return 1f;
        if (h < 6f + half)
            return 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(6f - half, 6f + half, h));
        if (h < 18f - half)
            return 0f;
        return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(18f - half, 18f + half, h));
    }

    void OnDisable()
    {
        RestoreCityLighting();
        lightingCaptured = false;
        if (runtimeSky == null)
            return;
        if (RenderSettings.skybox == runtimeSky)
            RenderSettings.skybox = previousSky;
        if (Application.isPlaying)
            Destroy(runtimeSky);
        else
            DestroyImmediate(runtimeSky);
        runtimeSky = null;
    }
}
