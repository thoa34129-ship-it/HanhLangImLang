using System.Collections;
using TMPro;
using UnityEngine;
[DefaultExecutionOrder(600)]
[RequireComponent(typeof(BoxCollider))]
public class Chapter1Ending : MonoBehaviour, IWorldInteraction
{
    public DoorInteractable entranceDoor;

    public CanvasGroup endFade;
    public TMP_Text endTitle;
    public TMP_Text endHint;

    [Header("Điểm nằm và đứng")]
    public Transform sleepView;
    public Transform standPoint;

    [Header("Ánh sáng sáng hôm sau")]
    public FirstNightSequence firstNight;

    public float interactDistance = 2.5f;
    public float standUpDuration = 1.3f;

    public bool IsPlaying { get; private set; }

    // Checkpoint dùng cờ này để cho phép lưu khi điều khiển bị khóa.
    public bool IsCompleteScreen { get; private set; }

    private enum Phase
    {
        Idle,
        Sleeping,
        SaveFailed,
        WaitingToWake,
        GettingUp,
        Finished
    }

    private Phase phase;
    private BoxCollider area;
    private Coroutine routine;
    private bool configured;
    private bool controlsLocked;
    private float acceptWakeAt;

    private ApartmentSceneTraveller player;
    private PlayerMovement movement;
    private FirstPersonCamera look;
    private Transform cameraTransform;

    private bool movementWasEnabled;
    private bool lookWasEnabled;

    private Vector3 cameraLocalPosition;
    private Quaternion cameraLocalRotation;

    private Renderer[] bodyRenderers;
    private bool[] rendererStates;

    private void Awake()
    {
        area = GetComponent<BoxCollider>();
        area.isTrigger = true;
        area.enabled = false;
    }

    private IEnumerator Start()
    {
        while (Chapter1Objectives.Instance == null ||
               ApartmentSceneTraveller.Instance == null ||
               ApartmentSceneTraveller.Instance.IsTravelling ||
               Chapter1Continue.IsLoading)
        {
            yield return null;
        }

        configured =
            entranceDoor != null &&
            endFade != null &&
            endTitle != null &&
            endHint != null &&
            sleepView != null &&
            standPoint != null &&
            firstNight != null;

        if (!configured)
        {
            Debug.LogError(
                "Chapter1Ending: gắn cửa 403, UI, Sleep View, " +
                "Stand Point và First Night.", this);
            yield break;
        }

        ClearTransitionUI();

        // Quay lại tầng 4 trong Chapter 2:
        // không phát lại cảnh thức dậy.
        if (Chapter2Progress.IsActive)
            yield break;

        // Tiếp tục checkpoint đã hoàn thành Chapter 1:
        // chuyển đến sáng hôm sau trên giường.
        if (Chapter1Objectives.Instance.FirstNightStage == 5 &&
            LockControls())
        {
            IsCompleteScreen = true;
            IsPlaying = true;
            phase = Phase.Sleeping;
            routine = StartCoroutine(ShowMorning());
        }
    }

    private void Update()
    {
        if (PauseMenuController.InputBlocked)
            return;
        var progress = Chapter1Objectives.Instance;

        area.enabled =
            configured &&
            phase == Phase.Idle &&
            !Chapter2Progress.IsActive &&
            progress != null &&
            progress.FirstNightStage == 4;

        if (!Input.GetKeyDown(KeyCode.E))
            return;

        if (phase == Phase.SaveFailed)
        {
            PlayerInteractor.ConsumeThisFrame();

            if (SaveChapterEnding())
            {
                IsPlaying = true;
                phase = Phase.Sleeping;
                routine = StartCoroutine(ShowMorning(showCompletion: true));
            }

            return;
        }

        if (phase != Phase.WaitingToWake ||
            Time.unscaledTime < acceptWakeAt)
            return;

        PlayerInteractor.ConsumeThisFrame();

        if (InteractionPromptUI.Instance != null)
            InteractionPromptUI.Instance.Hide();

        phase = Phase.GettingUp;
        IsPlaying = true;
        IsCompleteScreen = false;

        routine = StartCoroutine(GetUp());
    }

    private void LateUpdate()
    {
        if (PauseMenuController.InputBlocked)
            return;

        if (phase != Phase.WaitingToWake ||
            Time.unscaledTime < acceptWakeAt)
        {
            return;
        }

        if (InteractionPromptUI.Instance != null)
        {
            InteractionPromptUI.Instance.Show(
                "Dậy khỏi giường",
                KeyCode.E);
        }
    }
    public bool CanInteract()
    {
        var progress = Chapter1Objectives.Instance;
        var traveller = ApartmentSceneTraveller.Instance;

        if (!configured ||
            phase != Phase.Idle ||
            !area.enabled ||
            Chapter2Progress.IsActive ||
            progress == null ||
            progress.FirstNightStage != 4 ||
            traveller == null ||
            traveller.IsTravelling ||
            traveller.PlayerCamera == null ||
            Chapter1Continue.IsLoading ||
            !entranceDoor.IsFullyClosed)
        {
            return false;
        }

        Transform camera = traveller.PlayerCamera.transform;
        Vector3 target = area.bounds.ClosestPoint(camera.position);
        Vector3 direction = target - camera.position;

        if (direction.sqrMagnitude >
            interactDistance * interactDistance)
            return false;

        if (direction.sqrMagnitude > 0.01f &&
            Vector3.Angle(camera.forward, direction) > 75f)
            return false;

        return true;
    }

    public void Interact()
    {
        if (!CanInteract() || !LockControls())
            return;

        phase = Phase.Sleeping;
        IsPlaying = true;
        routine = StartCoroutine(SleepUntilMorning());
    }

    private bool LockControls()
    {
        if (controlsLocked)
            return true;

        player = ApartmentSceneTraveller.Instance;

        if (player == null || player.PlayerCamera == null)
            return false;

        movement = player.GetComponent<PlayerMovement>();
        look = player.GetComponentInChildren<FirstPersonCamera>();

        if (movement == null || look == null)
            return false;

        cameraTransform = player.PlayerCamera.transform;

        movementWasEnabled = movement.enabled;
        lookWasEnabled = look.enabled;

        cameraLocalPosition = cameraTransform.localPosition;
        cameraLocalRotation = cameraTransform.localRotation;

        bodyRenderers = player.GetComponentsInChildren<Renderer>(true);
        rendererStates = new bool[bodyRenderers.Length];

        for (int i = 0; i < bodyRenderers.Length; i++)
            rendererStates[i] = bodyRenderers[i].enabled;

        movement.enabled = false;
        look.enabled = false;
        controlsLocked = true;

        var animator = player.GetComponentInChildren<Animator>();

        if (animator != null)
            animator.SetFloat("Speed", 0f);

        if (OpeningGuidance.Instance != null)
            OpeningGuidance.Instance.HideCue();

        if (InteractionPromptUI.Instance != null)
            InteractionPromptUI.Instance.Hide();

        PlayerInteractor.ConsumeThisFrame();
        return true;
    }

    private IEnumerator SleepUntilMorning()
    {
        Chapter1Objectives.Instance.SetGuidance("");

        if (OpeningGuidance.Instance != null)
        {
            OpeningGuidance.Instance.TryShowThought(
                "Khóa cửa rồi… Đêm nay mình không ra ngoài nữa. " +
                "Sáng phải hỏi chú Lộc cho rõ.",
                4f, true);
        }

        yield return PauseClock.WaitRealtime(4f);

        if (OpeningGuidance.Instance != null)
            OpeningGuidance.Instance.HideCue();

        yield return FadeTo(1f);

        MovePlayerToStandPoint();

        // Tắt đèn phòng khi Lâm cố ngủ lại.
        foreach (var lightSwitch in firstNight.roomSwitches)
        {
            if (lightSwitch != null)
                lightSwitch.SetOnFromStory(false);
        }

        // Lưu khi Player đang ở vị trí đứng hợp lệ,
        // trước khi đưa camera vào tư thế nằm.
        IsPlaying = false;
        IsCompleteScreen = true;

        Chapter1Objectives.Instance.CompleteChapter1();

        if (!SaveChapterEnding())
        {
            phase = Phase.SaveFailed;
            routine = null;
            yield break;
        }

        IsPlaying = true;
        yield return ShowMorning(showCompletion: true);
    }

    private bool SaveChapterEnding()
    {
        if (Chapter1Continue.IsReplay) return true;

        var checkpoint = FindObjectOfType<Chapter1Checkpoint>();

        if (checkpoint != null)
            checkpoint.WriteCheckpoint();

        bool saved =
            Chapter1Checkpoint.TryRead(out var data) &&
            data.checkpointId == "chapter1_complete";

        if (!saved)
        {
            endTitle.text = "Chưa lưu được tiến độ";
            endHint.text = "[E] Thử lưu lại — kiểm tra Console";
            return false;
        }

        return true;
    }

    private IEnumerator ShowMorning(bool showCompletion = false)
    {
        endFade.alpha = 1f;
        endTitle.text = showCompletion ? "Hoàn thành Chương 1" : "";
        endHint.text = "";

        MovePlayerToStandPoint();

        foreach (var renderer in bodyRenderers)
        {
            if (renderer != null)
                renderer.enabled = false;
        }

        cameraTransform.SetPositionAndRotation(
            sleepView.position, sleepView.rotation);

        yield return PauseClock.WaitRealtime(showCompletion ? 2.5f : 1.5f);

        endTitle.text = "Chương 2\n<size=72%>Sáng hôm sau</size>";

        Chapter2Progress.BeginChapter();

        // Lâm đã tắt đèn trước khi ngủ.
        // Áp dụng cả khi chơi tiếp từ checkpoint cũ.
        if (firstNight.roomSwitches != null)
        {
            foreach (var lightSwitch in firstNight.roomSwitches)
            {
                if (lightSwitch != null)
                    lightSwitch.SetOnFromStory(false);
            }
        }

        // Chỉ chuyển ánh sáng môi trường sang ban ngày.
        firstNight.PrepareMorningEnvironment();

        // Chưa giao mục tiêu đi lại khi Lâm còn nằm.
        Chapter1Objectives.Instance.SetGuidance("");

        yield return PauseClock.WaitRealtime(2f);

        endTitle.text = "";
        yield return FadeTo(0f);

        if (OpeningGuidance.Instance != null)
        {
            OpeningGuidance.Instance.TryShowThought(
                "Gần sáng mình mới chợp mắt được… " +
"Người phụ nữ đêm qua là ai? Sao cô ấy lại biến mất như vậy?",
                4f, true);
        }

        IsPlaying = false;
        IsCompleteScreen = true;
        phase = Phase.WaitingToWake;
        acceptWakeAt = Time.unscaledTime + 0.3f;
        routine = null;
    }

    private IEnumerator GetUp()
    {
        if (OpeningGuidance.Instance != null)
            OpeningGuidance.Instance.HideCue();

        Vector3 fromPosition = cameraTransform.position;
        Quaternion fromRotation = cameraTransform.rotation;

        look.ResetViewForStory();

        Vector3 targetPosition =
            cameraTransform.parent.TransformPoint(cameraLocalPosition);

        Quaternion targetRotation =
            cameraTransform.parent.rotation * cameraLocalRotation;

        cameraTransform.SetPositionAndRotation(
            fromPosition, fromRotation);

        float duration = Mathf.Max(0.1f, standUpDuration);
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += PauseClock.DeltaTime;

            float t = Mathf.SmoothStep(
                0f, 1f, Mathf.Clamp01(elapsed / duration));

            cameraTransform.SetPositionAndRotation(
                Vector3.Lerp(fromPosition, targetPosition, t),
                Quaternion.Slerp(fromRotation, targetRotation, t));

            yield return null;
        }

        RestoreCameraAndBody();
        ReleaseControls();

        phase = Phase.Finished;
        IsPlaying = false;
        routine = null;

        Chapter2Progress.Instance.RefreshObjective();

        if (OpeningGuidance.Instance != null)
        {
            OpeningGuidance.Instance.TryShowThought(
                "Chú Lộc chắc biết người sống ở tầng này. " +
    "Mình phải xuống hỏi chú ấy về chuyện đêm qua.",
    6f, true);
        }

        PlayerInteractor.ConsumeThisFrame();
    }

    private void MovePlayerToStandPoint()
    {
        var controller = player.GetComponent<CharacterController>();
        bool wasEnabled = controller != null && controller.enabled;

        if (controller != null)
            controller.enabled = false;

        player.transform.SetPositionAndRotation(
            standPoint.position, standPoint.rotation);

        if (controller != null)
            controller.enabled = wasEnabled;

        Physics.SyncTransforms();
    }

    private IEnumerator FadeTo(float target)
    {
        float from = endFade.alpha;
        float elapsed = 0f;

        while (elapsed < 1f)
        {
            elapsed += PauseClock.DeltaTime;

            endFade.alpha = Mathf.Lerp(
                from, target, Mathf.Clamp01(elapsed));

            yield return null;
        }

        endFade.alpha = target;
    }

    private void RestoreCameraAndBody()
    {
        if (cameraTransform != null)
        {
            cameraTransform.localPosition = cameraLocalPosition;
            cameraTransform.localRotation = cameraLocalRotation;
        }

        if (bodyRenderers == null)
            return;

        for (int i = 0; i < bodyRenderers.Length; i++)
        {
            if (bodyRenderers[i] != null)
                bodyRenderers[i].enabled = rendererStates[i];
        }
    }

    private void ReleaseControls()
    {
        if (!controlsLocked)
            return;

        controlsLocked = false;

        if (player != null && !player.IsTravelling)
        {
            if (movement != null)
                movement.enabled = movementWasEnabled;

            if (look != null)
                look.enabled = lookWasEnabled;
        }

        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    private void ClearTransitionUI()
    {
        endFade.alpha = 0f;
        endFade.interactable = false;
        endFade.blocksRaycasts = false;
        endTitle.text = "";
        endHint.text = "";
    }

    public string GetInteractionText() => "Cố nghỉ đến sáng";
    public int InteractionPriority => 110;
    public Vector3 InteractionPosition => area.bounds.center;

    private void OnEnable()
    {
        WorldInteractionRegistry.Register(this);
    }

    private void OnDisable()
    {
        WorldInteractionRegistry.Unregister(this);

        if (routine != null)
            StopCoroutine(routine);

        routine = null;

        if (controlsLocked)
        {
            RestoreCameraAndBody();
            ReleaseControls();

            if (endFade != null)
                endFade.alpha = 0f;

            if (InteractionPromptUI.Instance != null)
                InteractionPromptUI.Instance.Hide();
        }

        IsPlaying = false;
        IsCompleteScreen = false;
    }
}