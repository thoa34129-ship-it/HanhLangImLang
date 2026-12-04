using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;

public class FirstNightSequence : MonoBehaviour
{
    public void PrepareMorningEnvironment()
    {
        StopSounds();

        var clock = FindObjectOfType<DayNightCycle>(true);

        if (clock != null)
        {
            clock.enabled = false;
            clock.useComputerClock = false;
            clock.runClock = false;
            clock.hour = 8f;

            if (clock.daySky != null)
                RenderSettings.skybox = clock.daySky;
        }

        if (sceneSun != null)
            sceneSun.intensity = 0.4f;

        if (nightFill != null)
            nightFill.enabled = false;

        RenderSettings.ambientMode =
            UnityEngine.Rendering.AmbientMode.Flat;

        RenderSettings.ambientLight =
            new Color(0.3f, 0.31f, 0.33f);
    }
    [Header("Giường")]
    public BedRestInteractable bed;

    [Header("Các công tắc tắt khi đi ngủ")]
    public LightSwitch[] roomSwitches;

    [Header("Ánh sáng ban đêm")]
    public Light sceneSun;
    public Light nightFill;

    [Range(0f, 1f)]
    public float nightSunIntensity = 0.03f;

    public Color nightAmbient =
        new Color(0.12f, 0.14f, 0.18f);

    [Header("Âm thanh sau đầu giường")]
    public AudioSource wallSource;
    public AudioClip dragClip;
    public AudioClip scratchClip;
    public AudioClip singleKnockClip;

    [Header("Bước chân ngoài hành lang")]
    public AudioSource hallSource;
    public AudioClip footstepsClip;

    public bool IsConfigured =>
        wallSource != null &&
        dragClip != null &&
        scratchClip != null &&
        singleKnockClip != null &&
        hallSource != null &&
        footstepsClip != null;
    private IEnumerator Start()
    {
        yield return null;

        var progress = Chapter1Objectives.Instance;

        if (progress == null)
            yield break;

        if (Chapter2Progress.IsActive)
        {
            var step = Chapter2Progress.Instance.Step;

            if (step == Chapter2Progress.StoryStep.AskLocAboutWoman ||
                step == Chapter2Progress.StoryStep.ReturnTo403)
            {
                PrepareMorningEnvironment();
            }
            else
            {
                ApplyNightEnvironment();

                var clock = FindObjectOfType<DayNightCycle>(true);
                if (clock != null)
                    clock.hour = 20f;
            }

            yield break;
        }

        if (progress.FirstNightStage > 0)
            ApplyNightEnvironment();

        if (progress.FirstNightStage == 1)
        {
            while (ApartmentSceneTraveller.Instance == null ||
                   ApartmentSceneTraveller.Instance.IsTravelling)
            {
                yield return null;
            }

            if (bed != null)
                bed.ResumeNight();
        }
        else if (progress.FirstNightStage == 2)
        {
            progress.SetGuidance(
                "Đến cửa chính, lắng nghe tiếng động.");
        }
        else if (progress.FirstNightStage == 3)
        {
            progress.SetGuidance("Ra hành lang kiểm tra.");
        }
    }


    public void BeginNight()
    {
        var progress = Chapter1Objectives.Instance;

        if (progress == null || !progress.HasRested)
            return;

        if (progress.FirstNightStage == 0)
        {
            progress.BeginFirstNight();

            if (roomSwitches != null)
            {
                foreach (var lightSwitch in roomSwitches)
                {
                    if (lightSwitch != null)
                        lightSwitch.SetOnFromStory(false);
                }
            }
        }

        ApplyNightEnvironment();
    }

    public void ApplyNightEnvironment()
    {
        var clock = FindObjectOfType<DayNightCycle>(true);

        if (clock != null)
        {
            clock.useComputerClock = false;
            clock.runClock = false;
            clock.hour = 0.1f;

            if (clock.nightSky != null)
                RenderSettings.skybox = clock.nightSky;
        }

        if (sceneSun != null)
            sceneSun.intensity = nightSunIntensity;

        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = nightAmbient;

        if (nightFill != null)
            nightFill.enabled = true;
    }

    public IEnumerator PlayFromBed(BedRestInteractable owner)
    {
        // Lâm vẫn nhắm mắt.
        yield return PauseClock.WaitRealtime(1f);

        wallSource.Stop();
        wallSource.pitch = 1f;
        wallSource.PlayOneShot(dragClip, 0.65f);

        // Nghe tiếng trước rồi mới mở mắt.
        yield return PauseClock.WaitRealtime(0.7f);

        yield return owner.FadeScreen(1f, 0f);

        // Chờ phần tiếng kéo lê còn lại.
        while (PauseMenuController.InputBlocked || wallSource.isPlaying)
            yield return null;

        ShowThought("Tiếng gì vậy…?", 3f);
        yield return PauseClock.WaitRealtime(3f);

        yield return PlaySound(
            wallSource, scratchClip, 0.7f);

        yield return PauseClock.WaitRealtime(2f);

        for (int i = 0; i < 3; i++)
        {
            yield return PlaySound(
                wallSource, singleKnockClip, 1f);

            if (i < 2)
                yield return PauseClock.WaitRealtime(0.45f);
        }

        ShowThought(
            "Ngay sau đầu mình… Có ai ở phía bên kia à?",
            4f);

        yield return PauseClock.WaitRealtime(4f);
            
        yield return PlaySound(
            hallSource, footstepsClip, 0.7f);

        ShowThought(
            "Có tiếng bước chân ngoài cửa… Mình phải nghe kỹ hơn.",
            4f);

        yield return PauseClock.WaitRealtime(4f);
    }

    private IEnumerator PlaySound(
        AudioSource source, AudioClip clip, float volume)
    {
        source.Stop();
        source.pitch = 1f;
        source.PlayOneShot(clip, volume);

        yield return PauseClock.WaitRealtime(clip.length);
    }

    private void ShowThought(string content, float duration)
    {
        if (OpeningGuidance.Instance != null)
        {
            OpeningGuidance.Instance.TryShowThought(
                content, duration, true);
        }
    }

    public void StopSounds()
    {
        if (wallSource != null)
            wallSource.Stop();

        if (hallSource != null)
            hallSource.Stop();
    }

    private void OnDisable()
    {
        StopSounds();
    }
}