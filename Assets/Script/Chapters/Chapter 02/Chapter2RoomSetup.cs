using System;
using UnityEngine;

public class Chapter2RoomSetup : MonoBehaviour, IWorldInteraction
{
    [Serializable]
    public class RoomItem
    {
        public string id;
        public string displayName;

        public Transform item;

        public Collider pickupArea;
        public Collider placementArea;

        public Transform placedPose;
        public Transform packedPose;

        public GameObject packedVisual;
        public GameObject placedVisual;

        public Vector3 holdEuler;
        public Vector3 holdOffset;

        // Giữ trường cũ để không mất dữ liệu Inspector.
        // Cơ chế đặt mới không dùng trường này.
        public Transform placedAnchor;
        public GameObject placementHint;

        [TextArea]
        public string placementInstruction;
    }
    private void RefreshPlacementHints()
    {
        if (items == null)
            return;

        var player = ApartmentSceneTraveller.Instance;

        var cam = player != null
            ? player.PlayerCamera
            : null;

        for (int i = 0; i < items.Length; i++)
        {
            var entry = items[i];

            if (entry == null || entry.placementHint == null)
                continue;

            bool show =
                Chapter2Progress.IsActive &&
                Progress.CanArrangeRoom &&
                held == i;

            entry.placementHint.SetActive(show);

            if (show && cam != null)
            {
                entry.placementHint.transform.rotation =
                    cam.transform.rotation;
            }
        }
    }
    public RoomItem[] items = new RoomItem[3];

    public Collider workArea;
    public Chapter2RoomBlackout blackout;

    public float interactDistance = 2.5f;
    public Vector3 holdRotation;

    public Chapter2SuitcaseOpen suitcase;

    private int held = -1;
    private int selected = -1;

    private GameObject heldCopy;
    private PlayerHandHold carryHand;

    private Chapter2Progress Progress =>
        Chapter2Progress.Instance;

    private static Bounds VisualBounds(Transform root)
    {
        var renderers =
            root.GetComponentsInChildren<Renderer>();

        Bounds bounds =
            new Bounds(root.position, Vector3.zero);

        bool found = false;

        foreach (var renderer in renderers)
        {
            if (!renderer.enabled)
                continue;

            if (!found)
            {
                bounds = renderer.bounds;
                found = true;
            }
            else
            {
                bounds.Encapsulate(renderer.bounds);
            }
        }

        return bounds;
    }

    private static void SetItemVisual(
        RoomItem entry,
        bool placed)
    {
        if (entry.packedVisual != null)
            entry.packedVisual.SetActive(!placed);

        if (entry.placedVisual != null)
            entry.placedVisual.SetActive(placed);
    }

    // Chỉ dùng để xếp đồ chưa nhặt vào vali.
private static void SnapPackedItem(RoomItem entry)
    {
        if (entry == null || entry.item == null || entry.packedPose == null)
            return;

        // Slot chi cung cap vi tri. Mesh con da duoc xoay nam san.
        // Lay them rotation cua Slot se lam sach/laptop dung len.
        entry.item.SetPositionAndRotation(
            entry.packedPose.position,
            Quaternion.identity);

        Bounds bounds = VisualBounds(entry.item);

        Vector3 bottomCenter = new Vector3(
            bounds.center.x,
            bounds.min.y,
            bounds.center.z);

        entry.item.position +=
            entry.packedPose.position - bottomCenter;
    }

    // Dùng đúng tư thế đã ghi từ Scene.
    // Không tính lại vị trí bằng đáy hoặc móc.
    private static void ApplyPlacedPose(RoomItem entry)
    {
        if (entry.item == null ||
            entry.placedPose == null)
            return;

        entry.item.SetPositionAndRotation(
            entry.placedPose.position,
            entry.placedPose.rotation);
    }

    private static void FitPickupCollider(RoomItem entry)
    {
        var box = entry.pickupArea as BoxCollider;

        if (box == null || entry.item == null)
            return;

        Bounds world = VisualBounds(entry.item);

        // Nới vùng nhặt sách thêm 6 cm về mỗi phía.
        if (entry.id == "books")
        {
            world.Expand(0.12f);
        }

        Bounds local = new Bounds(
            box.transform.InverseTransformPoint(world.center),
            Vector3.zero);

        for (int i = 0; i < 8; i++)
        {
            Vector3 point = new Vector3(
                (i & 1) == 0 ? world.min.x : world.max.x,
                (i & 2) == 0 ? world.min.y : world.max.y,
                (i & 4) == 0 ? world.min.z : world.max.z);

            local.Encapsulate(
                box.transform.InverseTransformPoint(point));
        }

        box.center = local.center;

        box.size = Vector3.Max(
            local.size,
            Vector3.one * 0.02f);
    }

    private void Update()
    {
        if (PauseMenuController.InputBlocked)
            return;
        RefreshPlacementHints();
        if (items == null)
            return;

        bool visible =
            Chapter2Progress.IsActive &&
            Progress != null &&
            suitcase != null &&
            suitcase.IsOpen &&
            Progress.Step !=
                Chapter2Progress.StoryStep.AskLocAboutWoman;

        for (int i = 0; i < items.Length; i++)
        {
            var entry = items[i];

            if (entry == null || entry.item == null)
                continue;

            bool show = visible && i != held;
            entry.item.gameObject.SetActive(show);

            if (!show)
                continue;

            bool placed =
                Progress.IsRoomItemPlaced(entry.id);

            SetItemVisual(entry, placed);

            if (placed)
                ApplyPlacedPose(entry);
            else
                SnapPackedItem(entry);

            FitPickupCollider(entry);
        }

        Physics.SyncTransforms();
    }

    private Collider LookedCollider()
    {
        var player = ApartmentSceneTraveller.Instance;

        if (player == null || player.PlayerCamera == null)
            return null;

        Transform cam = player.PlayerCamera.transform;

        var hits = Physics.RaycastAll(
            cam.position,
            cam.forward,
            interactDistance,
            Physics.DefaultRaycastLayers,
            QueryTriggerInteraction.Collide);

        Array.Sort(
            hits,
            (a, b) => a.distance.CompareTo(b.distance));

        foreach (var hit in hits)
        {
            if (hit.transform.IsChildOf(player.transform))
                continue;
            // Xếp đủ đồ rồi thì chỉ nhận vùng học bài.
            if (held < 0 &&
                Progress.RoomSetupComplete &&
                hit.collider.isTrigger &&
                hit.collider != workArea)
            {
                continue;
            }
            // Khi cầm đồ, bỏ qua các Trigger
            // không phải vùng đặt của món đang cầm.
            if (held >= 0 &&
                hit.collider.isTrigger &&
                hit.collider != items[held].placementArea)
                continue;

            bool relevant = hit.collider == workArea;

            foreach (var entry in items)
            {
                if (entry == null)
                    continue;

                relevant |=
                    hit.collider == entry.pickupArea ||
                    hit.collider == entry.placementArea;
            }

            if (hit.collider.isTrigger && !relevant)
                continue;

            return hit.collider;
        }

        return null;
    }

    public bool CanInteract()
    {
        selected = -1;

        var player = ApartmentSceneTraveller.Instance;

        if (items == null ||
            Progress == null ||
            suitcase == null ||
            !suitcase.IsOpen ||
            !Chapter2Progress.IsActive ||
           !Progress.CanArrangeRoom ||
            player == null ||
            player.IsTravelling ||
            Chapter1Continue.IsLoading ||
            NPCDialogue.AnyDialogueActive)
            return false;

        if (held >= 0 &&
            (held >= items.Length || items[held] == null))
            return false;

        var hit = LookedCollider();

        if (hit == null)
            return false;

        if (held >= 0)
        {
            selected = held;

            return
                hit == items[held].placementArea &&
                items[held].placedPose != null;
        }

        if (Progress.RoomSetupComplete &&
            hit == workArea &&
            blackout != null &&
            blackout.isActiveAndEnabled)
        {
            selected = -2;
            return true;
        }

        for (int i = 0; i < items.Length; i++)
        {
            var entry = items[i];

            if (entry == null ||
                entry.item == null ||
                entry.placedPose == null ||
                Progress.IsRoomItemPlaced(entry.id))
                continue;

            if (hit == entry.pickupArea)
            {
                selected = i;
                return true;
            }
        }

        return false;
    }

    public void Interact()
    {
        if (!CanInteract())
            return;

        if (selected == -2)
        {
            blackout.BeginAfterWork();
            return;
        }

        var entry = items[selected];

        // Đặt món đang cầm.
        if (held >= 0)
        {
            entry.item.gameObject.SetActive(true);

            SetItemVisual(entry, true);
            ApplyPlacedPose(entry);
            FitPickupCollider(entry);

            if (carryHand != null)
                carryHand.EndItemHold(this);

            carryHand = null;

            if (heldCopy != null)
                Destroy(heldCopy);

            heldCopy = null;
            held = -1;

            Progress.MarkRoomItemPlaced(entry.id);

            Physics.SyncTransforms();
            return;
        }

        // Nhặt đồ và gắn vào hệ thống tay.
        var hand = PlayerHandHold.Instance;

        if (hand == null)
        {
            Debug.LogWarning(
                "Player thiếu PlayerHandHold.",
                this);
            return;
        }

        var copy = Instantiate(
            entry.item.gameObject,
            entry.item.position,
            entry.item.rotation);

        if (!hand.TryHoldItem(
            this,
            copy,
            entry.holdOffset,
            holdRotation + entry.holdEuler))
        {
            Destroy(copy);

            Debug.LogWarning(
                "Kiểm tra Animator, Item Hold Point và GripPoint.",
                this);
            return;
        }

        carryHand = hand;
        held = selected;
        heldCopy = copy;
        if (Chapter1Objectives.Instance != null)
        {
            Chapter1Objectives.Instance.SetGuidance(
                "Đang cầm " + entry.displayName + ". " +
                entry.placementInstruction);
        }

        foreach (var collider in
                 heldCopy.GetComponentsInChildren<Collider>(true))
        {
            collider.enabled = false;
        }

        foreach (var body in
                 heldCopy.GetComponentsInChildren<Rigidbody>(true))
        {
            body.useGravity = false;
            body.isKinematic = true;
        }

        entry.item.gameObject.SetActive(false);
    }

    public string GetInteractionText()
    {
        if (selected == -2)
        {
            if (blackout == null || blackout.workLight == null)
                return "Ngồi vào bàn học";

            if (blackout.workLight.IsStarting)
                return "Đợi đèn sáng ổn định";

            if (!blackout.workLight.IsStableOn)
                return "Cần bật đèn chỗ bàn học trước";

            return "Ngồi vào bàn học";
        }

        if (selected < 0 ||
            items == null ||
            selected >= items.Length ||
            items[selected] == null)
            return "";

        return
            (held >= 0 ? "Đặt " : "Cầm ") +
            items[selected].displayName;
    }

    public int InteractionPriority => 110;

    public Vector3 InteractionPosition =>
        transform.position;

    [ContextMenu("Ghi vi tri dat tu Scene")]
    private void CapturePlacedPoses()
    {
        if (Application.isPlaying)
        {
            Debug.LogWarning(
                "Dừng Play trước khi ghi vị trí đặt.",
                this);
            return;
        }

        if (items == null || items.Length == 0)
            return;

        // Kiểm tra tất cả trước khi ghi.
        foreach (var entry in items)
        {
            if (entry == null ||
                entry.item == null ||
                entry.placedPose == null ||
                entry.placedPose == entry.item ||
                entry.placedPose.IsChildOf(entry.item) ||
                (entry.placementArea != null &&
                 entry.placedPose ==
                    entry.placementArea.transform))
            {
                Debug.LogError(
                    "Mỗi món cần FinalPose riêng, nằm ngoài Item " +
                    "và tách khỏi vùng Place.",
                    this);
                return;
            }
        }

        foreach (var entry in items)
        {
#if UNITY_EDITOR
            UnityEditor.Undo.RecordObject(
                entry.placedPose,
                "Ghi vị trí đặt đồ");
#endif

            entry.placedPose.SetPositionAndRotation(
                entry.item.position,
                entry.item.rotation);

#if UNITY_EDITOR
            UnityEditor.PrefabUtility
                .RecordPrefabInstancePropertyModifications(
                    entry.placedPose);

            UnityEditor.SceneManagement.EditorSceneManager
                .MarkSceneDirty(
                    entry.placedPose.gameObject.scene);
#endif
        }

        Debug.Log(
            "Đã ghi vị trí và góc đặt. Nhấn Ctrl+S để lưu scene.",
            this);
    }

    [ContextMenu("Ghi tu the do dang cam")]
    private void CaptureHeldPose()
    {
        if (!Application.isPlaying ||
            items == null ||
            held < 0 ||
            held >= items.Length ||
            heldCopy == null ||
            carryHand == null ||
            carryHand.itemHoldPoint == null)
            return;

        Transform point = carryHand.itemHoldPoint;
        Transform grip = heldCopy.transform.Find("GripPoint");

        if (grip == null)
            return;

        var entry = items[held];

        entry.holdEuler =
            (Quaternion.Inverse(point.rotation) *
             heldCopy.transform.rotation).eulerAngles
            - holdRotation;

        entry.holdOffset =
            Quaternion.Inverse(point.rotation) *
            (grip.position - point.position);

        Debug.Log(
            "Đã ghi tư thế cầm. Copy Hold Euler và Hold Offset " +
            "trước khi dừng Play.",
            this);
    }

    private void OnEnable()
    {
        WorldInteractionRegistry.Register(this);
    }

    private void OnDisable()
    {
        WorldInteractionRegistry.Unregister(this);
        if (items != null)
        {
            foreach (var entry in items)
            {
                if (entry != null && entry.placementHint != null)
                    entry.placementHint.SetActive(false);
            }
        }

        if (carryHand != null)
            carryHand.EndItemHold(this);

        carryHand = null;

        if (heldCopy != null)
            Destroy(heldCopy);

        heldCopy = null;

        if (held >= 0 &&
            items != null &&
            held < items.Length &&
            items[held] != null &&
            items[held].item != null)
        {
            items[held].item.gameObject.SetActive(true);
        }

        held = -1;
        selected = -1;
    }
}