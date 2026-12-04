using UnityEngine;

[RequireComponent(typeof(Animator))]
public class PlayerRightHandAimIK : MonoBehaviour
{
    [Header("Tham chiếu hiện có")]
    [SerializeField] private Chapter2Flashlight flashlight;
    [SerializeField] private Transform playerBody;
    [SerializeField] private Camera playerCamera;

    [Header("Điểm đặt cổ tay trước camera")]
    [SerializeField] private Transform handTarget;

    [Header("Chỉnh xoay bàn tay")]
    [SerializeField] private Vector3 handRotationOffset = new Vector3(0f, 0f, -40f);

    [SerializeField, Range(0f, 1f)]
    private float rotationWeight = 1f;

    [Header("Chuyển động nâng và hạ tay")]
    [SerializeField, Min(0.1f)]
    private float blendSpeed = 7f;

    private Animator animator;
    private int handLayer;
    private float weight;

    private static readonly int HoldingItem =
        Animator.StringToHash("isHoldingItem");

    internal static void EnsureFor(Animator animator)
    {
        if (animator.GetComponent<PlayerRightHandAimIK>() == null)
            animator.gameObject.AddComponent<PlayerRightHandAimIK>();
    }

    private void Awake()
    {
        animator = GetComponent<Animator>();

        if (flashlight == null)
            flashlight = GetComponentInParent<Chapter2Flashlight>();

        if (animator.avatar == null || !animator.isHuman)
        {
            Debug.LogError(
                "PlayerRightHandAimIK: cần Avatar Humanoid hợp lệ.",
                this);

            enabled = false;
            return;
        }

        handLayer = animator.GetLayerIndex("HandAction");

        if (handLayer < 0)
        {
            Debug.LogError(
                "PlayerRightHandAimIK: không tìm thấy layer HandAction.",
                this);

            enabled = false;
            return;
        }

        if (handTarget == null)
        {
            var traveller = GetComponentInParent<ApartmentSceneTraveller>();
            var camera = traveller != null ? traveller.PlayerCamera : null;
            if (camera != null)
            {
                // Cùng vị trí cổ tay so với camera như prefab trong chung cư.
                handTarget = new GameObject("RightHandAimTarget").transform;
                handTarget.SetParent(camera.transform, false);
                handTarget.localPosition = new Vector3(1.2f, -0.8f, 2.4f);
            }
        }

        if (handTarget == null)
        {
            Debug.LogError(
                "PlayerRightHandAimIK: chưa gắn RightHandAimTarget.",
                this);

            enabled = false;
        }
    }

    private void Update()
    {
        if (PauseMenuController.InputBlocked)
            return;

        // PlayerHandHold bật biến này khi cầm chìa khóa,
        // sách, quần áo, laptop hoặc đèn pin.
        bool shouldRaiseHand =
            handTarget != null &&
            animator.GetBool(HoldingItem);

        weight = Mathf.MoveTowards(
            weight,
            shouldRaiseHand ? 1f : 0f,
            blendSpeed * Time.deltaTime);
    }

    private void OnAnimatorIK(int layerIndex)
    {
        if (animator == null ||
            !animator.isHuman ||
            layerIndex != handLayer)
        {
            return;
        }

        const AvatarIKGoal rightHand =
            AvatarIKGoal.RightHand;

        float handWeight =
            handTarget != null ? weight : 0f;

        animator.SetIKPositionWeight(
            rightHand,
            handWeight);

        animator.SetIKRotationWeight(
            rightHand,
            handWeight * rotationWeight);

        if (handWeight <= 0f)
            return;

        animator.SetIKPosition(
            rightHand,
            handTarget.position);

        animator.SetIKRotation(
            rightHand,
            handTarget.rotation *
            Quaternion.Euler(handRotationOffset));
    }
}