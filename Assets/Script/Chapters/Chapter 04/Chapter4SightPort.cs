using UnityEngine;

[DefaultExecutionOrder(600)]
[DisallowMultipleComponent]
[RequireComponent(typeof(BoxCollider))]
public sealed class Chapter4SightPort : MonoBehaviour, IWorldInteraction
{
    [SerializeField] private Transform cover;
    [SerializeField] private Transform eyePose;
    [SerializeField] private Light viewLight;
    [SerializeField] private Light passageLight;
    [SerializeField] private Chapter4HatchCombination combination;

    private const float CoverTravel = .087f;
    private const float CoverDuration = .32f;
    [SerializeField] private bool leadsTo403 = true;
    [SerializeField] private string hatchLabel;

    private const float ViewFieldOfView = 48f;

    private BoxCollider hitbox;
    private Vector3 closedCoverPosition;
    private float coverProgress;
    private bool inspecting;
    private bool enteringCode;
    private int interactionFrame;
    private bool thoughtShown;
    private Camera view;
    private Vector3 savedPosition;
    private Quaternion savedRotation;
    private float savedFieldOfView;
    private float savedNearClip;
    private PlayerMovement movement;
    private FirstPersonCamera look;
    private Chapter2Flashlight flashlight;

    public int InteractionPriority => 153;
    public Vector3 InteractionPosition => hitbox.bounds.center;

    private void Awake()
    {
        hitbox = GetComponent<BoxCollider>();
        if (cover != null)
            closedCoverPosition = cover.localPosition;
    }

    private void OnEnable() => WorldInteractionRegistry.Register(this);

    private void OnDisable()
    {
        WorldInteractionRegistry.Unregister(this);
        StopInspecting();

        coverProgress = 0f;
        UpdateCover();
    }

    public bool CanInteract()
    {
        return !inspecting && !enteringCode && coverProgress == 0f && cover != null && eyePose != null &&
            Chapter2Progress.Instance?.CanUseTechnicalPassage == true &&
            !PauseMenuController.InputBlocked && !NPCDialogue.AnyDialogueActive &&
            Chapter3ApartmentEvidence.LookingAt(ApartmentSceneTraveller.Instance, hitbox, 1.65f);
    }

    public string GetInteractionText() => combination != null && combination.IsReady && !combination.IsUnlocked
        ? "Xem khóa nắp " + hatchLabel
        : string.IsNullOrEmpty(hatchLabel) ? "Xem qua nắp kiểm tra" : "Mở nắp kiểm tra " + hatchLabel;

    public void Interact()
    {
        if (!CanInteract())
            return;

        var player = ApartmentSceneTraveller.Instance;
        movement = player.GetComponent<PlayerMovement>();
        look = player.GetComponentInChildren<FirstPersonCamera>(true);
        if (movement == null || !movement.enabled || look == null || !look.enabled)
            return;

        view = player.PlayerCamera;
        flashlight = player.GetComponentInChildren<Chapter2Flashlight>(true);
        savedPosition = view.transform.localPosition;
        savedRotation = view.transform.localRotation;
        savedFieldOfView = view.fieldOfView;
        savedNearClip = view.nearClipPlane;

        Chapter2Progress.Instance?.Inventory?.StowOriginalPlan();
        movement.enabled = false;
        look.enabled = false;
        interactionFrame = Time.frameCount;
        enteringCode = combination != null && combination.IsReady && !combination.IsUnlocked;
        inspecting = !enteringCode;
        if (enteringCode) Chapter1Objectives.Instance?.SetEvidenceOverlay(this, true);
    }

    private void LateUpdate()
    {
        if (PauseMenuController.InputBlocked)
            return;

        RestoreSolvedStoryHatch();
        if ((inspecting || enteringCode) && Input.GetKeyDown(KeyCode.Q))
        {
            PlayerInteractor.ConsumeThisFrame();
            StopInspecting();
        }

        if (enteringCode)
        {
            if (combination.IsUnlocked)
            {
                combination.StopReading();
                Chapter1Objectives.Instance?.SetEvidenceOverlay(this, false);
                enteringCode = false;
                inspecting = true;
            }
            else
            {
                combination.Show(view, IsViewLit());
                if (Time.frameCount != interactionFrame) combination.ReadInput();
                return;
            }
        }

        float target = inspecting ? 1f : 0f;
        if (coverProgress != target)
        {
            coverProgress = Mathf.MoveTowards(coverProgress, target,
                PauseClock.DeltaTime / CoverDuration);
            UpdateCover();
        }

        if (!inspecting)
            return;

        InteractionPromptUI.Instance?.Show("Rời ô nhìn", KeyCode.Q);
        if (coverProgress < 1f)
            return;

        view.transform.SetPositionAndRotation(eyePose.position, eyePose.rotation);
        view.fieldOfView = ViewFieldOfView;
        view.nearClipPlane = .018f;

        bool flashlightOn = flashlight != null && flashlight.beam != null &&
            flashlight.beam.isActiveAndEnabled;
        bool lampOn = passageLight != null && passageLight.isActiveAndEnabled;
        if (viewLight != null)
        {
            viewLight.enabled = flashlightOn || lampOn;
            viewLight.intensity = flashlightOn ? 1.25f : .72f;
        }

        if (leadsTo403 && (flashlightOn || lampOn))
            Chapter2Progress.Instance?.Recognize403ThroughSightPort();

        if (!thoughtShown && (flashlightOn || lampOn) && OpeningGuidance.Instance != null)
            thoughtShown = OpeningGuidance.Instance.TryShowThought(
                leadsTo403 ? "Đó là giường của mình... Từ đây có thể nhìn thẳng vào phòng 403." :
                "Sau nắp chỉ có nhánh ống kỹ thuật. Thử theo một nhánh khác.", 4f);
    }

    private bool IsViewLit() =>
        flashlight != null && flashlight.beam != null && flashlight.beam.isActiveAndEnabled ||
        passageLight != null && passageLight.isActiveAndEnabled;

    private void RestoreSolvedStoryHatch()
    {
        // An older checkpoint after the discovery already records that Lâm got inside.
        var story = Chapter2Progress.Instance;
        if (leadsTo403 && combination != null && combination.IsReady && !combination.IsUnlocked &&
            story?.Step is Chapter2Progress.StoryStep.ReadSurveillanceLedger or
                Chapter2Progress.StoryStep.ReturnTo403AtNight or Chapter2Progress.StoryStep.FollowAtticFootsteps or
                Chapter2Progress.StoryStep.ExploreSecretArchive or Chapter2Progress.StoryStep.FinishedStory)
            combination.RestoreUnlocked();
    }

    private void OnGUI()
    {
        if (enteringCode && !PauseMenuController.InputBlocked)
            combination.Draw(hatchLabel, IsViewLit());
    }

    private void UpdateCover()
    {
        if (cover == null)
            return;

        Vector3 offset = Vector3.up * (CoverTravel * Mathf.SmoothStep(0f, 1f, coverProgress));
        cover.localPosition = closedCoverPosition + offset;
    }

    private void StopInspecting()
    {
        if (!inspecting && !enteringCode)
            return;
        inspecting = false;
        enteringCode = false;
        if (combination != null) combination.StopReading();
        Chapter1Objectives.Instance?.SetEvidenceOverlay(this, false);
        if (view != null)
        {
            view.transform.localPosition = savedPosition;
            view.transform.localRotation = savedRotation;
            view.fieldOfView = savedFieldOfView;
            view.nearClipPlane = savedNearClip;
        }

        if (viewLight != null)
            viewLight.enabled = false;
        if (look != null)
            look.enabled = true;
        if (movement != null)
            movement.enabled = true;

        InteractionPromptUI.Instance?.Hide();
        view = null;
        flashlight = null;
    }
}