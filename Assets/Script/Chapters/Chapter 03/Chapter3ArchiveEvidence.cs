using System.Collections;
using UnityEngine;
using StoryStep = Chapter2Progress.StoryStep;

[DisallowMultipleComponent]
[RequireComponent(typeof(BoxCollider))]
public sealed class Chapter3ArchiveEvidence : MonoBehaviour, IWorldInteraction
{
    [SerializeField] private StoryStep requiredStep = StoryStep.FindViktorArchive;
    [SerializeField] private string prompt;
    [SerializeField] private string title;
    [SerializeField, TextArea(3, 8)] private string content;
    [SerializeField] private Texture2D originalPlan;
    [SerializeField] private Texture2D residentPlan;
    [SerializeField] private Transform heldPhoto;
    [SerializeField] private Transform photoGrip;
    [SerializeField] private Light photoReadingLight;


    private BoxCollider hitbox;
    private OpeningGuidance guidance;
    private PlayerMovement movement;
    private FirstPersonCamera look;
    private PlayerLedgerLeftHandPose photoHand;
    private Vector3 photoRestPosition;
    private Quaternion photoRestRotation;
    private bool photoLifted;
    private bool reading;
    private bool ownsCue;
    private bool originalPlanZoomed;
    private GUIStyle planHintStyle;

    private bool IsOriginalPlan => requiredStep == StoryStep.FindOriginalPlan1982;

    public int InteractionPriority => 165;
    public Vector3 InteractionPosition => hitbox.bounds.center;

    private void Awake() => hitbox = GetComponent<BoxCollider>();
    private void OnEnable() => WorldInteractionRegistry.Register(this);

    private void OnDisable()
    {
        WorldInteractionRegistry.Unregister(this);
        StopAllCoroutines();
        ReleaseControls();
    }

    private bool NeedsPlanInHand => requiredStep == StoryStep.CompareResidentPlan &&
        Chapter2Progress.Instance?.Inventory?.IsOriginalPlanInHand != true;

    public string GetInteractionText() => NeedsPlanInHand ? "Chuẩn bị bản vẽ 1982" : prompt;

    public bool CanInteract()
    {
        var story = Chapter2Progress.Instance;

        if (reading || story == null || !story.HasMaintenanceKeys ||
            !Chapter2Progress.IsViktorArchiveStep(requiredStep) ||
            !Chapter2Progress.IsViktorArchiveStep(story.Step) ||
            (int)story.Step < (int)requiredStep ||
            string.IsNullOrWhiteSpace(content) ||
            PauseMenuController.InputBlocked || NPCDialogue.AnyDialogueActive)
            return false;

        if (IsOriginalPlan && (originalPlan == null || story.Step != requiredStep))
            return false;

        if (requiredStep == StoryStep.CompareResidentPlan &&
            (originalPlan == null || residentPlan == null))
            return false;

        return Chapter3ApartmentEvidence.LookingAt(
            ApartmentSceneTraveller.Instance, hitbox, 2.2f);
    }

    public void Interact()
    {
        if (!CanInteract() || OpeningGuidance.Instance == null)
            return;

        if (NeedsPlanInHand)
        {
            OpeningGuidance.Instance.TryShowThought(
                "Mở túi [Tab], chọn bản vẽ 1982 rồi nhấn [E] để cầm lên.", 4f, true);
            PlayerInteractor.ConsumeThisFrame();
            return;
        }

        var player = ApartmentSceneTraveller.Instance;
        movement = player.GetComponent<PlayerMovement>();
        look = player.GetComponentInChildren<FirstPersonCamera>(true);

        if (movement == null || !movement.enabled || look == null || !look.enabled)
            return;

        guidance = OpeningGuidance.Instance;
        PlayerInteractor.ConsumeThisFrame();
        StartCoroutine(Read(player));
    }

    private IEnumerator Read(ApartmentSceneTraveller player)
    {
        reading = true;
        movement.enabled = false;
        look.enabled = false;

        if (heldPhoto != null)
        {
            photoRestPosition = heldPhoto.localPosition;
            photoRestRotation = heldPhoto.localRotation;
            photoLifted = true;

            if (photoGrip != null)
            {
                photoHand = player.GetComponent<PlayerLedgerLeftHandPose>();
                if (photoHand == null)
                    photoHand = player.gameObject.AddComponent<PlayerLedgerLeftHandPose>();
                photoHand.SetTarget(photoGrip, true);
            }

            if (photoReadingLight != null) photoReadingLight.enabled = true;
            var view = player.PlayerCamera.transform;
            var position = view.position - view.right * 0.035f +
                view.up * 0.035f + view.forward * 0.46f;
            yield return MovePhoto(position, view.rotation);
        }

        bool opened = false;
        yield return Chapter2EvidenceReadingCue.Show(guidance, content, owns =>
        {
            ownsCue = owns;
            opened |= owns;
        }, title, continuePrompt: IsOriginalPlan
            ? "[E / Space] Cất bản vẽ vào túi" : "[E / Space] Tiếp tục");

        if (photoLifted && heldPhoto != null)
        {
            var parent = heldPhoto.parent;
            var position = parent == null ? photoRestPosition : parent.TransformPoint(photoRestPosition);
            var rotation = parent == null ? photoRestRotation : parent.rotation * photoRestRotation;
            yield return MovePhoto(position, rotation);
        }

        ReleaseControls();

        if (!opened || guidance == null || !guidance.isActiveAndEnabled)
            yield break;

        var story = Chapter2Progress.Instance;
        story?.AdvanceViktorArchive(requiredStep);
        if (IsOriginalPlan && story != null && story.Step == StoryStep.CompareResidentPlan)
        {
            guidance.TryShowThought("Mình mang bản này lên đối chiếu với sơ đồ cạnh cầu thang.", 3.5f);
            gameObject.SetActive(false);
        }
    }

    private IEnumerator MovePhoto(Vector3 targetPosition, Quaternion targetRotation)
    {
        const float duration = 0.42f;
        Vector3 startPosition = heldPhoto.position;
        Quaternion startRotation = heldPhoto.rotation;
        float elapsed = 0f;
        while (elapsed < duration && heldPhoto != null)
        {
            if (!PauseMenuController.InputBlocked)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / duration));
                heldPhoto.SetPositionAndRotation(Vector3.Lerp(startPosition, targetPosition, t),
                    Quaternion.Slerp(startRotation, targetRotation, t));
            }
            yield return null;
        }
    }

    private void ReleaseControls()
    {
        if (!reading)
            return;

        if (ownsCue && guidance != null)
            guidance.HideCue();

        if (photoLifted && heldPhoto != null)
        {
            heldPhoto.localPosition = photoRestPosition;
            heldPhoto.localRotation = photoRestRotation;
        }
        if (photoReadingLight != null) photoReadingLight.enabled = false;
        if (photoHand != null) photoHand.SetTarget(null);
        photoHand = null;
        photoLifted = false;

        if (movement != null)
            movement.enabled = true;
        if (look != null)
            look.enabled = true;

        ownsCue = false;
        reading = false;
        originalPlanZoomed = false;
    }

    private void Update()
    {
        if (IsOriginalPlan && !reading &&
            Chapter2Progress.Instance?.HasOriginalPlan == true)
        {
            gameObject.SetActive(false);
            return;
        }

        if (reading && ownsCue && IsOriginalPlan && originalPlan != null &&
            !PauseMenuController.InputBlocked && Time.timeScale > 0f &&
            Input.GetKeyDown(KeyCode.Z))
            originalPlanZoomed = !originalPlanZoomed;
    }

    private void OnGUI()
    {
        if (!reading || !ownsCue || PauseMenuController.InputBlocked || originalPlan == null)
            return;

        float w = Screen.width;
        float h = Screen.height;

        if (IsOriginalPlan)
        {
            DrawOriginalPlan(w, h);
            return;
        }

        if (requiredStep != StoryStep.CompareResidentPlan || residentPlan == null)
            return;

        GUI.DrawTexture(new Rect(w * .06f, h * .08f, w * .42f, h * .58f),
            originalPlan, ScaleMode.ScaleToFit);
        GUI.DrawTexture(new Rect(w * .52f, h * .08f, w * .42f, h * .58f),
            residentPlan, ScaleMode.ScaleToFit);
    }

    private void DrawOriginalPlan(float width, float height)
    {
        // Normalized crop coordinates measured from the top-left of Floor4_1982.png.
        Rect crop = originalPlanZoomed
            ? new Rect(.118f, .214f, .435f, .333f)
            : new Rect(.10f, .064f, .735f, .644f);
        float aspect = originalPlan.width * crop.width / (originalPlan.height * crop.height);
        float pageWidth = Mathf.Min(width * .66f, height * .70f * aspect);
        Rect page = new Rect((width - pageWidth) * .5f, height * .045f,
            pageWidth, pageWidth / aspect);

        Color previous = GUI.color;
        GUI.color = new Color(0.06f, 0.05f, 0.04f, 0.96f);
        GUI.DrawTexture(new Rect(page.x - 5f, page.y - 5f, page.width + 10f,
            page.height + height * .052f), Texture2D.whiteTexture);
        GUI.color = Color.white;
        GUI.DrawTextureWithTexCoords(page, originalPlan,
            new Rect(crop.x, 1f - crop.yMax, crop.width, crop.height));

        if (originalPlanZoomed)
        {
            // The technical passage segment directly behind apartment 403.
            Rect strip = new Rect(
                page.x + page.width * (.290f - crop.x) / crop.width,
                page.y + page.height * (.249f - crop.y) / crop.height,
                page.width * .086f / crop.width,
                page.height * .021f / crop.height);
            GUI.color = new Color(.76f, .34f, .10f, .38f);
            GUI.DrawTexture(strip, Texture2D.whiteTexture);
            GUI.color = Color.white;
        }

        if (planHintStyle == null)
            planHintStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter };
        planHintStyle.fontSize = Mathf.Clamp(Mathf.RoundToInt(height * .022f), 13, 24);
        GUI.Label(new Rect(page.x, page.yMax, page.width, height * .045f),
            originalPlanZoomed ? "[Z] Xem toàn tầng" : "[Z] Xem gần căn 403", planHintStyle);
        GUI.color = previous;
    }
}