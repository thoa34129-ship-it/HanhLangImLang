using System.Collections;
using UnityEngine;
using UnityEngine.Events;

public class BedRestInteractable :
    MonoBehaviour, IWorldInteraction
{
    [Header("Collider của khung giường và nệm")]
    public Collider[] bedColliders;

    [Header("Màn hình đen")]
    public CanvasGroup fadeGroup;

    [Header("Cảnh đêm")]
    public FirstNightSequence firstNight;
    public Transform sleepView;
    public Transform standPoint;

    [Header("Thời gian")]
    public float fadeDuration = 0.8f;
    public float restDuration = 2f;
    public float standUpDuration = 1.2f;

    [Header("Tương tác")]
    public float interactDistance = 2.5f;

    [Header("Sự kiện sau khi đứng dậy hoàn toàn")]
    public UnityEvent onRestCompleted = new UnityEvent();

    public bool IsResting { get; private set; }

    private Coroutine routine;
    private ApartmentSceneTraveller player;
    private PlayerMovement movement;
    private FirstPersonCamera playerLook;
    private Transform cameraTransform;

    private bool movementWasEnabled;
    private bool lookWasEnabled;

    private Vector3 savedCameraPosition;
    private Quaternion savedCameraRotation;
    private Vector3 savedPlayerPosition;
    private Quaternion savedPlayerRotation;

    private Renderer[] bodyRenderers;
    private bool[] rendererStates;

    private bool ResolveFadeGroup()
    {
        var hud = Chapter1Objectives.Instance;

        if (hud == null)
            return false;

        if (fadeGroup != null &&
            fadeGroup.name == "RestFade" &&
            fadeGroup.transform.IsChildOf(hud.transform))
            return true;

        fadeGroup = null;

        foreach (var group in
            hud.GetComponentsInChildren<CanvasGroup>(true))
        {
            if (group.name == "RestFade")
            {
                fadeGroup = group;
                break;
            }
        }

        return fadeGroup != null;
    }

    private void Start()
    {
        if (ResolveFadeGroup())
        {
            fadeGroup.alpha = 0f;
            fadeGroup.blocksRaycasts = false;
            fadeGroup.interactable = false;
        }
    }

    public bool CanInteract()
    {
        var progress = Chapter1Objectives.Instance;
        var traveller = ApartmentSceneTraveller.Instance;

        if (IsResting ||
            progress == null ||
            traveller == null ||
            traveller.IsTravelling ||
            !progress.HasPlacedSuitcase ||
            progress.HasRested ||
            traveller.PlayerCamera == null ||
            bedColliders == null)
            return false;

        Camera camera = traveller.PlayerCamera;

        if (!Physics.Raycast(
            camera.transform.position,
            camera.transform.forward,
            out RaycastHit hit,
            interactDistance,
            Physics.DefaultRaycastLayers,
            QueryTriggerInteraction.Collide))
            return false;

        foreach (var bedCollider in bedColliders)
        {
            if (bedCollider != null &&
                hit.collider == bedCollider)
                return true;
        }

        return false;
    }

    public void Interact()
    {
        if (CanInteract())
            BeginRest();
    }

    // Tiếp tục cảnh nếu quay lại map khi cảnh đêm chưa xong.
    public void ResumeNight()
    {
        var progress = Chapter1Objectives.Instance;

        if (progress != null &&
            progress.FirstNightStage == 1)
            BeginRest();
    }

    private void BeginRest()
    {
        if (IsResting)
            return;

        player = ApartmentSceneTraveller.Instance;

        if (player == null ||
            player.IsTravelling ||
            player.PlayerCamera == null ||
            firstNight == null ||
            !firstNight.IsConfigured ||
            sleepView == null ||
            standPoint == null ||
            !ResolveFadeGroup())
        {
            Debug.LogWarning(
                "BedRestInteractable: kiểm tra First Night, " +
                "Sleep View, Stand Point, RestFade và âm thanh.",
                this);
            return;
        }

        movement = player.GetComponent<PlayerMovement>();
        playerLook =
            player.GetComponentInChildren<FirstPersonCamera>();

        if (movement == null || playerLook == null)
            return;

        cameraTransform = player.PlayerCamera.transform;

        savedCameraPosition = cameraTransform.localPosition;
        savedCameraRotation = cameraTransform.localRotation;
        savedPlayerPosition = player.transform.position;
        savedPlayerRotation = player.transform.rotation;

        movementWasEnabled = movement.enabled;
        lookWasEnabled = playerLook.enabled;

        bodyRenderers =
            player.GetComponentsInChildren<Renderer>(true);

        rendererStates = new bool[bodyRenderers.Length];

        for (int i = 0; i < bodyRenderers.Length; i++)
            rendererStates[i] = bodyRenderers[i].enabled;

        IsResting = true;
        movement.enabled = false;
        playerLook.enabled = false;

        var animator = player.GetComponentInChildren<Animator>();

        if (animator != null)
            animator.SetFloat("Speed", 0f);

        if (InteractionPromptUI.Instance != null)
            InteractionPromptUI.Instance.Hide();

        Chapter1Objectives.Instance.SetGuidance("");

        routine = StartCoroutine(RestScene());
    }

    private IEnumerator RestScene()
    {
        yield return FadeScreen(fadeGroup.alpha, 1f);

        MovePlayer(standPoint.position, standPoint.rotation);

        // Ẩn thân và vật cầm trên tay khi camera đang nằm.
        foreach (var bodyRenderer in bodyRenderers)
        {
            if (bodyRenderer != null)
                bodyRenderer.enabled = false;
        }

        cameraTransform.SetPositionAndRotation(
            sleepView.position, sleepView.rotation);

        var progress = Chapter1Objectives.Instance;

        if (progress.FirstNightStage == 0)
        {
            yield return PauseClock.WaitRealtime(
                Mathf.Max(0.1f, restDuration));

            progress.MarkRested();
        }

        firstNight.BeginNight();

        // Không trả điều khiển trong lúc nghe.
        yield return firstNight.PlayFromBed(this);

        // Chỉ sau khi nghe xong mới mô phỏng đứng dậy.
        Vector3 fromPosition = cameraTransform.position;
        Quaternion fromRotation = cameraTransform.rotation;

        Vector3 targetPosition =
            cameraTransform.parent.TransformPoint(
                savedCameraPosition);

        Quaternion targetRotation =
            cameraTransform.parent.rotation *
            savedCameraRotation;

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

        progress.CompleteWallSounds();

        FinishScene(false);
        routine = null;

        onRestCompleted.Invoke();
        PlayerInteractor.ConsumeThisFrame();
    }

    public IEnumerator FadeScreen(float from, float to)
    {
        float duration = Mathf.Max(0.1f, fadeDuration);
        float elapsed = 0f;

        fadeGroup.alpha = from;

        while (elapsed < duration)
        {
            elapsed += PauseClock.DeltaTime;

            fadeGroup.alpha = Mathf.Lerp(
                from, to, Mathf.Clamp01(elapsed / duration));

            yield return null;
        }

        fadeGroup.alpha = to;
    }

    private void MovePlayer(Vector3 position, Quaternion rotation)
    {
        var controller = player.GetComponent<CharacterController>();
        bool wasEnabled = controller != null && controller.enabled;

        if (controller != null)
            controller.enabled = false;

        player.transform.SetPositionAndRotation(position, rotation);

        if (controller != null)
            controller.enabled = wasEnabled;

        Physics.SyncTransforms();
    }

    private void FinishScene(bool interrupted)
    {
        if (!IsResting)
            return;

        if (cameraTransform != null)
        {
            cameraTransform.localPosition = savedCameraPosition;
            cameraTransform.localRotation = savedCameraRotation;
        }

        for (int i = 0; i < bodyRenderers.Length; i++)
        {
            if (bodyRenderers[i] != null)
                bodyRenderers[i].enabled = rendererStates[i];
        }

        if (player != null && !player.IsTravelling)
        {
            if (interrupted)
                MovePlayer(savedPlayerPosition, savedPlayerRotation);

            if (movement != null)
                movement.enabled = movementWasEnabled;

            if (playerLook != null)
                playerLook.enabled = lookWasEnabled;
        }

        if (fadeGroup != null)
            fadeGroup.alpha = 0f;

        IsResting = false;
    }

    public string GetInteractionText() => "Nghỉ ngơi";
    public int InteractionPriority => 100;

    public Vector3 InteractionPosition =>
        bedColliders != null &&
        bedColliders.Length > 0 &&
        bedColliders[0] != null
            ? bedColliders[0].bounds.center
            : transform.position;

    private void OnEnable()
    {
        WorldInteractionRegistry.Register(this);
    }

    private void OnDisable()
    {
        WorldInteractionRegistry.Unregister(this);

        if (!IsResting)
            return;

        if (routine != null)
            StopCoroutine(routine);

        if (firstNight != null)
            firstNight.StopSounds();

        FinishScene(true);
        routine = null;
    }
}