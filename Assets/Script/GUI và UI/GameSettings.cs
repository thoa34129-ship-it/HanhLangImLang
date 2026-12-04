using System;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.SceneManagement;

public static class GameSettings
{
    internal enum Channel { Master, Music, Effects }
    private const string Prefix = "HLIL.Settings.";
    private static readonly string[] volumes = { "MasterVolume", "MusicVolume", "EffectsVolume" };
    private static AudioMixer mixer;
    private static AudioMixerGroup music, effects;

    public static float MouseMultiplier { get; private set; } = 1f;
    public static float Brightness { get; private set; } = 0f;
    public static bool LargeSubtitles { get; private set; }
    internal static event Action SubtitleSizeChanged;
    internal static event Action BrightnessChanged;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Initialize()
    {
        mixer = Resources.Load<AudioMixer>("Audio/SettingsMix");
        music = FindGroup("Music");
        effects = FindGroup("Effects");
        MouseMultiplier = Mathf.Clamp(PlayerPrefs.GetFloat(Prefix + "Mouse", 1), .3f, 2f);
        Brightness = Mathf.Clamp(PlayerPrefs.GetFloat(Prefix + "Brightness"), -.35f, 1f);
        LargeSubtitles = PlayerPrefs.GetInt(Prefix + "LargeText") != 0;
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private static AudioMixerGroup FindGroup(string name) =>
        mixer == null ? null : Array.Find(mixer.FindMatchingGroups(name), group => group.name == name);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void ApplyInitialScreen()
    {
        if (Application.isEditor) return;
        var mode = (FullScreenMode)PlayerPrefs.GetInt(Prefix + "Mode", (int)Screen.fullScreenMode);
        if (mode != FullScreenMode.Windowed && mode != FullScreenMode.FullScreenWindow)
            mode = FullScreenMode.FullScreenWindow;
        int width = PlayerPrefs.GetInt(Prefix + "Width");
        int height = PlayerPrefs.GetInt(Prefix + "Height");
        if (width > 0 && height > 0)
            Screen.SetResolution(width, height, mode);
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        foreach (var root in scene.GetRootGameObjects())
        foreach (var source in root.GetComponentsInChildren<AudioSource>(true))
            if (source.outputAudioMixerGroup == null) Route(source, Channel.Effects);

    }

    internal static void ApplySavedVolumes()
    {
        foreach (Channel channel in Enum.GetValues(typeof(Channel))) ApplyVolume(channel, GetVolume(channel));
    }

    internal static void Route(AudioSource source, Channel channel)
    {
        if (source == null) return;
        source.outputAudioMixerGroup = channel == Channel.Music ? music : effects;
    }

    internal static void PlayEffectAt(AudioClip clip, Vector3 position, float volume = 1f)
    {
        if (clip == null) return;
        var owner = new GameObject("One-shot effect");
        owner.transform.position = position;
        var source = owner.AddComponent<AudioSource>();
        Route(source, Channel.Effects);
        source.spatialBlend = 1f;
        source.clip = clip;
        source.volume = volume;
        source.Play();
        UnityEngine.Object.Destroy(owner, clip.length);
    }

    internal static float GetVolume(Channel channel) =>
        Mathf.Clamp01(PlayerPrefs.GetFloat(Prefix + volumes[(int)channel], 1f));

    internal static void SetVolume(Channel channel, float value)
    {
        value = Mathf.Clamp01(value);
        PlayerPrefs.SetFloat(Prefix + volumes[(int)channel], value);
        ApplyVolume(channel, value);
    }

    private static void ApplyVolume(Channel channel, float value)
    {
        if (mixer != null) mixer.SetFloat(volumes[(int)channel],
            value <= .001f ? -80f : 20f * Mathf.Log10(value));
    }

    internal static void SetBrightness(float value)
    {
        Brightness = Mathf.Clamp(value, -.35f, 1f);
        PlayerPrefs.SetFloat(Prefix + "Brightness", Brightness);
        BrightnessChanged?.Invoke();
    }

    internal static void SetMouse(float value)
    {
        MouseMultiplier = Mathf.Clamp(value, .3f, 2f);
        PlayerPrefs.SetFloat(Prefix + "Mouse", MouseMultiplier);
    }

    internal static void SetLargeSubtitles(bool value)
    {
        LargeSubtitles = value;
        PlayerPrefs.SetInt(Prefix + "LargeText", value ? 1 : 0);
        SubtitleSizeChanged?.Invoke();
    }

    internal static void SaveDisplay(int width, int height, FullScreenMode mode)
    {
        PlayerPrefs.SetInt(Prefix + "Width", width);
        PlayerPrefs.SetInt(Prefix + "Height", height);
        PlayerPrefs.SetInt(Prefix + "Mode", (int)mode);
        PlayerPrefs.Save();
    }
}
