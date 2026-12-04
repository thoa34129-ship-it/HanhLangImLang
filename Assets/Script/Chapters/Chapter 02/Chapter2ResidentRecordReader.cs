using System.Collections;
using UnityEngine;
using UnityEngine.Events;

[DefaultExecutionOrder(400)]
[DisallowMultipleComponent]
[RequireComponent(typeof(BoxCollider))]
public class Chapter2ResidentRecordReader : MonoBehaviour, IWorldInteraction
{
    public enum ReadingState { Idle, Lifting, HoldingFolder, PullingPaper, Reading, Returning }
    public enum ResidentRecord { Mikhail408, Anya405, Viktor }
    [SerializeField] private ResidentRecord record;

    public static Chapter2ResidentRecordReader Active { get; private set; }
    public ReadingState State { get; private set; }
    public bool IsReading { get { return Active == this; } }
    public bool HasReadThisSession { get; private set; }

    [Header("References: whole folder, sliding papers, and left-hand grip")]
    public Chapter2FilingDrawer drawer;
    public Transform documentVisual;
    public Transform paperVisual;
    [SerializeField] private Renderer paperPrint;
    [Tooltip("Child of the folder, NOT a child of the sliding papers.")]
    public Transform leftHandGrip;

    [Header("Held folder pose in metres, independent of Player scale")]
    public Vector3 readingPosition = new Vector3(-0.04f, -0.14f, 0.6f);
    public Vector3 readingEuler = new Vector3(0f, 180f, 90f);
    [Range(0.1f, 3f)] public float readingScaleMultiplier = 1f;
    [Min(0.1f)] public float liftDuration = 0.65f;
    [Min(0.1f)] public float interactDistance = 2f;

    [Header("Pull papers UP in camera space, measured in metres")]
    [Min(0.01f)] public float paperPullDistance = 0.25f;
    [Min(0.1f)] public float paperSlideDuration = 0.6f;

    [Header("Vietnamese translation")]
    public string documentTitle = "TỆP HỒ SƠ — CĂN HỘ 408";
    [TextArea(4, 12)]
    public string[] pages =
    {
        "Họ và tên: Sergei Petrov\nCăn hộ: 406\nTrạng thái lưu trong hồ sơ: Đã chuyển đi."
    };
    [Min(1f)] public float charactersPerSecond = 40f;
    [Tooltip("Editor only. The drawer must still be open.")]
    public bool testWithoutStory;

    [Header("Soft light for the held document")]
    public bool useReadingLight = true;
    [Range(0f, 2f)] public float readingLightIntensity = 0.45f;

    [Header("Optional sounds")]
    public AudioSource recordAudio;
    public AudioClip pickupSound;
    public AudioClip paperOutSound;
    public AudioClip paperInSound;
    public AudioClip pageSound;
    public AudioClip returnSound;

    [Header("Lâm đối chiếu sau khi đọc xong hồ sơ")]
    [TextArea(2, 5)]
    public string afterReadThought =
        "Hồ sơ cũng ghi Sergei đã chuyển đi. Nhưng Galina vẫn nghi ngờ chuyện đó. " +
        "Mình cần tìm thêm giấy tờ để đối chiếu.";

    [Header("Optional completion hook - story progress is updated automatically")]
    public UnityEvent onReadCompleted = new UnityEvent();

    public int InteractionPriority { get { return 180; } }
    public Vector3 InteractionPosition
    {
        get { return hitbox != null ? hitbox.bounds.center : transform.position; }
    }

    private BoxCollider hitbox;
    private Camera view;
    private PlayerMovement movement;
    private FirstPersonCamera look;
    private bool movementWasEnabled, lookWasEnabled;
    private OpeningGuidance guidance;
    private PlayerLedgerLeftHandPose hand;
    private Transform originalParent;
    private Vector3 originalPosition, originalScale, heldScale;
    private Quaternion originalRotation;
    private Vector3 paperHome, paperOut;
    private Quaternion paperHomeRotation;
    private Vector3 paperHomeScale;
    private float paperAmount;
    private Collider[] documentColliders;
    private bool[] colliderStates;
    private Transform[] visualParts;
    private int[] originalLayers;
    private Light readingLight;
    private bool hitboxWasEnabled, ownsCue, movingFolder;
    private int pageIndex, pageCharacters;
    private float visibleCharacters, acceptInputAt;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetSession() { Active = null; }

    private void Awake()
    {
        hitbox = GetComponent<BoxCollider>();
        hitbox.isTrigger = true;
        if (recordAudio == null) recordAudio = GetComponent<AudioSource>();
        if (recordAudio != null) recordAudio.playOnAwake = false;
        State = ReadingState.Idle;
        if (!ReferencesValid())
            Debug.LogError("Record reader: assign whole Folder_406, paper Object_6, and a LeftHandGrip on the folder body.", this);
    }

    private bool ReferencesValid()
    {
        return documentVisual != null && documentVisual != transform &&
            documentVisual.IsChildOf(transform) && paperVisual != null &&
            paperVisual != documentVisual && paperVisual.IsChildOf(documentVisual) &&
            leftHandGrip != null && leftHandGrip != paperVisual &&
            leftHandGrip.IsChildOf(documentVisual) && !leftHandGrip.IsChildOf(paperVisual);
    }

    private void OnEnable() { WorldInteractionRegistry.Register(this); }

    private void OnDisable()
    {
        WorldInteractionRegistry.Unregister(this);
        if (!IsReading) return;
        StopAllCoroutines();
        Cleanup();
    }

    private Camera ResolveCamera()
    {
        var player = ApartmentSceneTraveller.Instance;
        return player != null ? player.PlayerCamera : Camera.main;
    }

    private Vector3 ReadPosition
    {
        get
        {
            return view.transform.position + view.transform.right * readingPosition.x +
                view.transform.up * readingPosition.y + view.transform.forward * readingPosition.z;
        }
    }

    private Quaternion ReadRotation
    {
        get { return view.transform.rotation * Quaternion.Euler(readingEuler); }
    }

    public string GetInteractionText() => record == ResidentRecord.Viktor
        ? "Cầm hồ sơ Viktor"
        : "Cầm tệp hồ sơ";

    public bool CanInteract()
    {
        if (Active != null || Chapter2LedgerReader.AnyReading ||
            PauseMenuController.InputBlocked || NPCDialogue.AnyDialogueActive ||
            (record != ResidentRecord.Viktor && (drawer == null || !drawer.IsOpen)) ||
            !ReferencesValid() ||
            hitbox == null || !hitbox.enabled || Time.timeScale <= 0f) return false;

        if (!HasReachedRecord(Chapter2Progress.Instance) &&
            !(Application.isEditor && testWithoutStory))
            return false;

        var camera = ResolveCamera();
        if (camera == null) return false;
        var ray = new Ray(camera.transform.position, camera.transform.forward);
        RaycastHit target;
        if (!hitbox.Raycast(ray, out target, interactDistance)) return false;
        foreach (var blocker in Physics.RaycastAll(ray, target.distance + 0.001f,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            Transform t = blocker.collider.transform;
            if (t.IsChildOf(documentVisual) || t.IsChildOf(camera.transform.root)) continue;
            if (blocker.distance + 0.005f < target.distance) return false;
        }
        return true;
    }

    private bool HasReachedRecord(Chapter2Progress progress)
    {
        if (record == ResidentRecord.Viktor)
            return progress != null && progress.HasMaintenanceKeys &&
                Chapter2Progress.IsViktorArchiveStep(progress.Step) &&
                progress.Step != Chapter2Progress.StoryStep.FindViktorArchive;

        return progress != null && progress.HasReadGalinaLedger &&
            (record != ResidentRecord.Anya405 ||
             progress.Step == Chapter2Progress.StoryStep.CheckOtherResidentRecords ||
             progress.Step == Chapter2Progress.StoryStep.FindMaintenanceHandover ||
             progress.Step == Chapter2Progress.StoryStep.FindMaintenanceKeys ||
             progress.HasMaintenanceKeys);

    }

    public void Interact()
    {
        if (!CanInteract() || pages == null || pages.Length == 0) return;
        foreach (string page in pages)
            if (string.IsNullOrWhiteSpace(page))
            {
                Debug.LogWarning("Record reader: fill every Pages entry before testing.", this);
                return;
            }

        var player = ApartmentSceneTraveller.Instance;
        view = ResolveCamera();
        guidance = OpeningGuidance.Instance;
        if (player == null || view == null || guidance == null) return;
        movement = player.GetComponent<PlayerMovement>();
        look = player.GetComponentInChildren<FirstPersonCamera>(true);
        if (movement == null || look == null || !movement.enabled || !look.enabled) return;
        if (!guidance.TryShowThought("Rút giấy trong tệp để kiểm tra thông tin.", 4f, true, true)) return;
        ownsCue = true;
        guidance.cueText.maxVisibleCharacters = 0;
        guidance.speakerText.text = "";
        if (guidance.continueHint != null) guidance.continueHint.text = "";

        originalParent = documentVisual.parent;
        originalPosition = documentVisual.localPosition;
        originalRotation = documentVisual.localRotation;
        originalScale = documentVisual.localScale;
        paperHome = paperVisual.localPosition;
        paperHomeRotation = paperVisual.localRotation;
        paperHomeScale = paperVisual.localScale;
        paperAmount = 0f;

        documentColliders = documentVisual.GetComponentsInChildren<Collider>(true);
        colliderStates = new bool[documentColliders.Length];
        for (int i = 0; i < documentColliders.Length; i++)
        {
            colliderStates[i] = documentColliders[i].enabled;
            documentColliders[i].enabled = false;
        }
        hitboxWasEnabled = hitbox.enabled;
        hitbox.enabled = false;
        documentVisual.SetParent(null, true);
        heldScale = documentVisual.localScale;
        movementWasEnabled = movement.enabled;
        lookWasEnabled = look.enabled;
        movement.enabled = false;
        look.enabled = false;
        Active = this;
        State = ReadingState.Lifting;
        pageIndex = 0;
        hand = player.GetComponent<PlayerLedgerLeftHandPose>();
        if (hand == null) hand = player.gameObject.AddComponent<PlayerLedgerLeftHandPose>();
        hand.SetTarget(leftHandGrip);
        BeginReadingLight();
        PlayerInteractor.ConsumeThisFrame();
        Play(pickupSound);
        StartCoroutine(LiftSequence());
    }

    private IEnumerator LiftSequence()
    {
        yield return MoveFolder(true);
        ApplyHeldPose();
        State = ReadingState.HoldingFolder;
        guidance.TryShowThought("Rút giấy trong tệp để kiểm tra thông tin.", 4f, true, true);
        guidance.speakerText.text = documentTitle;
        SetHint("[E / Space] Kéo giấy ra    [Q] Đặt lại");
        acceptInputAt = Time.unscaledTime + 0.2f;
    }

    private IEnumerator PullSequence()
    {
        State = ReadingState.PullingPaper;
        HideOwnCue();
        ApplyHeldPose();
        // Convert a world-metre offset to the paper parent's space exactly once.
        paperOut = paperHome + paperVisual.parent.InverseTransformVector(
            view.transform.up * paperPullDistance - view.transform.forward * 0.005f);
        Play(paperOutSound);
        yield return SlidePaper(true);
        if (paperPrint != null) paperPrint.enabled = true;
        State = ReadingState.Reading;
        DisplayPage();
        acceptInputAt = Time.unscaledTime + 0.2f;
    }

    private IEnumerator ReturnSequence(bool completed)
    {
        State = ReadingState.Returning;
        HideOwnCue();
        if (paperPrint != null) paperPrint.enabled = false;
        if (paperAmount > 0f)
        {
            Play(paperInSound);
            yield return SlidePaper(false);
        }
        var story = Chapter2Progress.Instance;
        bool storyRead = completed && !(Application.isEditor && testWithoutStory) &&
            CanAdvanceStory(story);
        if (storyRead)
            yield return Chapter2EvidenceReadingCue.Show(
                guidance, afterReadThought, owned => ownsCue = owned);

        Play(returnSound);
        yield return MoveFolder(false);
        Cleanup();
        if (completed)
        {
            HasReadThisSession = true;
            if (storyRead && story != null)
            {
                if (record == ResidentRecord.Viktor)
                    story.AdvanceViktorArchive(Chapter2Progress.StoryStep.FindViktorFile);
                else if (record == ResidentRecord.Anya405)
                    story.MarkAnyaRecordRead();
                else
                    story.MarkResidentRecord406Read();
            }
            onReadCompleted.Invoke();
        }
    }

    private bool CanAdvanceStory(Chapter2Progress story)
    {
        if (record == ResidentRecord.Viktor)
            return story != null && story.HasMaintenanceKeys &&
                story.Step == Chapter2Progress.StoryStep.FindViktorFile;

        if (story == null || !story.HasReadGalinaLedger)
            return false;

        if (record == ResidentRecord.Anya405)
            return story.HasReadResidentRecord406 &&
                story.Step == Chapter2Progress.StoryStep.CheckOtherResidentRecords;

        return !story.HasReadResidentRecord406 &&
            story.Step == Chapter2Progress.StoryStep.FindResidentRecords;
    }

    private IEnumerator SlidePaper(bool outward)
    {
        float from = paperAmount;
        float target = outward ? 1f : 0f;
        float elapsed = 0f;
        float duration = Mathf.Max(0.1f, paperSlideDuration);
        while (elapsed < duration)
        {
            if (!PauseMenuController.InputBlocked)
            {
                elapsed += Time.deltaTime;
                paperAmount = Mathf.Lerp(from, target,
                    Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / duration)));
                paperVisual.localPosition = Vector3.Lerp(paperHome, paperOut, paperAmount);
            }
            yield return null;
        }
        paperAmount = target;
        paperVisual.localPosition = outward ? paperOut : paperHome;
    }

    private IEnumerator MoveFolder(bool lift)
    {
        movingFolder = true;
        Vector3 from = documentVisual.position;
        Quaternion rotationFrom = documentVisual.rotation;
        Vector3 scaleFrom = documentVisual.localScale;
        float elapsed = 0f;
        float duration = Mathf.Max(0.1f, liftDuration);
        while (elapsed < duration)
        {
            if (!PauseMenuController.InputBlocked)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / duration));
                Vector3 target = lift ? ReadPosition :
                    (originalParent != null ? originalParent.TransformPoint(originalPosition) : originalPosition);
                Quaternion rotation = lift ? ReadRotation :
                    (originalParent != null ? originalParent.rotation * originalRotation : originalRotation);
                documentVisual.SetPositionAndRotation(Vector3.Lerp(from, target, t),
                    Quaternion.Slerp(rotationFrom, rotation, t));
                documentVisual.localScale = Vector3.Lerp(scaleFrom,
                    heldScale * (lift ? readingScaleMultiplier : 1f), t);
            }
            yield return null;
        }
        movingFolder = false;
    }

    private void DisplayPage()
    {
        ownsCue = guidance.TryShowThought(pages[pageIndex], 4f, true, true);
        guidance.speakerText.text = documentTitle + " — " + (pageIndex + 1) + "/" + pages.Length;
        guidance.cueText.ForceMeshUpdate();
        pageCharacters = guidance.cueText.textInfo.characterCount;
        visibleCharacters = 0f;
        RefreshReveal();
    }

    private void RefreshReveal()
    {
        bool typing = visibleCharacters < pageCharacters;
        guidance.UpdateThoughtReveal(Mathf.FloorToInt(visibleCharacters), typing);
        SetHint(typing ? "[E / Space] Hiện hết chữ    [Q] Cất lại" :
            (pageIndex + 1 < pages.Length ? "[E / Space] Trang tiếp    [Q] Cất lại" :
            "[E / Space] Cất giấy và đặt tệp lại    [Q] Cất lại"));
    }

    private void SetHint(string content)
    {
        if (guidance != null && guidance.continueHint != null)
            guidance.continueHint.text = content;
    }

    private void HideOwnCue()
    {
        if (ownsCue && guidance != null) guidance.HideCue();
        ownsCue = false;
    }

    private void Update()
    {
        if (!IsReading || PauseMenuController.InputBlocked || Time.timeScale <= 0f) return;
        if (State != ReadingState.HoldingFolder && State != ReadingState.Reading) return;
        if (State == ReadingState.Reading)
        {
            visibleCharacters = Mathf.Min(pageCharacters,
                visibleCharacters + Time.deltaTime * charactersPerSecond);
            RefreshReveal();
        }
        if (Time.unscaledTime < acceptInputAt) return;
        bool cancel = Input.GetKeyDown(KeyCode.Q);
        bool advance = Input.GetKeyDown(KeyCode.E) || Input.GetKeyDown(KeyCode.Space);
        if (!cancel && !advance) return;
        PlayerInteractor.ConsumeThisFrame();
        acceptInputAt = Time.unscaledTime + 0.2f;
        if (cancel) { StartCoroutine(ReturnSequence(false)); return; }
        if (State == ReadingState.HoldingFolder) { StartCoroutine(PullSequence()); return; }
        if (visibleCharacters < pageCharacters)
        {
            visibleCharacters = pageCharacters;
            RefreshReveal();
            return;
        }
        if (pageIndex + 1 >= pages.Length)
        {
            StartCoroutine(ReturnSequence(true));
            return;
        }
        pageIndex++;
        Play(pageSound);
        DisplayPage();
    }

    private void ApplyHeldPose()
    {
        documentVisual.SetPositionAndRotation(ReadPosition, ReadRotation);
        documentVisual.localScale = heldScale * readingScaleMultiplier;
    }

    private void LateUpdate()
    {
        if (!IsReading || view == null || documentVisual == null) return;
        if (!movingFolder) ApplyHeldPose();
        if (readingLight != null)
        {
            readingLight.transform.position = ReadPosition - view.transform.forward * 0.18f +
                view.transform.up * (0.06f + paperPullDistance * paperAmount * 0.5f);
            readingLight.intensity = readingLightIntensity;
        }
    }

    private void BeginReadingLight()
    {
        if (!useReadingLight) return;
        visualParts = documentVisual.GetComponentsInChildren<Transform>(true);
        originalLayers = new int[visualParts.Length];
        for (int i = 0; i < visualParts.Length; i++)
        {
            originalLayers[i] = visualParts[i].gameObject.layer;
            visualParts[i].gameObject.layer = 2;
        }
        readingLight = new GameObject("ResidentRecord_ReadingLight").AddComponent<Light>();
        readingLight.type = LightType.Point;
        readingLight.range = 0.7f;
        readingLight.intensity = readingLightIntensity;
        readingLight.color = new Color(1f, 0.94f, 0.83f);
        readingLight.shadows = LightShadows.None;
        readingLight.cullingMask = 1 << 2;
    }

    private void Cleanup()
    {
        HideOwnCue();
        if (paperPrint != null) paperPrint.enabled = false;
        if (hand != null) hand.SetTarget(null);
        if (readingLight != null) Destroy(readingLight.gameObject);
        readingLight = null;
        if (visualParts != null)
            for (int i = 0; i < visualParts.Length; i++)
                if (visualParts[i] != null) visualParts[i].gameObject.layer = originalLayers[i];
        visualParts = null;
        originalLayers = null;
        if (paperVisual != null)
        {
            paperVisual.localPosition = paperHome;
            paperVisual.localRotation = paperHomeRotation;
            paperVisual.localScale = paperHomeScale;
        }
        if (documentVisual != null)
        {
            documentVisual.SetParent(originalParent, false);
            documentVisual.localPosition = originalPosition;
            documentVisual.localRotation = originalRotation;
            documentVisual.localScale = originalScale;
        }
        if (documentColliders != null)
            for (int i = 0; i < documentColliders.Length; i++)
                if (documentColliders[i] != null) documentColliders[i].enabled = colliderStates[i];
        if (hitbox != null) hitbox.enabled = hitboxWasEnabled;
        if (movement != null) movement.enabled = movementWasEnabled;
        if (look != null) look.enabled = lookWasEnabled;
        Active = null;
        State = ReadingState.Idle;
        movingFolder = false;
        paperAmount = 0f;
        PlayerInteractor.ConsumeThisFrame();
    }

    private void Play(AudioClip clip)
    {
        if (recordAudio != null && clip != null) recordAudio.PlayOneShot(clip);
    }
}
