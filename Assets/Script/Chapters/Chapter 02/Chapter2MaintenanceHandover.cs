using System.Collections;
using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(BoxCollider))]
public sealed class Chapter2MaintenanceHandover : MonoBehaviour, IWorldInteraction
{
    [TextArea(3, 5)] public string content;

    private BoxCollider hitbox;
    private OpeningGuidance guidance;
    private PlayerMovement movement;
    private FirstPersonCamera look;
    private bool reading;
    private bool ownsCue;

    public int InteractionPriority => 152;
    public Vector3 InteractionPosition => hitbox != null ? hitbox.bounds.center : transform.position;
    public string GetInteractionText() => "Đọc phiếu bàn giao chìa khóa";

    private void Awake() => hitbox = GetComponent<BoxCollider>();
    private void OnEnable() => WorldInteractionRegistry.Register(this);

    private void OnDisable()
    {
        WorldInteractionRegistry.Unregister(this);
        StopAllCoroutines();
        Release();
    }

    public bool CanInteract()
    {
        var progress = Chapter2Progress.Instance;
        var player = ApartmentSceneTraveller.Instance;
        if (reading || progress == null || player == null || player.IsTravelling || player.PlayerCamera == null ||
            PauseMenuController.InputBlocked || !hitbox.enabled || string.IsNullOrWhiteSpace(content) ||
            (!progress.HasMaintenanceKeys && progress.Step != Chapter2Progress.StoryStep.FindMaintenanceHandover &&
             progress.Step != Chapter2Progress.StoryStep.FindMaintenanceKeys))
            return false;

        Transform view = player.PlayerCamera.transform;
        var ray = new Ray(view.position, view.forward);
        return hitbox.Raycast(ray, out RaycastHit hit, 2.2f) &&
            !Physics.Raycast(ray, hit.distance - .005f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
    }

    public void Interact()
    {
        if (!CanInteract() || OpeningGuidance.Instance == null) return;
        var player = ApartmentSceneTraveller.Instance;
        movement = player.GetComponent<PlayerMovement>();
        look = player.GetComponentInChildren<FirstPersonCamera>();
        if (movement == null || look == null || !movement.enabled || !look.enabled) return;

        guidance = OpeningGuidance.Instance;
        PlayerInteractor.ConsumeThisFrame();
        StartCoroutine(Read());
    }

    private IEnumerator Read()
    {
        reading = true;
        movement.enabled = false;
        look.enabled = false;
        bool shown = false;
        yield return Chapter2EvidenceReadingCue.Show(guidance, content, owns =>
        {
            ownsCue = owns;
            shown |= owns;
        }, "PHIẾU BÀN GIAO CHÌA KHÓA");

        if (shown && guidance != null && guidance.isActiveAndEnabled && Chapter2Progress.Instance != null)
            Chapter2Progress.Instance.MarkMaintenanceHandoverRead();
        Release();
    }

    private void Release()
    {
        if (!reading) return;
        if (ownsCue && guidance != null) guidance.HideCue();
        if (movement != null) movement.enabled = true;
        if (look != null) look.enabled = true;
        ownsCue = reading = false;
    }
}
