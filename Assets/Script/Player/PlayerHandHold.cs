using UnityEngine;

public class PlayerHandHold : MonoBehaviour
{
    public static PlayerHandHold Instance;

    [Header("Kéo GameObject chìa khóa con của hand_r vào đây")]
    public GameObject keyInHand;

    [Header("Kéo Student_3Animations vào đây")]
    public Animator animator;

    [Header("Âm thanh cất chìa khóa (Tùy chọn)")]
    public AudioClip stowSound;

    private bool isHolding = false;
    private bool canStow = false;

    private int lastStowFrame = -1;

    // Chặn tương tác khi đang xem chìa khóa,
    // kể cả frame vừa nhấn E để cất.
    public bool BlocksWorldInteraction =>
        isHolding || Time.frameCount <= lastStowFrame;
    [Header("Điểm cầm đồ trên bàn tay phải")]
    public Transform itemHoldPoint;

    private UnityEngine.Object itemOwner;
    private GameObject heldItem;

    private bool ResolveItemHoldPoint()
    {
        if (animator == null)
            animator = GetComponentInChildren<Animator>(true);

        if (itemHoldPoint != null)
            return animator != null;

        if (animator == null || !animator.isHuman)
            return false;

        Transform rightHand =
            animator.GetBoneTransform(HumanBodyBones.RightHand);

        if (rightHand == null)
            return false;

        itemHoldPoint = rightHand.Find("ItemHoldPoint");

        if (itemHoldPoint == null)
        {
            var point = new GameObject("ItemHoldPoint");
            point.transform.SetParent(rightHand, false);
            itemHoldPoint = point.transform;
        }

        return true;
    }

    public bool TryHoldItem(
        UnityEngine.Object owner,
        GameObject visual,
        Vector3 offset,
        Vector3 euler)
    {
        if (owner == null || visual == null ||
            BlocksWorldInteraction ||
            (itemOwner != null && itemOwner != owner))
            return false;

        if (!ResolveItemHoldPoint())
            return false;

        Transform grip = visual.transform.Find("GripPoint");

        if (animator == null ||
            itemHoldPoint == null || grip == null)
            return false;

        Transform point = itemHoldPoint;

        visual.transform.rotation =
            point.rotation * Quaternion.Euler(euler);

        Vector3 target = point.position +
            point.right * offset.x +
            point.up * offset.y +
            point.forward * offset.z;

        visual.transform.position += target - grip.position;

        // Giữ kích thước đồ vật khi gắn vào Player.
        visual.transform.SetParent(point, true);

        itemOwner = owner;
        heldItem = visual;

        animator.SetBool("isHoldingItem", true);
        return true;
    }

    public void EndItemHold(UnityEngine.Object owner)
    {
        if (itemOwner != owner)
            return;

        itemOwner = null;
        heldItem = null;

        if (animator != null)
            animator.SetBool("isHoldingItem", isHolding);
    }

    void Awake()
    {
        if (Instance != null && Instance != this)
            return;

        Instance = this;
    }

    void Start()
    {
        ResolveItemHoldPoint();

        if (keyInHand != null)
            keyInHand.SetActive(false);
    }

    /// <summary>
    /// Gọi hàm này khi Chú Lộc trao chìa khóa
    /// </summary>
    public void HoldKey()
    {
        if (keyInHand == null || !ResolveItemHoldPoint())
            return;

        CancelInvoke(nameof(HideKeyVisual));
        CancelInvoke(nameof(EnableStow));

        PlayerRightHandAimIK.EnsureFor(animator);
        keyInHand.SetActive(true);
        animator.SetBool("isHoldingItem", true);

        isHolding = true;
        canStow = false;

        // Cho người chơi ngắm chìa khóa 0.8 giây rồi mới cho bấm E cất
        Invoke(nameof(EnableStow), 0.8f);
    }

    void EnableStow()
    {
        canStow = true;
    }



    public void PutAwayKey()
    {
        if (!isHolding) return;

        lastStowFrame = Time.frameCount;
        canStow = false;
        isHolding = false;

        // 1. Hạ tay xuống
        if (animator != null)
        {
            animator.SetBool("isHoldingItem", itemOwner != null);
        }

        if (stowSound != null)
        {
            GameSettings.PlayEffectAt(stowSound, Camera.main != null ? Camera.main.transform.position : transform.position);
        }

        // 2. Chờ tay hạ xuống xong (0.35 giây) thì ẩn chìa khóa đi
        Invoke(nameof(HideKeyVisual), 0.35f);
    }

    void HideKeyVisual()
    {
        if (keyInHand != null)
        {
            keyInHand.SetActive(false);
        }
    }



    public bool CanStowKey => isHolding && canStow;

    internal bool HasRoomKeyRaised =>
        CanStowKey && keyInHand != null && keyInHand.activeInHierarchy;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetHandState()
    {
        Instance = null;
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

}

