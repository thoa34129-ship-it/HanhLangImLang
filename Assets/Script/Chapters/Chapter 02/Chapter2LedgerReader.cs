using System.Collections;
using System.Linq;
using UnityEngine;

[DefaultExecutionOrder(400)]
[RequireComponent(typeof(BoxCollider))]
public class Chapter2LedgerReader : MonoBehaviour, IWorldInteraction
{
    public static Chapter2LedgerReader Active { get; private set; }
    public static bool AnyReading => Active != null;
    public bool IsReading => Active == this;
    public int CurrentSpread { get; private set; }
    public bool IsAnimating { get; private set; }

    [Header("Cuốn sổ trong thùng")]
    public Chapter2EvidenceBox evidenceBox;
    public GameObject worldVisual;
    public GameObject heldModel;
    public float interactDistance = 2.5f;
    [Tooltip("Chỉ dùng trong Editor; vẫn cần mở nắp thùng trước.")]
    public bool testWithoutStory;

    [Header("Tư thế đọc, tính bằng mét từ camera")]
    public Vector3 readingPosition = new Vector3(-0.04f, -0.09f, 0.48f);
    public Vector3 readingEuler = new Vector3(75f, 180f, 0f);
    [Range(0.5f, 1.5f)] public float heldScale = 1f;
    public float liftDuration = 0.65f;
    public float coverDuration = 0.7f;

    [Header("Âm thanh, có thể bổ sung sau")]
    public AudioClip pickupSound;
    public AudioClip openSound;
    public AudioClip pageSound;
    public AudioClip closeSound;

    [Header("Lâm suy nghĩ sau khi đọc xong sổ")]
    [TextArea(2, 5)]
    public string afterReadThought = "";

    private static readonly string[] Translations =
 {
    "Mikhail S. — Căn hộ 408\n14/11/1998 — 23:14",
    "Anya K. — Căn hộ 405\n15/11/1998 — 01:20"
};

    private Collider hitbox;
    private Camera view;
    private PlayerMovement movement;
    private FirstPersonCamera look;
    private bool movementEnabled;
    private bool lookEnabled;
    private GameObject held;
    private Transform hinge;
    private Quaternion closedRotation;
    private PlayerLedgerLeftHandPose hand;
    private Renderer[] worldRenderers;
    private bool[] rendererStates;
    private bool hitboxEnabled;
    private bool ownsCue;
    private AudioSource audioSource;
    private Coroutine sequence;
    private float acceptInputAt;
    private bool completed;
    private OpeningGuidance guidance;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetSession() { Active = null; }

    private void Awake()
    {
        hitbox = GetComponent<BoxCollider>();
        hitbox.isTrigger = true;
        audioSource = GetComponent<AudioSource>();
        if (audioSource == null)
        {
            audioSource = gameObject.AddComponent<AudioSource>();
            GameSettings.Route(audioSource, GameSettings.Channel.Effects);
        }
        audioSource.playOnAwake = false;
        audioSource.spatialBlend = 1f;
        audioSource.maxDistance = 5f;
        ShowSpread(worldVisual, 0);
    }

    private void OnEnable() { WorldInteractionRegistry.Register(this); }
    private void OnDisable()
    {
        WorldInteractionRegistry.Unregister(this);
        if (IsReading) { StopAllCoroutines(); Cleanup(); }
    }

    public int InteractionPriority => 180;
    public Vector3 InteractionPosition => hitbox != null ? hitbox.bounds.center : transform.position;
    public string GetInteractionText() => "Cầm cuốn sổ của Galina";

    private Camera ResolveCamera()
    {
        var player = ApartmentSceneTraveller.Instance;
        return player != null ? player.PlayerCamera : Camera.main;
    }

    public bool CanInteract()
    {
        if (AnyReading || PauseMenuController.InputBlocked || NPCDialogue.AnyDialogueActive ||
            evidenceBox == null || !evidenceBox.IsOpen || worldVisual == null || heldModel == null ||
            hitbox == null || !hitbox.enabled) return false;
        var p = Chapter2Progress.Instance;
        bool allowed = p != null && p.GalinaBoxOpened &&
            (p.Step == Chapter2Progress.StoryStep.ReadGalinaLedger || p.HasReadGalinaLedger);
        if (!allowed && !(Application.isEditor && testWithoutStory)) return false;
        var camera = ResolveCamera();
        if (camera == null) return false;
        // The opened carton rim belongs to this interaction; walls and shelves still occlude it.
        var pull = evidenceBox.GetComponent<Chapter2BoxPull>();
        var hits = Physics.SphereCastAll(camera.transform.position, 0.025f, camera.transform.forward,
            interactDistance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide)
            .OrderBy(h => h.distance);
        foreach (var hit in hits)
        {
            if (hit.collider == hitbox) return true;
            var t = hit.collider.transform;
            var player = ApartmentSceneTraveller.Instance;
            if (player != null && (t == player.transform || t.IsChildOf(player.transform))) continue;
            if (pull != null && pull.boxBody != null &&
                (t == pull.boxBody || t.IsChildOf(pull.boxBody))) continue;
            if (evidenceBox.flapA != null && t == evidenceBox.flapA.mesh) continue;
            if (evidenceBox.flapB != null && t == evidenceBox.flapB.mesh) continue;
            return false;
        }
        return false;
    }

    public void Interact()
    {
        if (!CanInteract()) return;
        BeginReading();
    }

    private void BeginReading()
    {
        var player = ApartmentSceneTraveller.Instance;
        view = ResolveCamera();
        guidance = OpeningGuidance.Instance;
        if (player == null || view == null || guidance == null) return;
        movement = player.GetComponent<PlayerMovement>();
        look = player.GetComponentInChildren<FirstPersonCamera>(true);
        if (movement == null || look == null || !movement.enabled || !look.enabled) return;
        held = Instantiate(heldModel);
        held.name = "GalinaLedger_InHand";
        hinge = FindPart(held, "OpeningHinge");
        if (hinge == null)
        {
            Destroy(held);
            held = null;
            Debug.LogError("Cuốn sổ thiếu OpeningHinge.", this);
            return;
        }
        closedRotation = hinge.localRotation;
        foreach (var c in held.GetComponentsInChildren<Collider>(true)) c.enabled = false;
        foreach (var a in held.GetComponentsInChildren<Animator>(true)) a.enabled = false;
        foreach (var t in held.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = 2;
        foreach (var r in held.GetComponentsInChildren<Renderer>(true))
        {
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
        }
        held.transform.SetPositionAndRotation(worldVisual.transform.position, worldVisual.transform.rotation);
        held.transform.localScale = Vector3.one * heldScale;
        ShowSpread(held, 0);
        worldRenderers = worldVisual.GetComponentsInChildren<Renderer>(true);
        rendererStates = worldRenderers.Select(r => r.enabled).ToArray();
        foreach (var r in worldRenderers) r.enabled = false;
        hitboxEnabled = hitbox.enabled;
        hitbox.enabled = false;
        movementEnabled = movement.enabled;
        lookEnabled = look.enabled;
        Active = this;
        completed = false;
        CurrentSpread = 0;
        movement.enabled = false;
        look.enabled = false;
        hand = player.GetComponent<PlayerLedgerLeftHandPose>();
        if (hand == null) hand = player.gameObject.AddComponent<PlayerLedgerLeftHandPose>();
        hand.SetTarget(FindPart(held, "LeftHandGrip"));
        var fillObject = new GameObject("LedgerReadingFill");
        fillObject.transform.SetParent(held.transform, false);
        fillObject.transform.localPosition = new Vector3(0, 0.15f, 0);
        var fill = fillObject.AddComponent<Light>();
        fill.type = LightType.Point;
        fill.range = 0.6f;
        fill.intensity = 0.65f;
        fill.color = new Color(1f, 0.91f, 0.76f);
        fill.cullingMask = (1 << 2) | (1 << player.gameObject.layer);
        fill.shadows = LightShadows.None;
        Play(pickupSound);
        PlayerInteractor.ConsumeThisFrame();
        sequence = StartCoroutine(OpenSequence());
    }

    private Vector3 ReadPosition => view.transform.TransformPoint(Vector3.zero) +
        view.transform.right * readingPosition.x + view.transform.up * readingPosition.y +
        view.transform.forward * readingPosition.z;
    private Quaternion ReadRotation => view.transform.rotation * Quaternion.Euler(readingEuler);

    private IEnumerator OpenSequence()
    {
        IsAnimating = true;
        var startPosition = held.transform.position;
        var startRotation = held.transform.rotation;
        float elapsed = 0;
        while (elapsed < Mathf.Max(0.1f, liftDuration))
        {
            if (!PauseMenuController.InputBlocked)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.SmoothStep(0, 1, elapsed / Mathf.Max(0.1f, liftDuration));
                held.transform.SetPositionAndRotation(Vector3.Lerp(startPosition, ReadPosition, t),
                    Quaternion.Slerp(startRotation, ReadRotation, t));
            }
            yield return null;
        }
        Play(openSound);
        yield return TurnCover(true);
        IsAnimating = false;
        DisplayTranslation();
        acceptInputAt = Time.unscaledTime + 0.25f;
        sequence = null;
    }

    private IEnumerator TurnCover(bool open)
    {
        float elapsed = 0f;
        float duration = Mathf.Max(0.1f, coverDuration);

        // Chỉ định chiều quay để bìa nâng lên khi mở.
        float fromAngle = open ? 180f : 0f;
        float toAngle = open ? 0f : 180f;

        while (elapsed < duration)
        {
            if (!PauseMenuController.InputBlocked)
            {
                elapsed += Time.deltaTime;

                float t = Mathf.SmoothStep(
                    0f, 1f,
                    Mathf.Clamp01(elapsed / duration));

                float angle = Mathf.Lerp(fromAngle, toAngle, t);

                hinge.localRotation =
                    Quaternion.AngleAxis(angle, Vector3.forward);
            }

            yield return null;
        }

        hinge.localRotation = open
            ? Quaternion.identity
            : closedRotation;
    }

    private void Update()
    {
        if (!IsReading || IsAnimating || PauseMenuController.InputBlocked || Time.timeScale <= 0f ||
            Time.unscaledTime < acceptInputAt) return;
        if (Input.GetKeyDown(KeyCode.Q)) { ReturnBook(false); return; }
        if (Input.GetKeyDown(KeyCode.E) || Input.GetKeyDown(KeyCode.Space)) AdvancePage();
    }

    private void LateUpdate()
    {
        if (IsReading && held != null && view != null && !IsAnimating)
            held.transform.SetPositionAndRotation(ReadPosition, ReadRotation);
    }

    public void AdvancePage()
    {
        if (!IsReading || IsAnimating || PauseMenuController.InputBlocked || Time.timeScale <= 0f) return;
        PlayerInteractor.ConsumeThisFrame();
        if (CurrentSpread + 1 >= Translations.Length) { ReturnBook(true); return; }
        CurrentSpread++;
        ShowSpread(held, CurrentSpread);
        Play(pageSound);
        DisplayTranslation();
        acceptInputAt = Time.unscaledTime + 0.25f;
    }

    public void ReturnBook(bool finishReading)
    {
        if (!IsReading || IsAnimating || PauseMenuController.InputBlocked || Time.timeScale <= 0f) return;
        completed = finishReading && CurrentSpread == Translations.Length - 1;
        PlayerInteractor.ConsumeThisFrame();
        sequence = StartCoroutine(CloseSequence());
    }

    private IEnumerator CloseSequence()
    {
        IsAnimating = true;
        if (ownsCue && guidance != null) guidance.HideCue();
        ownsCue = false;
        Play(closeSound);
        yield return TurnCover(false);
        var story = Chapter2Progress.Instance;
        bool storyRead = completed && !(Application.isEditor && testWithoutStory);
        if (storyRead && story != null && !story.HasReadGalinaLedger &&
            story.Step == Chapter2Progress.StoryStep.ReadGalinaLedger)
            yield return Chapter2EvidenceReadingCue.Show(
                guidance, afterReadThought, owned => ownsCue = owned);
        var startPosition = held.transform.position;
        var startRotation = held.transform.rotation;
        float elapsed = 0;
        while (elapsed < Mathf.Max(0.1f, liftDuration))
        {
            if (!PauseMenuController.InputBlocked)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.SmoothStep(0, 1, elapsed / Mathf.Max(0.1f, liftDuration));
                held.transform.SetPositionAndRotation(Vector3.Lerp(startPosition, worldVisual.transform.position, t),
                    Quaternion.Slerp(startRotation, worldVisual.transform.rotation, t));
            }
            yield return null;
        }
        bool finish = completed;
        Cleanup();
        if (finish && !(Application.isEditor && testWithoutStory) &&
            Chapter2Progress.Instance != null)
            Chapter2Progress.Instance.MarkGalinaLedgerRead();
    }

    private void DisplayTranslation()
    {
        ownsCue = guidance != null && guidance.TryShowThought(Translations[CurrentSpread], 4f, true, true);
        if (!ownsCue) return;
        guidance.speakerText.text = "SỔ GALINA — " + (CurrentSpread + 1) + "/2";
        if (guidance.continueHint != null)
            guidance.continueHint.text = CurrentSpread == 0
                ? "[E / Space] Trang tiếp    [Q] Đặt lại"
                : "[E / Space] Đọc xong, đặt lại    [Q] Đặt lại";
    }

    private void Cleanup()
    {
        if (ownsCue && guidance != null) guidance.HideCue();
        ownsCue = false;
        if (hand != null) hand.SetTarget(null);
        if (held != null) Destroy(held);
        held = null;
        if (worldRenderers != null)
            for (int i = 0; i < worldRenderers.Length; i++)
                if (worldRenderers[i] != null) worldRenderers[i].enabled = rendererStates[i];
        if (hitbox != null) hitbox.enabled = hitboxEnabled;
        if (movement != null) movement.enabled = movementEnabled;
        if (look != null) look.enabled = lookEnabled;
        if (Active == this) Active = null;
        IsAnimating = false;
        sequence = null;
        PlayerInteractor.ConsumeThisFrame();
    }

    private void Play(AudioClip clip)
    {
        if (clip != null && audioSource != null) audioSource.PlayOneShot(clip);
    }

    private static Transform FindPart(GameObject root, string name)
    {
        return root == null ? null : root.GetComponentsInChildren<Transform>(true)
            .FirstOrDefault(t => t.name == name);
    }

    private static void ShowSpread(GameObject root, int spread)
    {
        if (root == null) return;
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
        {
            if (t.name.StartsWith("PageLeft_") || t.name.StartsWith("PageRight_"))
                t.gameObject.SetActive(t.name.EndsWith((spread + 1).ToString("00")));
        }
    }
}
