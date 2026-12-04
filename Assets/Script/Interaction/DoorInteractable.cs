using System.Collections;
using UnityEngine;

/// <summary>
/// Gắn script này vào cánh cửa phòng 403 (CH1_Door_403_Entrance).
/// Người chơi lại gần nhìn vào cửa bấm E để mở / đóng cửa.
/// Có tích hợp kiểm tra chìa khóa nhận từ Người quản lý (Chú Lộc).
/// </summary>
public class DoorInteractable : MonoBehaviour, IWorldInteraction
{
    public void RestoreFromSave(bool open)
    {
        StopAllCoroutines();

        isOpen = open;
        isMoving = false;
        showLockedPrompt = false;
        lockedPromptTimer = 0f;

        hingePivot.rotation =
            open ? openRotation : closedRotation;

        if (doorCollider != null)
            doorCollider.isTrigger = open;

        if (Chapter1Objectives.Instance != null)
        {
            Chapter1Objectives.Instance.RememberDoorState(
                saveId, open);
        }
    }
    [Header("Mã lưu game — mỗi cửa một mã riêng")]
    public string saveId;

    public bool IsOpen => isOpen;
    public bool IsMoving => isMoving;
    [Header("Bản lề riêng — để trống nếu dùng điểm xoay của cửa")]
    public Transform hingePivot;
    [Header("Tên hiển thị")]
    public string doorName = "cửa phòng 403";
    [Header("Yêu cầu chìa khóa")]
    [Tooltip("Tick nếu cửa phòng 403 bắt buộc phải nhận chìa khóa từ Chú Lộc mới mở được")]
    public bool requireKey = true;

    [Tooltip("Cửa căn 408 dùng chìa bảo trì sau khi Lâm đã đọc thư Anya.")]
    public bool useMaintenanceKey408;

    private bool IsRoom403Door => requireKey && saveId == "door_403";

    private bool Room403Locked => IsRoom403Door && !hasPlayedUnlock;

    internal bool CanUnlockWithHeldKey =>
        Room403Locked && NPCMoveAway.hasRoomKey &&
        PlayerHandHold.Instance != null && PlayerHandHold.Instance.HasRoomKeyRaised;

    internal bool NeedsRoomKeyFromInventory =>
        Room403Locked && NPCMoveAway.hasRoomKey && !CanUnlockWithHeldKey;

    private bool HasRequiredKey
    {
        get
        {
            if (IsRoom403Door)
                return !Room403Locked || CanUnlockWithHeldKey;

            return useMaintenanceKey408
                ? Chapter2Progress.Instance != null && Chapter2Progress.Instance.CanEnterApartment408
                : NPCMoveAway.hasRoomKey;
        }
    }

    [Header("Cấu hình xoay cửa")]
    [Tooltip("Góc xoay mở cửa (-90 độ sẽ mở quay vào trong phòng)")]
    public float openAngle = -90f;
    [Tooltip("Tốc độ mở cửa")]
    public float openSpeed = 3.5f;

    [Header("Khoảng cách tương tác")]
    [Tooltip("Khoảng cách tối đa để tương tác (mét) - nên để 2.0 đến 2.5")]
    public float interactDistance = 2.2f;
    public KeyCode interactKey = KeyCode.E;

    [Header("Âm thanh (tùy chọn)")]
    public AudioClip doorOpenSound;
    public AudioClip doorCloseSound;
    public AudioClip doorLockedSound; // Âm thanh lắc nắm cửa khi bị khóa
    [Header("Mở khóa lần đầu — chỉ bật cho cửa 403")]
    public bool playKeyUnlockOnce = false;
    public AudioClip doorUnlockSound;
    [Header("Nguồn âm đặt tại cửa")]
    public AudioSource doorAudioSource;

    [Min(0f)]
    public float minimumUnlockTime = 1.2f;

    private bool hasPlayedUnlock;
    private bool isOpen = false;
    private bool isMoving = false;
    public bool IsFullyClosed => !isOpen && !isMoving;
    private Quaternion closedRotation;
    private Quaternion openRotation;
    private AudioSource audioSource;
    private Transform playerCamera;
    private Collider doorCollider;
    private Vector3 localCenter;

    // Hiển thị thông báo khi cố mở cửa bị khóa
    private bool showLockedPrompt = false;
    private float lockedPromptTimer = 0f;

    void Start()
    {
        if (hingePivot == null)
            hingePivot = transform;

        closedRotation = hingePivot.rotation;

        openRotation = closedRotation *
            Quaternion.Euler(0f, openAngle, 0f);
        doorCollider = GetComponent<Collider>();
        if (doorCollider != null)
        {
            localCenter = transform.InverseTransformPoint(doorCollider.bounds.center);
        }
        else
        {
            localCenter = new Vector3(0.53f, 1.20f, 0f);
        }

        if (doorCollider is MeshCollider mc)
        {
            mc.convex = true;
        }

        audioSource = doorAudioSource != null
     ? doorAudioSource
     : GetComponent<AudioSource>();
        if (audioSource == null &&
    (doorOpenSound != null ||
     doorCloseSound != null ||
     doorLockedSound != null ||
     doorUnlockSound != null))
        {
            audioSource = gameObject.AddComponent<AudioSource>();
            GameSettings.Route(audioSource, GameSettings.Channel.Effects);
            audioSource.spatialBlend = 1f;
        }

        FindPlayerCamera();
        var progress = Chapter1Objectives.Instance;
        hasPlayedUnlock =
    progress != null && progress.HasUnlockedRoom403;

        if (progress != null)
        {
            if (progress.TryGetDoorState(saveId, out bool savedOpen))
                RestoreFromSave(savedOpen);
            else
                progress.RememberDoorState(saveId, isOpen);
        }
    }

    void FindPlayerCamera()
    {
        Camera cam = Camera.main;
        if (cam == null && ApartmentSceneTraveller.Instance != null)
            cam = ApartmentSceneTraveller.Instance.PlayerCamera;
        if (cam == null)
            cam = FindObjectOfType<Camera>();

        if (cam != null)
            playerCamera = cam.transform;
    }

    Vector3 GetDoorCenter()
    {
        if (doorCollider != null)
            return doorCollider.bounds.center;
        return transform.TransformPoint(localCenter);
    }

    public bool CanInteract()
    {
        if (isMoving) return false;
        if (PlayerHandHold.Instance != null &&
            PlayerHandHold.Instance.BlocksWorldInteraction &&
            !CanUnlockWithHeldKey)
        {
            return false;
        }

        if (playerCamera == null)
        {
            FindPlayerCamera();

            if (playerCamera == null)
                return false;
        }

        // Chỉ xét vật đầu tiên mà camera nhìn trúng.
        if (!Physics.Raycast(
            playerCamera.position,
            playerCamera.forward,
            out RaycastHit hit,
            interactDistance,
            Physics.DefaultRaycastLayers,
            QueryTriggerInteraction.Collide))
        {
            return false;
        }

        return hit.transform == transform ||
               hit.transform.IsChildOf(transform);
    }

    private void Update()
    {
        if (lockedPromptTimer <= 0f) return;
        lockedPromptTimer -= Time.deltaTime;
        if (lockedPromptTimer <= 0f)
            showLockedPrompt = false;
    }

    IEnumerator AnimateDoor(bool open)
    {
        isMoving = true;

        bool needsUnlock =
            open &&
            playKeyUnlockOnce &&
            !hasPlayedUnlock;

        if (needsUnlock)
        {
            if (audioSource != null && doorUnlockSound != null)
                audioSource.PlayOneShot(doorUnlockSound);

            // Chờ ít nhất thời gian đã chỉnh,
            // hoặc chờ hết clip nếu clip dài hơn.
            float clipDuration = doorUnlockSound != null
                ? doorUnlockSound.length
                : 0f;

            float waitTime = Mathf.Max(
                minimumUnlockTime, clipDuration);

            yield return new WaitForSeconds(waitTime);

            hasPlayedUnlock = true;

            if (Chapter1Objectives.Instance != null)
                Chapter1Objectives.Instance.MarkRoom403Unlocked();

            if (IsRoom403Door && PlayerHandHold.Instance != null)
                PlayerHandHold.Instance.PutAwayKey();
        }

        // Chỉ đổi trạng thái và cho đi qua sau khi vặn chìa xong.
        isOpen = open;

        if (open && doorCollider != null)
            doorCollider.isTrigger = true;

        if (audioSource != null)
        {
            AudioClip clip =
                open ? doorOpenSound : doorCloseSound;

            if (clip != null)
                audioSource.PlayOneShot(clip);
        }

        Quaternion target =
            open ? openRotation : closedRotation;

        while (Quaternion.Angle(hingePivot.rotation, target) > 0.5f)
        {
            hingePivot.rotation = Quaternion.Slerp(
                hingePivot.rotation,
                target,
                Time.deltaTime * openSpeed);

            yield return null;
        }

        hingePivot.rotation = target;

        if (!open && doorCollider != null)
            doorCollider.isTrigger = false;

        isMoving = false;

        if (Chapter1Objectives.Instance != null)
        {
            Chapter1Objectives.Instance.RememberDoorState(
                saveId, isOpen);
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

    public int InteractionPriority => 100;
    public Vector3 InteractionPosition => GetDoorCenter();

    public string GetInteractionText()
    {
        if (CanUnlockWithHeldKey)
            return "Mở khóa phòng 403";

        if (NeedsRoomKeyFromInventory)
            return "Lấy chìa khóa phòng 403 từ túi đồ";

        if (requireKey && !HasRequiredKey)
            return showLockedPrompt
                ? (useMaintenanceKey408 && Chapter2Progress.Instance != null &&
                    (Chapter2Progress.Instance.HasMaintenanceKeyInBag || Chapter2Progress.Instance.Apartment408Unlocked)
                    ? "Kiểm tra căn 405 trước." : "Cửa đã khóa. Cần chìa khóa.")
                : doorName + " (Đang khóa)";

        return (isOpen ? "Đóng " : "Mở ") + doorName;
    }

    public void Interact()
    {
        if (!CanInteract()) return;

        if (requireKey && !HasRequiredKey)
        {
            showLockedPrompt = true;
            lockedPromptTimer = 2.5f;
            if (audioSource != null && doorLockedSound != null)
                audioSource.PlayOneShot(doorLockedSound);
            return;
        }

        StopAllCoroutines();
        StartCoroutine(AnimateDoor(!isOpen));
    }

}

