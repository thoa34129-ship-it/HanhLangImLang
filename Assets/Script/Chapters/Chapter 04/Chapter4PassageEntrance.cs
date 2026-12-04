using System.Collections;
using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(BoxCollider))]
public sealed class Chapter4PassageEntrance : MonoBehaviour, IWorldInteraction
{
    [SerializeField] private Transform destination;
    [SerializeField] private Transform cabinet;
    [SerializeField] private Transform cabinetOpenPose;

    private enum Action { None, Open, Close, Enter }

    private const float InteractDistance = 1.8f;
    private BoxCollider hitbox;
    private BoxCollider cabinetBody;
    private Vector3 closedPosition;
    private bool sliding;
    private bool opened;

    public int InteractionPriority => 152;
    public Vector3 InteractionPosition => hitbox.bounds.center;

    private void Awake()
    {
        hitbox = GetComponent<BoxCollider>();
        if (cabinet == null)
            return;

        cabinetBody = cabinet.GetComponentInChildren<BoxCollider>();
        closedPosition = cabinet.position;
    }

    private void OnEnable() => WorldInteractionRegistry.Register(this);

    private void OnDisable()
    {
        WorldInteractionRegistry.Unregister(this);
        if (!sliding)
            return;

        StopAllCoroutines();
        if (cabinet != null)
            cabinet.position = opened && cabinetOpenPose != null ? cabinetOpenPose.position : closedPosition;

        sliding = false;
    }

    public bool CanInteract() => GetAction(ApartmentSceneTraveller.Instance) != Action.None;

    public string GetInteractionText()
    {
        return GetAction(ApartmentSceneTraveller.Instance) switch
        {
            Action.Open => "Gạt chốt và đẩy tủ điện",
            Action.Close => "Kéo tủ về chỗ cũ",
            Action.Enter when cabinet == null => "Quay lại hành lang tầng 4",
            Action.Enter => "Chui vào lối kỹ thuật",
            _ => ""
        };
    }

    private Action GetAction(ApartmentSceneTraveller player)
    {
        if (sliding || destination == null || PauseMenuController.InputBlocked ||
            NPCDialogue.AnyDialogueActive ||
            (cabinet != null && (cabinetOpenPose == null ||
                Chapter2Progress.Instance?.CanUseTechnicalPassage != true)))
            return Action.None;

        if (opened && Chapter3ApartmentEvidence.LookingAt(player, cabinetBody, InteractDistance))
            return Action.Close;

        if (!Chapter3ApartmentEvidence.LookingAt(player, hitbox, InteractDistance))
            return Action.None;

        return cabinet != null && !opened ? Action.Open : Action.Enter;
    }

    public void Interact()
    {
        var player = ApartmentSceneTraveller.Instance;
        var action = GetAction(player);
        if (action == Action.None)
            return;

        if (action == Action.Enter)
        {
            if (player.MoveWithinScene(destination) && cabinet != null)
                Chapter2Progress.Instance?.EnterTechnicalPassage();
            return;
        }

        bool opening = action == Action.Open;
        var controller = player.GetComponent<CharacterController>();
        Vector3 target = opening ? cabinetOpenPose.position : closedPosition;
        if (PlayerInSlidePath(controller, target))
        {
            OpeningGuidance.Instance?.TryShowThought("Lùi lại một chút để dịch tủ.", 2f);
            return;
        }

        StartCoroutine(SlideCabinet(target, opening, controller));
    }

    private bool PlayerInSlidePath(CharacterController player, Vector3 target)
    {
        if (player == null || !player.enabled || cabinetBody == null || !cabinetBody.enabled)
            return false;

        Bounds swept = cabinetBody.bounds;
        Bounds next = swept;
        next.center += target - cabinet.position;
        swept.Encapsulate(next);
        return swept.Intersects(player.bounds);
    }

    private IEnumerator SlideCabinet(Vector3 target, bool opening, CharacterController player)
    {
        sliding = true;
        Vector3 start = cabinet.position;
        const float duration = .8f;
        float elapsed = 0f;

        while (elapsed < duration)
        {
            float nextTime = Mathf.Min(duration, elapsed + PauseClock.DeltaTime);
            Vector3 next = Vector3.Lerp(start, target, Mathf.SmoothStep(0f, 1f, nextTime / duration));
            if (!PlayerInSlidePath(player, next))
            {
                cabinet.position = next;
                elapsed = nextTime;
            }
            yield return null;
        }

        opened = opening;
        sliding = false;
    }
}
