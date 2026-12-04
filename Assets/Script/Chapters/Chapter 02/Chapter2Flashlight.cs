using UnityEngine;

[DefaultExecutionOrder(200)]
public class Chapter2Flashlight : MonoBehaviour
{
    [Header("Hệ thống cầm đồ hiện có")]
    public PlayerHandHold hand;

    [Header("Đèn pin")]
    public GameObject flashlightVisual;
    public Light beam;
    public Camera playerCamera;

    [Header("Chỉnh tư thế cầm")]
    public Vector3 holdOffset;
    public Vector3 holdEuler;

    [Header("Điều khiển")]
    public KeyCode toggleKey = KeyCode.F;
    public KeyCode stowKey = KeyCode.G;

    [Header("Hướng chiếu theo góc nhìn")]
    [Min(1f)]
    public float aimDistance = 12f;

    private bool equipped;
    public bool IsEquipped => equipped;

    private bool Owned =>
        Chapter2Progress.IsActive &&
        Chapter2Progress.Instance.Inventory != null &&
        Chapter2Progress.Instance.Inventory.IsCarrying(Chapter2Inventory.Item.Flashlight);

    private void Awake()
    {
        if (hand == null)
            hand = GetComponentInChildren<PlayerHandHold>(true);

        if (playerCamera == null)
            playerCamera = GetComponentInChildren<Camera>(true);

        if (beam != null)
            beam.enabled = false;

        if (flashlightVisual != null)
            flashlightVisual.SetActive(false);
    }

    private void Update()
    {
        // Chưa nhận đèn từ chú Lộc thì chưa được sử dụng.
        if (!Owned)
        {
            Stow();
            return;
        }

        if (PauseMenuController.InputBlocked || Chapter2Inventory.IsOpen ||
            NPCDialogue.AnyDialogueActive)
        {
            return;
        }

        if (Input.GetKeyDown(stowKey))
        {
            Stow();
            return;
        }

        if (!Input.GetKeyDown(toggleKey))
            return;

        // Đang cất: lấy đèn ra và bật.
        if (!equipped)
        {
            Equip();
            return;
        }

        // Đang cầm: chỉ bật hoặc tắt ánh sáng.
        if (beam != null)
            beam.enabled = !beam.enabled;
    }

    private void Equip()
    {
        if (hand == null)
            hand = PlayerHandHold.Instance;

        if (hand == null ||
            flashlightVisual == null ||
            beam == null)
        {
            Debug.LogWarning(
                "Đèn pin: chưa gắn Hand, Flashlight Visual hoặc Beam.",
                this);
            return;
        }

        flashlightVisual.SetActive(true);

        bool success = hand.TryHoldItem(
            this,
            flashlightVisual,
            holdOffset,
            holdEuler);

        if (!success)
        {
            flashlightVisual.SetActive(false);
            beam.enabled = false;

            Debug.LogWarning(
                "Chưa thể cầm đèn pin. Kiểm tra Animator, " +
                "Item Hold Point, GripPoint hoặc cất món đang cầm trước.",
                this);
            return;
        }

        equipped = true;
        beam.enabled = true;
    }


    internal void EquipFromInventory()
    {
        if (Owned && !equipped)
            Equip();
    }

    internal void Stow()
    {
        if (beam != null)
            beam.enabled = false;

        if (equipped && hand != null)
            hand.EndItemHold(this);

        equipped = false;

        if (flashlightVisual != null)
            flashlightVisual.SetActive(false);
    }

    private void OnDisable()
    {
        Stow();
    }
}