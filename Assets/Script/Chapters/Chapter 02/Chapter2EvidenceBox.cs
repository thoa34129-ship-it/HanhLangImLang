using System;
using UnityEngine;
using UnityEngine.Events;

[RequireComponent(typeof(BoxCollider), typeof(AudioSource))]
public class Chapter2EvidenceBox : MonoBehaviour, IWorldInteraction
{
    [Serializable]
    public class Flap
    {
        public Transform mesh;
        public Transform hinge;

        public Vector3 localAxis = Vector3.right;
        public float closedAngle = 45f;

        [HideInInspector] public Vector3 openPosition;
        [HideInInspector] public Quaternion openRotation;
        [HideInInspector] public bool recorded;

        public bool Valid =>
            mesh != null &&
            hinge != null &&
            localAxis.sqrMagnitude > 0.001f;

        public void RecordOpen()
        {
            openPosition = hinge.InverseTransformPoint(mesh.position);

            openRotation =
                Quaternion.Inverse(hinge.rotation) * mesh.rotation;

            recorded = true;
        }

        public void Apply(float opening)
        {
            float angle = closedAngle * (1f - opening);

            Quaternion turn = Quaternion.AngleAxis(
                angle, localAxis.normalized);

            mesh.SetPositionAndRotation(
                hinge.TransformPoint(turn * openPosition),
                hinge.rotation * turn * openRotation);
        }
    }

    [Header("Hai cánh nắp")]
    public Flap flapA = new Flap();
    public Flap flapB = new Flap();

    [Header("Collider nhận thao tác đọc sổ")]
    public Collider ledgerHitbox;

    [Header("Tương tác")]
    public float interactDistance = 2.5f;
    public float openingDuration = 0.8f;

    [Tooltip("Chỉ dùng để test trong Unity Editor.")]
    public bool testWithoutStory;

    [Header("Âm thanh")]
    public AudioClip openSound;

    [Header("Sau khi mở xong")]
    public UnityEvent onOpened = new UnityEvent();

    public bool IsOpen { get; private set; }
    public bool IsOpening => opening;

    public bool RestoreOpenedCheckpoint()
    {
        if (!configured || opening) return false;
        flapA.Apply(1f);
        flapB.Apply(1f);
        IsOpen = true;
        hitbox.enabled = false;
        ledgerHitbox.enabled = true;
        // Không phát âm thanh và không gọi onOpened khi tải lại.
        return true;
    }

    public int InteractionPriority => 160;

    public Vector3 InteractionPosition =>
        hitbox != null ? hitbox.bounds.center : transform.position;

    private BoxCollider hitbox;
    private AudioSource audioSource;

    private bool configured;
    private bool opening;
    private float elapsed;

    private bool FlapsValid =>
        flapA != null && flapB != null &&
        flapA.Valid && flapB.Valid;

    [ContextMenu("1. Ghi tu the DANG MO")]
    private void RecordOpenPose()
    {
        if (Application.isPlaying || !FlapsValid)
        {
            Debug.LogWarning(
                "Thoát Play và gắn đủ Mesh / Hinge của hai nắp.",
                this);
            return;
        }

#if UNITY_EDITOR
        UnityEditor.Undo.RecordObject(this, "Record box open pose");
#endif

        flapA.RecordOpen();
        flapB.RecordOpen();

        MarkEditorChanges();

        Debug.Log("Đã ghi tư thế mở của hai nắp.", this);
    }

    [ContextMenu("2. Xem thu DONG")]
    private void PreviewClosed()
    {
        Preview(false);
    }

    [ContextMenu("3. Xem thu MO")]
    private void PreviewOpen()
    {
        Preview(true);
    }

    private void Preview(bool open)
    {
        if (Application.isPlaying ||
            !FlapsValid ||
            !flapA.recorded ||
            !flapB.recorded)
        {
            Debug.LogWarning(
                "Gắn đủ tham chiếu và ghi tư thế mở trước.",
                this);
            return;
        }

#if UNITY_EDITOR
        UnityEditor.Undo.RecordObjects(
            new UnityEngine.Object[]
            {
                flapA.mesh,
                flapB.mesh
            },
            "Preview box flaps");
#endif

        flapA.Apply(open ? 1f : 0f);
        flapB.Apply(open ? 1f : 0f);

        MarkEditorChanges();
    }

    private void MarkEditorChanges()
    {
#if UNITY_EDITOR
        UnityEditor.EditorUtility.SetDirty(this);

        if (FlapsValid)
        {
            UnityEditor.PrefabUtility
                .RecordPrefabInstancePropertyModifications(flapA.mesh);

            UnityEditor.PrefabUtility
                .RecordPrefabInstancePropertyModifications(flapB.mesh);
        }

        if (gameObject.scene.IsValid())
        {
            UnityEditor.SceneManagement.EditorSceneManager
                .MarkSceneDirty(gameObject.scene);
        }
#endif
    }

    private void Awake()
    {
        hitbox = GetComponent<BoxCollider>();
        hitbox.isTrigger = true;

        audioSource = GetComponent<AudioSource>();
        audioSource.playOnAwake = false;
        audioSource.loop = false;
        audioSource.spatialBlend = 1f;
        audioSource.minDistance = 1f;
        audioSource.maxDistance = 6f;

        configured =
            FlapsValid &&
            flapA.recorded &&
            flapB.recorded &&
            ledgerHitbox != null &&
            ledgerHitbox != hitbox;

        if (!configured)
        {
            Debug.LogError(
                "Thùng Galina: thiếu tham chiếu hoặc chưa ghi tư thế mở.",
                this);

            enabled = false;
            return;
        }

        flapA.Apply(0f);
        flapB.Apply(0f);

        ledgerHitbox.enabled = false;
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
        if (!configured || opening || IsOpen)
            return false;

        if (PauseMenuController.InputBlocked)
            return false;

        var progress = Chapter2Progress.Instance;

        bool allowed =
            progress != null &&
            progress.HasRestoredFloorPower;

        if (!allowed &&
            !(Application.isEditor && testWithoutStory))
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
                   interactDistance,
                   Physics.DefaultRaycastLayers,
                   QueryTriggerInteraction.Collide) &&
               hit.collider == hitbox;
    }

    public string GetInteractionText()
    {
        return "Mở thùng đồ phòng 412";
    }

    public void Interact()
    {
        if (!CanInteract())
            return;

        elapsed = 0f;
        opening = true;

        if (openSound != null)
            audioSource.PlayOneShot(openSound);
    }

    private void Update()
    {
        if (!opening || PauseMenuController.InputBlocked)
            return;

        elapsed += Time.deltaTime;

        float progress = Mathf.Clamp01(
            elapsed / Mathf.Max(0.05f, openingDuration));

        float smooth = Mathf.SmoothStep(0f, 1f, progress);

        flapA.Apply(smooth);
        flapB.Apply(smooth);

        if (progress < 1f)
            return;

        opening = false;
        IsOpen = true;

        hitbox.enabled = false;
        ledgerHitbox.enabled = true;

        if (Chapter2Progress.Instance != null)
            Chapter2Progress.Instance.MarkGalinaBoxOpened();
        onOpened.Invoke();
    }
}