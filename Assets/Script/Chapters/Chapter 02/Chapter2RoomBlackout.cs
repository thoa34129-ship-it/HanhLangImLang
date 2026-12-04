using System.Collections;
using TMPro;
using UnityEngine;

[RequireComponent(typeof(BoxCollider))]
public class Chapter2RoomBlackout : MonoBehaviour
{
    public CanvasGroup fade;
    public TMP_Text timeTitle;

    [Header("Điểm nhìn ngồi và điểm đứng cạnh ghế")]
    public Transform studySeatView;
    public Transform studyStandPoint;

    public float cameraMoveDuration = 0.9f;
    public float studyDuration = 5f;

    [Header("Màn hình laptop và ánh sáng hắt")]
    public GameObject laptopScreenGlow;
    public Light laptopScreenLight;

    [Header("Chỉ các công tắc bên trong phòng 403")]
    public LightSwitch[] roomSwitches;
    public LightSwitch workLight;

    [Header("Âm thanh mất điện, nếu có")]
    public AudioSource blackoutAudio;

    private bool busy;
    private bool powerApplied;
    private bool powerRestoredApplied;
    private bool controlsLocked;

    private ApartmentSceneTraveller player;
    private PlayerMovement movement;
    private FirstPersonCamera look;

    private bool previousMovement;
    private bool previousLook;

    private Transform cameraTransform;
    private Vector3 cameraLocalPosition;
    private Quaternion cameraLocalRotation;

    private Renderer[] bodyRenderers;
    private bool[] rendererStates;

    private void Awake()
    {
        GetComponent<BoxCollider>().isTrigger = true;
        SetLaptopScreen(false);
    }

    private void Update()
    {
        if (PauseMenuController.InputBlocked)
            return;

        var progress = Chapter2Progress.Instance;

        if (progress == null)
            return;

        if (progress.PowerIsOut && !powerApplied)
        {
            ApplyBlackout();

            // Laptop vẫn dùng pin khi điện phòng mất.
            SetLaptopScreen(true);
        }

        if (progress.HasRestoredFloorPower &&
            !powerRestoredApplied)
        {
            powerRestoredApplied = true;
            powerApplied = false;

            if (roomSwitches == null)
                return;

            foreach (var lightSwitch in roomSwitches)
            {
                if (lightSwitch == null)
                    continue;

                lightSwitch.enabled = true;

                lightSwitch.SetOnFromStory(
                    progress.WasLightOnBeforeBlackout(
                        lightSwitch.switchId));
            }
        }
    }

    public void BeginAfterWork()
    {
        player = ApartmentSceneTraveller.Instance;

        if (!isActiveAndEnabled ||
            busy ||
            !Chapter2Progress.IsActive ||
            !Chapter2Progress.Instance.CanArrangeRoom ||
            !Chapter2Progress.Instance.RoomSetupComplete ||
            player == null ||
            player.IsTravelling ||
            NPCDialogue.AnyDialogueActive)
            return;

        if (fade == null ||
            timeTitle == null ||
            studySeatView == null ||
            studyStandPoint == null ||
            laptopScreenGlow == null ||
            player.PlayerCamera == null)
        {
            Debug.LogError(
                "Gắn Fade, Time Title, Study Seat View, " +
                "Study Stand Point và Laptop Screen Glow.",
                this);
            return;
        }

        movement = player.GetComponent<PlayerMovement>();

        look = player.GetComponentInChildren<FirstPersonCamera>(
            true);

        if (movement == null || look == null)
        {
            Debug.LogError(
                "Player thiếu điều khiển đi hoặc nhìn.",
                this);
            return;
        }
        // Phải gắn công tắc chiếu sáng bàn học.
        if (workLight == null)
        {
            Debug.LogError(
                "Chapter2RoomBlackout: chưa gắn Work Light.",
                this);
            return;
        }

        // Người chơi phải tự bật đèn trước khi học.
        if (!workLight.IsStableOn)
        {
            string message = workLight.IsStarting
                ? "Đợi đèn sáng ổn định rồi mình ngồi học."
                : "Mình cần bật đèn chỗ bàn học trước đã.";

            if (OpeningGuidance.Instance != null)
            {
                OpeningGuidance.Instance.TryShowThought(
                    message, 3f, true);
            }

            return;
        }

        busy = true;
        StartCoroutine(PlayEvening());
    }

    private IEnumerator PlayEvening()
    {
        BeginPresentation();

        try
        {
            // Camera chuyển từ đứng sang góc ngồi.
            yield return MoveCamera(
                studySeatView.position,
                studySeatView.rotation);

            SetLaptopScreen(true);

         

            if (OpeningGuidance.Instance != null)
            {
                OpeningGuidance.Instance.TryShowThought(
                    "Sắp xếp xong rồi. Mình làm nốt bài hôm nay đã.",
                    4f,
                    true);
            }

            yield return PauseClock.WaitRealtime(
                Mathf.Max(4f, studyDuration));

            if (OpeningGuidance.Instance != null)
                OpeningGuidance.Instance.HideCue();

            timeTitle.text = "";

            yield return FadeTo(1f);

            timeTitle.text = "Chiều tối, sau một buổi làm bài";

            yield return PauseClock.WaitRealtime(2.5f);

            var environment =
                FindObjectOfType<FirstNightSequence>();

            if (environment != null)
                environment.ApplyNightEnvironment();

            var clock = FindObjectOfType<DayNightCycle>(true);

            if (clock != null)
            {
                clock.useComputerClock = false;
                clock.runClock = false;
                clock.hour = 20f;
            }

            timeTitle.text = "";

            yield return FadeTo(0f);
            yield return PauseClock.WaitRealtime(1.5f);

            Chapter2Progress.Instance.BeginBlackout();
            ApplyBlackout();

            if (blackoutAudio != null)
                blackoutAudio.Play();

            if (OpeningGuidance.Instance != null)
            {
                OpeningGuidance.Instance.TryShowThought(
                    "Đèn tắt hết rồi… Mình xuống báo chú Lộc xem sao.",
                    5f,
                    true);
            }

            yield return PauseClock.WaitRealtime(1.5f);

            // Lâm đứng lên sau khi mất điện.
            yield return StandUp();
        }
        finally
        {
            RestorePresentation();
            busy = false;
        }

        PlayerInteractor.ConsumeThisFrame();
    }

    private void BeginPresentation()
    {
        cameraTransform = player.PlayerCamera.transform;

        cameraLocalPosition = cameraTransform.localPosition;
        cameraLocalRotation = cameraTransform.localRotation;

        previousMovement = movement.enabled;
        previousLook = look.enabled;

        controlsLocked = true;

        movement.enabled = false;
        look.enabled = false;

        var animator = player.GetComponentInChildren<Animator>();

        if (animator != null)
            animator.SetFloat("Speed", 0f);

        // Ẩn thân đang đứng trong lúc dùng góc nhìn ngồi.
        bodyRenderers =
            player.GetComponentsInChildren<Renderer>(true);

        rendererStates = new bool[bodyRenderers.Length];

        for (int i = 0; i < bodyRenderers.Length; i++)
        {
            rendererStates[i] = bodyRenderers[i].enabled;
            bodyRenderers[i].enabled = false;
        }

        if (InteractionPromptUI.Instance != null)
            InteractionPromptUI.Instance.Hide();
    }

    private IEnumerator MoveCamera(
        Vector3 targetPosition,
        Quaternion targetRotation)
    {
        Vector3 fromPosition = cameraTransform.position;
        Quaternion fromRotation = cameraTransform.rotation;

        float duration = Mathf.Max(0.1f, cameraMoveDuration);
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += PauseClock.DeltaTime;
                
            float t = Mathf.SmoothStep(
                0f,
                1f,
                Mathf.Clamp01(elapsed / duration));

            cameraTransform.SetPositionAndRotation(
                Vector3.Lerp(
                    fromPosition, targetPosition, t),
                Quaternion.Slerp(
                    fromRotation, targetRotation, t));

            yield return null;
        }

        cameraTransform.SetPositionAndRotation(
            targetPosition,
            targetRotation);
    }

    private IEnumerator StandUp()
    {
        Vector3 fromPosition = cameraTransform.position;
        Quaternion fromRotation = cameraTransform.rotation;

        var controller =
            player.GetComponent<CharacterController>();

        bool wasEnabled =
            controller != null && controller.enabled;

        if (controller != null)
            controller.enabled = false;

        player.transform.SetPositionAndRotation(
            studyStandPoint.position,
            studyStandPoint.rotation);

        if (controller != null)
            controller.enabled = wasEnabled;

        Physics.SyncTransforms();

        look.ResetViewForStory();

        Transform parent = cameraTransform.parent;

        Vector3 targetPosition = parent != null
            ? parent.TransformPoint(cameraLocalPosition)
            : cameraLocalPosition;

        Quaternion targetRotation = parent != null
            ? parent.rotation * cameraLocalRotation
            : cameraLocalRotation;

        // Giữ góc ngồi trước khi chuyển lên góc đứng.
        cameraTransform.SetPositionAndRotation(
            fromPosition,
            fromRotation);

        yield return MoveCamera(
            targetPosition,
            targetRotation);
    }

    private IEnumerator FadeTo(float target)
    {
        float from = fade.alpha;
        float elapsed = 0f;

        while (elapsed < 0.8f)
        {
            elapsed += PauseClock.DeltaTime;

            fade.alpha = Mathf.Lerp(
                from,
                target,
                Mathf.Clamp01(elapsed / 0.8f));

            yield return null;
        }

        fade.alpha = target;
    }

    private void SetLaptopScreen(bool on)
    {
        if (laptopScreenGlow != null)
            laptopScreenGlow.SetActive(on);

        if (laptopScreenLight != null)
            laptopScreenLight.enabled = on;
    }

    private void ApplyBlackout()
    {
        powerApplied = true;

        var progress = Chapter2Progress.Instance;

        if (roomSwitches == null)
            return;

        foreach (var lightSwitch in roomSwitches)
        {
            if (lightSwitch == null)
                continue;

            if (progress != null)
            {
                progress.RememberLightBeforeBlackout(
                    lightSwitch.switchId,
                    lightSwitch.isOn);
            }

            lightSwitch.SetOnFromStory(false);
            lightSwitch.enabled = false;
        }
    }

    private void RestorePresentation()
    {
        if (!controlsLocked)
            return;

        controlsLocked = false;

        if (cameraTransform != null)
        {
            cameraTransform.localPosition = cameraLocalPosition;
            cameraTransform.localRotation = cameraLocalRotation;
        }

        if (bodyRenderers != null)
        {
            for (int i = 0; i < bodyRenderers.Length; i++)
            {
                if (bodyRenderers[i] != null)
                    bodyRenderers[i].enabled = rendererStates[i];
            }
        }

        if (movement != null)
            movement.enabled = previousMovement;

        if (look != null)
            look.enabled = previousLook;
    }

    private void OnDisable()
    {
        if (!busy)
            return;

        StopAllCoroutines();
        RestorePresentation();

        if (fade != null)
            fade.alpha = 0f;

        if (timeTitle != null)
            timeTitle.text = "";

        bool powerOut =
            Chapter2Progress.IsActive &&
            Chapter2Progress.Instance.PowerIsOut;

        SetLaptopScreen(powerOut);
        busy = false;
    }
}