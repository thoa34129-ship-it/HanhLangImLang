using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(BoxCollider))]
public class Chapter2MaintenanceKeysPickup : MonoBehaviour, IWorldInteraction
{
    public GameObject keyVisual;
    public AudioClip pickupSound;
    [Min(0.1f)] public float interactDistance = 2f;

    private BoxCollider hitbox;

    public int InteractionPriority => 155;
    public Vector3 InteractionPosition => hitbox != null ? hitbox.bounds.center : transform.position;
    public string GetInteractionText() => "Lấy chùm chìa khóa";

    private void Awake()
    {
        hitbox = GetComponent<BoxCollider>();
        hitbox.isTrigger = true;
    }

    private void OnEnable() => WorldInteractionRegistry.Register(this);
    private void OnDisable() => WorldInteractionRegistry.Unregister(this);

    private void Update()
    {
        var story = Chapter2Progress.Instance;
        if (story != null && story.HasMaintenanceKeys && hitbox.enabled)
            HideCollectedKeys();
    }

    public bool CanInteract()
    {
        var story = Chapter2Progress.Instance;
        var player = ApartmentSceneTraveller.Instance;
        if (story == null || story.HasMaintenanceKeys ||
            story.Step != Chapter2Progress.StoryStep.FindMaintenanceKeys ||
            player == null || player.IsTravelling || player.PlayerCamera == null ||
            hitbox == null || !hitbox.enabled || keyVisual == null ||
            !keyVisual.transform.IsChildOf(transform) || keyVisual == gameObject ||
            !keyVisual.activeInHierarchy || PauseMenuController.InputBlocked ||
            NPCDialogue.AnyDialogueActive || Time.timeScale <= 0f)
            return false;

        Transform camera = player.PlayerCamera.transform;
        var ray = new Ray(camera.position, camera.forward);
        if (!hitbox.Raycast(ray, out RaycastHit hit, interactDistance))
            return false;

        foreach (var blocker in Physics.RaycastAll(ray, hit.distance + 0.001f,
                     Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            Transform obstacle = blocker.collider.transform;
            if (obstacle.IsChildOf(player.transform) || obstacle.IsChildOf(transform))
                continue;
            if (blocker.distance + 0.005f < hit.distance)
                return false;
        }
        return true;
    }

    public void Interact()
    {
        if (!CanInteract() || !Chapter2Progress.Instance.TryCollectMaintenanceKeys())
            return;

        PlayerInteractor.ConsumeThisFrame();
        if (pickupSound != null)
            GameSettings.PlayEffectAt(pickupSound, hitbox.bounds.center);
        HideCollectedKeys();
     
    }

    private void HideCollectedKeys()
    {
        hitbox.enabled = false;
        if (keyVisual != null && keyVisual != gameObject && keyVisual.transform.IsChildOf(transform))
            keyVisual.SetActive(false);
    }
}
