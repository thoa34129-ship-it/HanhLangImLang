using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;

public class SuitcasePickup : MonoBehaviour, IWorldInteraction
{
    public bool RestorePlacedFromSave(Chapter1SaveData save)
    {
        if (save == null || Chapter1Objectives.Instance == null)
            return false;

        pickedUp = true;
        placed = true;

        placementProgress = Chapter1Objectives.Instance;
        placedScenePath = save.scenePath;

        ShowPrompt(false);

        // Vali đã đặt không dùng các tham chiếu nhặt ở Town.
        pickupPrompt = null;
        playerCamera = null;
        leftHandHoldPoint = null;
        interactionCollider = null;

        transform.SetParent(null, true);

        transform.SetPositionAndRotation(
            save.suitcasePosition,
            Quaternion.Euler(save.suitcaseEuler));

        transform.localScale = save.suitcaseScale;

        foreach (var body in GetComponentsInChildren<Rigidbody>(true))
        {
            body.isKinematic = true;
            body.useGravity = false;
        }

        for (int i = 0; i < suitcaseColliders.Length; i++)
        {
            if (suitcaseColliders[i] != null)
            {
                suitcaseColliders[i].enabled =
                    originalColliderStates[i];
            }
        }

        DontDestroyOnLoad(gameObject);

        // Không gọi onPickedUp:
        // không phát lại lời tài xế, chú Lộc hoặc cho xe chạy lại.
        return true;
    }
    public bool IsPlaced => placed;
    public string PlacedScenePath => placedScenePath;
    [Header("Tham chiếu")]
    public Camera playerCamera;
    public TMP_Text pickupPrompt;
    public Transform leftHandHoldPoint;
    public Collider interactionCollider;
    public CarTrunkInteraction carTrunk;
    [Header("Nhặt hành lý")]
    public float pickupDistance = 20f;
    public UnityEvent onPickedUp = new UnityEvent();

    [Header("Vị trí vali trong tay")]
    public Vector3 holdPosition;
    public Vector3 holdRotation;
    private bool placed;

    private Collider[] suitcaseColliders;
    private bool[] originalColliderStates;

    private string placedScenePath;
    private Chapter1Objectives placementProgress;

    public bool IsCarried =>
        pickedUp &&
        !placed &&
        leftHandHoldPoint != null &&
        transform.IsChildOf(leftHandHoldPoint);
    private bool pickedUp;

    private void Awake()
    {
        ShowPrompt(false);

        suitcaseColliders = GetComponentsInChildren<Collider>(true);
        originalColliderStates = new bool[suitcaseColliders.Length];

        for (int i = 0; i < suitcaseColliders.Length; i++)
            originalColliderStates[i] = suitcaseColliders[i].enabled;

        SceneManager.sceneLoaded += OnPlacementSceneLoaded;
    }
    private void Start()
    {
        var progress = Chapter1Objectives.Instance;

        if (!pickedUp &&
            progress != null &&
            progress.HasPickedUpSuitcase)
        {
            if (interactionCollider != null)
                interactionCollider.enabled = false;

            gameObject.SetActive(false);
        }
    }

    public bool CanInteract()
    {
        if (pickedUp || OpeningGuidance.Instance == null ||
            !OpeningGuidance.Instance.CanTakeLuggage)
            return false;

        if (carTrunk != null && !carTrunk.CanTakeSuitcase)
            return false;

        if (playerCamera == null)
        {
            var traveller = ApartmentSceneTraveller.Instance;

            playerCamera = traveller != null
                ? traveller.PlayerCamera
                : Camera.main;
        }

        if (carTrunk != null)
        {
            return carTrunk.CanReach(
                playerCamera, interactionCollider, pickupDistance);
        }

        if (playerCamera == null ||
            !Physics.Raycast(
                playerCamera.transform.position,
                playerCamera.transform.forward,
                out RaycastHit hit,
                pickupDistance,
                Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Collide))
            return false;

        if (interactionCollider != null)
            return hit.collider == interactionCollider;

        return hit.transform == transform ||
               hit.transform.IsChildOf(transform);
    }

    private void Pickup()
    {
        if (OpeningGuidance.Instance == null ||
    !OpeningGuidance.Instance.CanTakeLuggage)
            return;
        if (pickedUp) return;
        if (carTrunk != null && !carTrunk.CanTakeSuitcase)
            return;

        if (leftHandHoldPoint == null)
        {
            Debug.LogWarning(
                "Chưa gắn Left Hand Hold Point!", this);
            return;
        }

        pickedUp = true;
        ShowPrompt(false);
        if (interactionCollider != null)
            interactionCollider.enabled = false;

        // Vali đang cầm không được va vào người chơi.
        foreach (Collider col in GetComponentsInChildren<Collider>())
            col.enabled = false;

        foreach (Rigidbody body in GetComponentsInChildren<Rigidbody>())
        {
            body.isKinematic = true;
            body.useGravity = false;
        }

        // Giữ kích thước hiện tại khi chuyển vào bàn tay.
        transform.SetParent(leftHandHoldPoint, true);
        transform.localPosition = holdPosition;
        transform.localRotation = Quaternion.Euler(holdRotation);

        // Đổi nhiệm vụ và sau này cho xe chạy đi.
        onPickedUp.Invoke();
    }
    public bool TryPlaceAt(Transform destination)
    {
        if (!IsCarried ||
            destination == null ||
            Chapter1Objectives.Instance == null)
            return false;

        placed = true;

        placementProgress = Chapter1Objectives.Instance;
        placedScenePath = destination.gameObject.scene.path;

        // Rời tay nhưng giữ kích thước hiện tại.
        transform.SetParent(null, true);
        transform.SetPositionAndRotation(
            destination.position, destination.rotation);

        // Giữ vali trong lượt chơi khi đổi scene.
        DontDestroyOnLoad(gameObject);

        // Khôi phục các collider vốn được bật trước khi nhặt.
        for (int i = 0; i < suitcaseColliders.Length; i++)
        {
            if (suitcaseColliders[i] != null)
            {
                suitcaseColliders[i].enabled =
                    originalColliderStates[i];
            }
        }

        // Rigidbody vẫn kinematic như lúc cầm:
        // vali nằm cố định, không rơi hoặc bật tung.
        ShowPrompt(false);

        return true;
    }

    private void OnPlacementSceneLoaded(
        Scene scene, LoadSceneMode mode)
    {
        if (!placed || mode != LoadSceneMode.Single)
            return;

        // Không giữ vali từ một lượt chơi đã bị hủy.
        if (placementProgress == null ||
            placementProgress != Chapter1Objectives.Instance)
        {
            Destroy(gameObject);
            return;
        }

        // Chỉ hiện vali trong scene đã đặt nó.
        gameObject.SetActive(scene.path == placedScenePath);
    }

    private void OnDestroy()
    {
        SceneManager.sceneLoaded -= OnPlacementSceneLoaded;
    }
    private void ShowPrompt(bool visible)
    {
        if (pickupPrompt != null)
            pickupPrompt.gameObject.SetActive(visible);
    }

    private void OnDisable()
    {
        WorldInteractionRegistry.Unregister(this);
        ShowPrompt(false);
    }

    private void OnEnable()
    {
        WorldInteractionRegistry.Register(this);
    }

    public int InteractionPriority => 100;

    public Vector3 InteractionPosition =>
        interactionCollider != null
            ? interactionCollider.bounds.center : transform.position;

    public string GetInteractionText()
    {
        return "Lấy hành lý";
    }

    public void Interact()
    {
        if (CanInteract()) Pickup();
    }

}

