using System.Collections;
using UnityEngine;

[RequireComponent(typeof(BoxCollider))]
public class WallListenInteractable :
    MonoBehaviour, IWorldInteraction
{
    [Header("Khoảng cách nhìn và tương tác")]
    public float interactDistance = 2.8f;

    [Header("Tiếng cào sau tường")]
    public AudioSource wallSource;
    public AudioClip scratchClip;

    [Header("Tiếng bước chân ngoài cửa")]
    public AudioSource hallSource;
    public AudioClip footstepsClip;

    private BoxCollider interactionArea;
    private Coroutine routine;
    private bool busy;

    private PlayerMovement movement;
    private FirstPersonCamera playerLook;

    private bool movementWasEnabled;
    private bool lookWasEnabled;

    private void Awake()
    {
        interactionArea = GetComponent<BoxCollider>();
    }

    private void Start()
    {
        var progress = Chapter1Objectives.Instance;

        // Quay lại scene sau khi đã kiểm tra:
        // không để vùng này tiếp tục chắn tia tương tác.
        if (progress != null &&
            progress.FirstNightStage >= 3)
        {
            interactionArea.enabled = false;
        }
    }

    public bool CanInteract()
    {
        var progress = Chapter1Objectives.Instance;
        var player = ApartmentSceneTraveller.Instance;

        if (busy ||
            progress == null ||
            progress.FirstNightStage != 2 ||
            player == null ||
            player.IsTravelling ||
            player.PlayerCamera == null)
        {
            return false;
        }

        Camera camera = player.PlayerCamera;

        if (!Physics.Raycast(
            camera.transform.position,
            camera.transform.forward,
            out RaycastHit hit,
            interactDistance,
            Physics.DefaultRaycastLayers,
            QueryTriggerInteraction.Collide))
        {
            return false;
        }

        return hit.collider == interactionArea;
    }

    public void Interact()
    {
        if (!CanInteract())
            return;

        if (hallSource == null || footstepsClip == null)
        {
            Debug.LogWarning(
                "WallListenInteractable: chưa gắn đủ âm thanh.",
                this);

            return;
        }

        var player = ApartmentSceneTraveller.Instance;

        movement = player.GetComponent<PlayerMovement>();

        playerLook =
            player.GetComponentInChildren<FirstPersonCamera>();

        if (movement == null || playerLook == null)
            return;

        movementWasEnabled = movement.enabled;
        lookWasEnabled = playerLook.enabled;

        busy = true;

        // Đứng yên và giữ hướng nhìn trong lúc nghe.
        movement.enabled = false;
        playerLook.enabled = false;

        var animator = player.GetComponentInChildren<Animator>();

        if (animator != null)
            animator.SetFloat("Speed", 0f);

        if (InteractionPromptUI.Instance != null)
            InteractionPromptUI.Instance.Hide();

        Chapter1Objectives.Instance.SetGuidance(
            "Lắng nghe phía ngoài cửa…");

        routine = StartCoroutine(Listen());
    }

    private IEnumerator Listen()
    {
        // Nghe bước chân nhỏ hơn khi áp tai vào cửa.
        hallSource.Stop();
        hallSource.PlayOneShot(footstepsClip, 1f);

        yield return PauseClock.WaitRealtime(2f);

        hallSource.Stop();

        ShowThought(
            "Tiếng bước chân xa dần rồi… Chú Lộc đã dặn không được mở cửa.",
            4f);

        yield return PauseClock.WaitRealtime(4f);

        ShowThought(
            "Mình chỉ hé cửa nhìn một chút thôi…",
            4f);

        var progress = Chapter1Objectives.Instance;

        if (progress != null)
            progress.CompleteWallInspection();

        interactionArea.enabled = false;

        RestoreControls();

        busy = false;
        routine = null;

        PlayerInteractor.ConsumeThisFrame();
    }

    private void ShowThought(string content, float duration)
    {
        var dialogue = OpeningGuidance.Instance;

        if (dialogue != null)
            dialogue.TryShowThought(content, duration, true);
    }

    private void RestoreControls()
    {
        var player = ApartmentSceneTraveller.Instance;

        // Không mở điều khiển giữa lúc chuyển map.
        if (player == null || player.IsTravelling)
            return;

        if (movement != null)
            movement.enabled = movementWasEnabled;

        if (playerLook != null)
            playerLook.enabled = lookWasEnabled;
    }

    public string GetInteractionText()
    {
        return "Áp tai nghe";
    }

    public int InteractionPriority => 100;

    public Vector3 InteractionPosition =>
        interactionArea != null
            ? interactionArea.bounds.center
            : transform.position;

    private void OnEnable()
    {
        WorldInteractionRegistry.Register(this);
    }

    private void OnDisable()
    {
        WorldInteractionRegistry.Unregister(this);

        if (!busy)
            return;

        if (routine != null)
            StopCoroutine(routine);

        if (wallSource != null)
            wallSource.Stop();

        if (hallSource != null)
            hallSource.Stop();

        RestoreControls();

        routine = null;
        busy = false;
    }
}