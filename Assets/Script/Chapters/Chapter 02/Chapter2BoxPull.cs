using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(Chapter2EvidenceBox))]
public class Chapter2BoxPull : MonoBehaviour, IWorldInteraction
{
    [Header("Thân thùng và vị trí sau khi kéo")]
    public Transform boxBody;
    public Transform pullTarget;

    [Header("Đồ đi theo thùng")]
    public Transform labelRoot;
    public Transform ledgerRoot;
    public Transform[] extraParts;

    [Header("Chuyển động")]
    [Min(0.1f)] public float pullDuration = 0.9f;

    [Header("Âm thanh kéo carton")]
    public AudioClip pullSound;

    public bool IsPulledOut { get; private set; }
    public bool IsMoving => moving;

    public bool RestorePulledCheckpoint()
    {
        if (IsPulledOut) return true;
        if (!ready || moving || boxBody == null || pullTarget == null)
            return false;
        BuildMovingRoots();
        Vector3 offset = pullTarget.position - boxBody.position;
        foreach (var part in roots)
            if (part != null) part.position += offset;
        IsPulledOut = true;
        box.enabled = true;
        enabled = false;
        return true;
    }

    public int InteractionPriority => 170;

    public Vector3 InteractionPosition =>
        hitbox != null
            ? hitbox.bounds.center
            : transform.position;

    private Chapter2EvidenceBox box;
    private BoxCollider hitbox;
    private AudioSource audioSource;

    private readonly List<Transform> roots =
        new List<Transform>();

    private Vector3[] startPositions;
    private Vector3 pullOffset;

    private float elapsed;
    private bool ready;
    private bool moving;

    private void Start()
    {
        box = GetComponent<Chapter2EvidenceBox>();
        hitbox = GetComponent<BoxCollider>();
        audioSource = GetComponent<AudioSource>();

        // Script mở nắp đã chạy Awake:
        // đóng hai nắp và khóa collider cuốn sổ.
        bool openingWasEnabled = box.enabled;

        // Chỉ cho mở nắp sau khi đã kéo thùng ra.
        box.enabled = false;

        if (!openingWasEnabled ||
            boxBody == null ||
            pullTarget == null ||
            labelRoot == null ||
            ledgerRoot == null ||
            hitbox == null ||
            box.flapA == null ||
            box.flapB == null ||
            !box.flapA.Valid ||
            !box.flapB.Valid ||
            !box.flapA.recorded ||
            !box.flapB.recorded)
        {
            Debug.LogError(
                "Kéo thùng: thiếu tham chiếu, chưa ghi nắp " +
                "hoặc script mở nắp đang tắt.",
                this);

            return;
        }

        BuildMovingRoots();

        foreach (Transform part in roots)
        {
            if (pullTarget == part ||
                pullTarget.IsChildOf(part))
            {
                Debug.LogError(
                    "PullTarget phải nằm riêng, không làm con " +
                    "của phần sẽ di chuyển.",
                    this);

                return;
            }
        }

        hitbox.isTrigger = true;
        ready = true;
    }

    private void BuildMovingRoots()
    {
        roots.Clear();

        var parts = new HashSet<Transform>
        {
            transform,
            boxBody,
            labelRoot,
            ledgerRoot,
            box.flapA.mesh,
            box.flapB.mesh,
            box.flapA.hinge,
            box.flapB.hinge
        };

        if (extraParts != null)
        {
            foreach (Transform part in extraParts)
            {
                if (part != null)
                    parts.Add(part);
            }
        }

        foreach (Transform part in parts)
        {
            bool followsParent = false;

            foreach (Transform other in parts)
            {
                if (part != other &&
                    part.IsChildOf(other))
                {
                    followsParent = true;
                    break;
                }
            }

            // Con đã đi theo cha thì không di chuyển thêm lần nữa.
            if (!followsParent)
                roots.Add(part);
        }
    }

    private void OnEnable()
    {
        WorldInteractionRegistry.Register(this);
    }

    private void OnDisable()
    {
        WorldInteractionRegistry.Unregister(this);
    }

    public bool CanInteract()
    {
        if (!ready ||
            moving ||
            IsPulledOut ||
            PauseMenuController.InputBlocked)
        {
            return false;
        }

        // Recognition is optional for other cartons, required when this component is present.
        var recognition = GetComponent<Chapter2BoxRecognition>();
        if (recognition != null && recognition.isActiveAndEnabled && !recognition.Recognized)
            return false;

        var progress = Chapter2Progress.Instance;

        bool storyAllowed =
            progress != null &&
            progress.HasRestoredFloorPower &&
            progress.Step == Chapter2Progress.StoryStep.ReturnToGalinaBox;

        if (!storyAllowed &&
            !(Application.isEditor && box.testWithoutStory))
        {
            return false;
        }

        var player = ApartmentSceneTraveller.Instance;

        Camera view = player != null
            ? player.PlayerCamera
            : Camera.main;

        return view != null &&
               Physics.Raycast(
                   view.transform.position,
                   view.transform.forward,
                   out RaycastHit hit,
                   box.interactDistance,
                   Physics.DefaultRaycastLayers,
                   QueryTriggerInteraction.Collide) &&
               hit.collider == hitbox;
    }

    public string GetInteractionText()
    {
        return "Kéo thùng đồ phòng 412 ra";
    }

    public void Interact()
    {
        if (!CanInteract())
            return;

        pullOffset =
            pullTarget.position - boxBody.position;

        if (pullOffset.sqrMagnitude < 0.0001f)
        {
            Debug.LogWarning(
                "PullTarget đang trùng vị trí thân thùng.",
                this);

            return;
        }

        startPositions = new Vector3[roots.Count];

        for (int i = 0; i < roots.Count; i++)
        {
            startPositions[i] = roots[i].position;
        }

        elapsed = 0f;
        moving = true;

        if (audioSource != null && pullSound != null)
        {
            audioSource.PlayOneShot(pullSound);
        }
    }

    private void Update()
    {
        if (!moving || PauseMenuController.InputBlocked)
            return;

        elapsed += Time.deltaTime;

        float t = Mathf.Clamp01(
            elapsed / Mathf.Max(0.1f, pullDuration));

        float smooth = Mathf.SmoothStep(0f, 1f, t);

        for (int i = 0; i < roots.Count; i++)
        {
            if (roots[i] != null)
            {
                roots[i].position =
                    startPositions[i] + pullOffset * smooth;
            }
        }

        if (t < 1f)
            return;

        moving = false;
        IsPulledOut = true;
        if (Chapter2Progress.Instance != null)
            Chapter2Progress.Instance.MarkGalinaBoxPulledOut();

        // Lần nhấn E tiếp theo mới mở hai nắp.
        box.enabled = true;
        PlayerInteractor.ConsumeThisFrame();

        // Ngừng chức năng kéo, giữ collider cho chức năng mở nắp.
        enabled = false;
    }
}
