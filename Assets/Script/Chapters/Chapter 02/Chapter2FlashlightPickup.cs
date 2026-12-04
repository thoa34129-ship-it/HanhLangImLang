using UnityEngine;

[RequireComponent(typeof(BoxCollider))]
public class Chapter2FlashlightPickup :
    MonoBehaviour, IWorldInteraction
{
    [Header("Model đèn trên quầy")]
    public GameObject worldVisual;

    [Header("Tương tác")]
    [Min(0.1f)]
    public float interactDistance = 2.5f;

    private BoxCollider pickupCollider;
    private bool taken;

    private void Awake()
    {
        pickupCollider = GetComponent<BoxCollider>();
        pickupCollider.isTrigger = true;
    }

    private void Update()
    {
        // Đã nhận đèn rồi thì không xuất hiện lại khi quay về sảnh.
        if (!taken &&
            Chapter2Progress.IsActive &&
            Chapter2Progress.Instance.HasFlashlight)
        {
            HidePickup();
        }
    }

    public bool CanInteract()
    {
        if (taken ||
            PauseMenuController.InputBlocked ||
            NPCDialogue.AnyDialogueActive ||
            !Chapter2Progress.IsActive)
        {
            return false;
        }

        var progress = Chapter2Progress.Instance;

        if (!progress.FlashlightOffered ||
            progress.HasFlashlight ||
            progress.Step !=
                Chapter2Progress.StoryStep.AskLocAboutPower)
        {
            return false;
        }

        var player = ApartmentSceneTraveller.Instance;

        if (player == null ||
            player.IsTravelling ||
            player.PlayerCamera == null ||
            pickupCollider == null ||
            !pickupCollider.enabled)
        {
            return false;
        }

        Camera camera = player.PlayerCamera;

        bool hitSomething = Physics.Raycast(
            camera.transform.position,
            camera.transform.forward,
            out RaycastHit hit,
            interactDistance,
            Physics.DefaultRaycastLayers,
            QueryTriggerInteraction.Collide);

        return hitSomething &&
               hit.collider == pickupCollider;
    }

    public void Interact()
    {
        if (!CanInteract())
            return;

        var progress = Chapter2Progress.Instance;
        progress.ReceiveFlashlight();

        if (!progress.HasFlashlight)
            return;

        HidePickup();

        var player = ApartmentSceneTraveller.Instance;
        var guidance = OpeningGuidance.Instance;
        var flashlight = player.GetComponentInChildren<Chapter2Flashlight>(true);
        if (guidance != null && flashlight != null)
            guidance.TryShowThought(
                $"[{flashlight.toggleKey}] Lấy đèn ra và bật. Nhấn lại để tắt. " +
                $"[{flashlight.stowKey}] Cất đèn.", 6f);
    }

    private void HidePickup()
    {
        taken = true;

        if (pickupCollider != null)
            pickupCollider.enabled = false;

        if (worldVisual != null)
            worldVisual.SetActive(false);
    }

    public string GetInteractionText()
    {
        return "Lấy đèn pin";
    }

    public int InteractionPriority => 150;

    public Vector3 InteractionPosition =>
        pickupCollider != null
            ? pickupCollider.bounds.center
            : transform.position;

    private void OnEnable()
    {
        WorldInteractionRegistry.Register(this);
    }

    private void OnDisable()
    {
        WorldInteractionRegistry.Unregister(this);
    }
}