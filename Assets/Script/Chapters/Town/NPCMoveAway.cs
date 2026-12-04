using System.Collections;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Quản lý di chuyển thông minh cho NPC (có né vật cản qua NavMesh / Raycast)
/// và xử lý trao chìa khóa cho người chơi sau khi nói chuyện xong.
/// </summary>
public class NPCMoveAway : MonoBehaviour
{
    [Header("Mục tiêu di chuyển")]
    [Tooltip("Kéo điểm đích (Empty GameObject) vào đây")]
    public Transform targetDestination;

    [Header("Cấu hình di chuyển")]
    public float moveSpeed = 1.8f;
    public float rotationSpeed = 6.0f;
    public float stopDistance = 0.5f;

    [Header("Trao chìa khóa cho người chơi")]
    [Tooltip("Tick nếu muốn Chú Lộc trao chìa khóa khi hết thoại")]
    public bool giveKeyOnEndDialogue = true;
    public string keyItemName = "Chìa khóa phòng 403";
    public AudioClip keyReceiveSound;
    [Tooltip("Kéo model 3D chìa khóa trên tay Chú Lộc hoặc trên bàn vào đây để tự ẩn đi khi trao")]
    public GameObject keyVisualObject;

    // Trạng thái tĩnh toàn cục để các script khác (như DoorInteractable) kiểm tra
    public static bool hasRoomKey = false;

    private Animator animator;
    private NavMeshAgent navAgent;
    private bool isMoving = false;
    private bool hasArrived = false;

    // Temporarily yield movement and rotation to the dialogue.
    private bool dialoguePaused;
    private bool pausedAgent;
    private bool previousAgentStopped;
    private bool previousAgentRotation;

    // Hiển thị thông báo nhận chìa khóa trên UI
    private bool showKeyNotification = false;
    private float notificationTimer = 0f;
    private const float NOTIFICATION_DURATION = 4.5f;
    private void RestoreLocAfterConversation()
    {
        if (targetDestination == null)
        {
            Debug.LogWarning(
                "Chưa gắn Target Destination để khôi phục chú Lộc.",
                this);
            return;
        }

        if (navAgent != null &&
            navAgent.enabled &&
            navAgent.isOnNavMesh)
        {
            navAgent.isStopped = true;
            navAgent.ResetPath();

            if (!navAgent.Warp(targetDestination.position))
            {
                Debug.LogWarning(
                    "Không thể đưa chú Lộc tới điểm đích. " +
                    "Kiểm tra điểm đích có nằm trên NavMesh không.",
                    this);
                return;
            }
        }
        else
        {
            transform.position = targetDestination.position;
        }

        transform.rotation = targetDestination.rotation;

        isMoving = false;
        hasArrived = true;

        if (animator != null)
            animator.SetBool("isWalking", false);

        // Đã trao chìa khóa trước khi rời Town.
        hasRoomKey = true;

        if (keyVisualObject != null)
            keyVisualObject.SetActive(false);
    }

    void Start()
    {
        animator = GetComponent<Animator>();
        if (animator == null)
            animator = GetComponentInChildren<Animator>();

        // Kiểm tra xem có NavMeshAgent không
        navAgent = GetComponent<NavMeshAgent>();
        if (navAgent != null)
        {
            navAgent.speed = moveSpeed;
            navAgent.stoppingDistance = stopDistance;
            navAgent.angularSpeed = rotationSpeed * 60f;
            navAgent.autoBraking = true;
            
            // Điều chỉnh kích thước agent phù hợp theo Scale của NPC
            navAgent.radius = Mathf.Max(0.5f, 0.4f * (transform.lossyScale.x / 2f));
            navAgent.height = Mathf.Max(2f, 2f * (transform.lossyScale.y / 2f));
        }
        var progress = Chapter1Objectives.Instance;

        if (progress != null && progress.HasTalkedToLoc)
            RestoreLocAfterConversation();
    }

public void SetDialoguePaused(bool paused)
    {
        if (dialoguePaused == paused) return;

        dialoguePaused = paused;

        if (paused)
        {
            pausedAgent = navAgent != null && navAgent.enabled &&
                          navAgent.isOnNavMesh;
            if (pausedAgent)
            {
                previousAgentStopped = navAgent.isStopped;
                previousAgentRotation = navAgent.updateRotation;
                navAgent.isStopped = true;
                navAgent.updateRotation = false;
            }

            if (animator != null)
                animator.SetBool("isWalking", false);
        }
        else
        {
            if (pausedAgent && navAgent != null)
            {
                navAgent.updateRotation = previousAgentRotation;
                if (navAgent.enabled && navAgent.isOnNavMesh)
                    navAgent.isStopped = previousAgentStopped;
            }

            pausedAgent = false;
            if (animator != null)
                animator.SetBool("isWalking", isMoving && !hasArrived);
        }
    }


    /// <summary>
    /// Kích hoạt khi kết thúc hội thoại (Được gọi từ NPCDialogue onDialogueEnd)
    /// </summary>
    public void StartMovingAway()
    {
        // 1. Xử lý trao chìa khóa
        if (giveKeyOnEndDialogue && !hasRoomKey)
        {
            GiveKeyToPlayer();
        }

        // 2. Bắt đầu di chuyển
        if (targetDestination == null)
        {
            Debug.LogWarning("Chưa gắn Target Destination cho NPC!");
            return;
        }

        if (hasArrived || dialoguePaused) return;

        isMoving = true;

        if (navAgent != null && navAgent.isOnNavMesh)
        {
            navAgent.isStopped = false;
            navAgent.SetDestination(targetDestination.position);
        }

        if (animator != null)
        {
            animator.SetBool("isWalking", true);
        }
    }

    void GiveKeyToPlayer()
    {
        hasRoomKey = true;
        if (keyVisualObject != null) keyVisualObject.SetActive(false);

        // 1. Kích hoạt Giơ Chìa Khóa 3D trước tầm mắt (PlayerHandItemController)
        /*var handCtrl = PlayerHandItemController.Instance;
        if (handCtrl == null) handCtrl = FindObjectOfType<PlayerHandItemController>();
        if (handCtrl != null)
        {
            handCtrl.InspectKey();
        }*/

        // 2. Tìm RenderTexture từ KeyCamera nếu có
        Texture keyTex = null;
        var keyCamObj = GameObject.Find("KeyCamera");
        if (keyCamObj == null) keyCamObj = GameObject.Find("KeyIconCamera");
        if (keyCamObj != null)
        {
            var cam = keyCamObj.GetComponent<Camera>();
            if (cam != null && cam.targetTexture != null)
            {
                keyTex = cam.targetTexture;
            }
        }

        // 3. Kích hoạt Canvas UI (ItemPickupUI) đồng thời
        bool showedCanvas = false;
        var pickupUI = ItemPickupUI.Instance;
        if (pickupUI == null) pickupUI = FindObjectOfType<ItemPickupUI>();

        if (pickupUI != null)
        {
            pickupUI.ShowToast(
                keyItemName,
                "Dùng để mở căn hộ 403 ở tầng bốn.",
                keyTex
            );
            showedCanvas = true;
        }

        // 4. Nếu chưa có Canvas UI hoặc muốn chắc chắn 100% người chơi thấy thông báo
        showKeyNotification = true;
        notificationTimer = NOTIFICATION_DURATION;

        Debug.Log("<color=green>[NPC] ĐÃ TRAO CHÌA KHÓA PHÒNG 403 CHO LÂM (3D HAND + UI)!</color>");

        if (keyReceiveSound != null)
        {
            GameSettings.PlayEffectAt(keyReceiveSound, Camera.main != null ? Camera.main.transform.position : transform.position);
        }
        if (PlayerHandHold.Instance != null)
        {
            PlayerHandHold.Instance.HoldKey();
        }
    }

    void Update()
    {
        // Đếm ngược ẩn thông báo nhận chìa khóa
        if (showKeyNotification)
        {
            notificationTimer -= Time.deltaTime;
            if (notificationTimer <= 0f)
            {
                showKeyNotification = false;
            }
        }

        if (dialoguePaused || !isMoving || targetDestination == null) return;

        // TRƯỜNG HỢP 1: Dùng NavMeshAgent (Né vật cản thông minh chuẩn AI)
        if (navAgent != null && navAgent.isOnNavMesh)
        {
            float speed = navAgent.velocity.magnitude;
            if (animator != null)
            {
                animator.SetBool("isWalking", speed > 0.1f);
            }

            if (!navAgent.pathPending && navAgent.remainingDistance <= navAgent.stoppingDistance)
            {
                ArrivedAtDestination();
            }
            return;
        }

        // TRƯỜNG HỢP 2: Tự né vật cản bằng Raycast (Dự phòng nếu chưa Bake NavMesh)
        MoveWithObstacleAvoidance();
    }

    void MoveWithObstacleAvoidance()
    {
        Vector3 targetPos = targetDestination.position;
        Vector3 desiredDir = (targetPos - transform.position);
        desiredDir.y = 0f;

        float distance = desiredDir.magnitude;
        if (distance <= stopDistance)
        {
            ArrivedAtDestination();
            return;
        }

        desiredDir.Normalize();
        Vector3 moveDir = desiredDir;

        // Bắn 3 tia cảm biến (thẳng, trái 35 độ, phải 35 độ) để phát hiện chướng ngại vật
        float sensorDist = 2.5f;
        RaycastHit hit;
        Vector3 rayOrigin = transform.position + Vector3.up * 1f;

        bool hitForward = Physics.Raycast(rayOrigin, transform.forward, out hit, sensorDist);
        bool hitLeft = Physics.Raycast(rayOrigin, Quaternion.Euler(0, -35, 0) * transform.forward, sensorDist);
        bool hitRight = Physics.Raycast(rayOrigin, Quaternion.Euler(0, 35, 0) * transform.forward, sensorDist);

        if (hitForward || hitLeft || hitRight)
        {
            // Nếu có vật cản bên trái thì lách sang phải, và ngược lại
            if (hitLeft && !hitRight)
                moveDir = Quaternion.Euler(0, 45, 0) * transform.forward;
            else if (hitRight && !hitLeft)
                moveDir = Quaternion.Euler(0, -45, 0) * transform.forward;
            else
                moveDir = Quaternion.Euler(0, 60, 0) * transform.forward;
        }

        // Xoay mượt mà theo hướng đi
        if (moveDir != Vector3.zero)
        {
            Quaternion targetRot = Quaternion.LookRotation(moveDir);
            transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, rotationSpeed * Time.deltaTime);
        }

        // Bước tới
        transform.position += transform.forward * moveSpeed * Time.deltaTime;

        if (animator != null)
        {
            animator.SetBool("isWalking", true);
        }
    }

    void ArrivedAtDestination()
    {
        isMoving = false;
        hasArrived = true;

        if (navAgent != null && navAgent.enabled && navAgent.isOnNavMesh)
        {
            navAgent.isStopped = true;
        }

        if (animator != null)
        {
            animator.SetBool("isWalking", false);
        }

        // Xoay mặt đúng theo góc nhìn của điểm đích
        transform.rotation = targetDestination.rotation;
    }

    void OnGUI()
    {
        // Hiển thị Banner thông báo nhận chìa khóa
        if (showKeyNotification)
        {
            float boxWidth = 420f;
            float boxHeight = 70f;
            float x = (Screen.width - boxWidth) / 2f;
            float y = 50f;

            // Nền tối trong suốt
            Color prevColor = GUI.color;
            GUI.color = new Color(0.1f, 0.1f, 0.1f, 0.88f);
            GUI.DrawTexture(new Rect(x, y, boxWidth, boxHeight), Texture2D.whiteTexture);
            GUI.color = prevColor;

            var titleStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 18,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            titleStyle.normal.textColor = new Color(1f, 0.85f, 0.2f); // Màu vàng gold

            var descStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 14,
                fontStyle = FontStyle.Normal,
                alignment = TextAnchor.MiddleCenter
            };
            descStyle.normal.textColor = Color.white;

            GUI.Label(new Rect(x, y + 10f, boxWidth, 26f), $"🗝️ ĐÃ NHẬN: {keyItemName.ToUpper()}", titleStyle);
            GUI.Label(new Rect(x, y + 36f, boxWidth, 22f), "Dùng để mở căn hộ 403 ở tầng bốn", descStyle);
        }
    }
}
