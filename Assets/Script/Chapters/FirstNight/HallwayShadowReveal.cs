using UnityEngine;

[RequireComponent(typeof(BoxCollider), typeof(Rigidbody))]
public class HallwayShadowReveal : MonoBehaviour
{
    [Header("Người phụ nữ")]
    public GameObject shadowRoot;
    public Animator shadowAnimator;

    [Header("Cánh cửa chính có DoorInteractable")]
    public DoorInteractable entranceDoor;
    [Header("Điểm nhìn ở đầu hoặc ngực người phụ nữ")]
    public Transform shadowLookPoint;

    public bool HasNoticed => hasNoticed;

    private bool hasNoticed;    

    private bool revealed;

    private void Awake()
    {
        GetComponent<BoxCollider>().isTrigger = true;

        Rigidbody body = GetComponent<Rigidbody>();
        body.useGravity = false;
        body.isKinematic = true;

        if (shadowRoot != null)
            shadowRoot.SetActive(false);
    }

    private void OnTriggerStay(Collider other)
    {
        if (revealed ||
            shadowRoot == null ||
            shadowAnimator == null ||
            entranceDoor == null)
        {
            return;
        }

        var progress = Chapter1Objectives.Instance;
        var player = ApartmentSceneTraveller.Instance;

        if (progress == null ||
            player == null ||
            player.IsTravelling ||
            Chapter1Continue.IsLoading)
        {
            return;
        }

        // Chỉ xuất hiện sau đoạn nghe ngoài cửa.
        if (progress.FirstNightStage != 3)
            return;

        // Chỉ nhận collider thuộc người chơi.
        if (other.transform != player.transform &&
            !other.transform.IsChildOf(player.transform))
        {
            return;
        }

        if (!entranceDoor.IsOpen || entranceDoor.IsMoving)
            return;

        if (NPCDialogue.AnyDialogueActive)
            return;

        var dialogue = OpeningGuidance.Instance;

        if (dialogue != null && dialogue.BlocksWorldInteraction)
            return;

        if (shadowAnimator.runtimeAnimatorController == null)
        {
            Debug.LogWarning(
                "Bóng người chưa được gắn Animator Controller.",
                this);

            enabled = false;
            return;
        }

        shadowRoot.SetActive(true);
        shadowAnimator.applyRootMotion = false;

        // Khởi tạo Animator sau khi bật nhân vật.
        shadowAnimator.Rebind();
        shadowAnimator.Update(0f);

        int idleState = Animator.StringToHash("Base Layer.Idle");

        if (!shadowAnimator.HasState(0, idleState))
        {
            shadowRoot.SetActive(false);

            Debug.LogWarning(
                "Controller thiếu trạng thái tên Idle trong Base Layer.",
                this);

            enabled = false;
            return;
        }

        shadowAnimator.Play(idleState, 0, 0f);
        revealed = true;

        Debug.Log(
            "Bóng người đã xuất hiện ở cuối hành lang.",
            this);
    }
    private void Update()
    {
        if (PauseMenuController.InputBlocked)
            return;
        if (!revealed ||
            hasNoticed ||
            shadowRoot == null ||
            !shadowRoot.activeInHierarchy ||
            shadowLookPoint == null)
        {
            return;
        }

        var progress = Chapter1Objectives.Instance;
        var player = ApartmentSceneTraveller.Instance;
        var dialogue = OpeningGuidance.Instance;

        if (progress == null ||
            progress.FirstNightStage != 3 ||
            player == null ||
            player.IsTravelling ||
            Chapter1Continue.IsLoading ||
            player.PlayerCamera == null ||
            dialogue == null ||
            dialogue.BlocksWorldInteraction ||
            NPCDialogue.AnyDialogueActive)
        {
            return;
        }

        Camera camera = player.PlayerCamera;

        Vector3 target = shadowLookPoint.position;
        Vector3 viewport = camera.WorldToViewportPoint(target);

        // Nhân vật phải ở phía trước, trong vùng nhìn màn hình.
        if (viewport.z <= 0f ||
            viewport.x < 0.1f || viewport.x > 0.9f ||
            viewport.y < 0.1f || viewport.y > 0.9f)
        {
            return;
        }

        // Không nhận diện xuyên qua cửa hoặc tường.
        if (Physics.Linecast(
            camera.transform.position,
            target,
            out RaycastHit hit,
            Physics.DefaultRaycastLayers,
            QueryTriggerInteraction.Ignore))
        {
            bool hitWoman =
                hit.transform == shadowRoot.transform ||
                hit.transform.IsChildOf(shadowRoot.transform);

            if (!hitWoman)
                return;
        }

        bool shown = dialogue.TryShowThought(
            "Có người ở cuối hành lang… Giờ này cô ấy đứng đó làm gì?",
            4f,
            true);

        if (!shown)
            return;

        hasNoticed = true;

        progress.SetGuidance(
            "Tiến lại gần người phụ nữ.");

        Debug.Log(
            "Lâm đã nhìn thấy người phụ nữ.",
            this);
    }
}