using UnityEngine;

[DisallowMultipleComponent]
public sealed class Chapter3ApartmentDoor405 : MonoBehaviour, IWorldInteraction
{
    public Collider doorHitbox;
    public Transform destination;
    public bool isExit;
    public AudioClip openSound;
    public AudioClip lockedSound;
    public int apartmentNumber = 405;
    public Transform hallwayDestination;
    [TextArea] public string arrivalThought;
    [TextArea] public string arrivalThoughtAfterTape;

    public int InteractionPriority => 110;
    public Vector3 InteractionPosition => doorHitbox != null ? doorHitbox.bounds.center : transform.position;

    private void OnEnable() => WorldInteractionRegistry.Register(this);
    private void OnDisable() => WorldInteractionRegistry.Unregister(this);

    public bool CanInteract()
    {
        var story = Chapter2Progress.Instance;
        var player = ApartmentSceneTraveller.Instance;

        return story != null &&
            destination != null &&
            Chapter3ApartmentEvidence.LookingAt(player, doorHitbox, 2.2f);
    }

    public string GetInteractionText()
    {
        if (IsLeaving(ApartmentSceneTraveller.Instance)) return "Ra hành lang";

        var story = Chapter2Progress.Instance;
        if (CanEnter(story)) return apartmentNumber == 405 ? "Mở cửa căn 405" : "Vào căn " + apartmentNumber;
        if (apartmentNumber == 408 && story != null && (story.HasMaintenanceKeyInBag || story.Apartment408Unlocked))
            return "Kiểm tra căn 405 trước";
        return "Cửa căn " + apartmentNumber + " (đang khóa)";
    }

    public void Interact()
    {
        if (!CanInteract()) return;
        var player = ApartmentSceneTraveller.Instance;
        var story = Chapter2Progress.Instance;
        bool leaving = IsLeaving(player);
        if (!leaving && !CanEnter(story))
        {
            if (lockedSound != null) GameSettings.PlayEffectAt(lockedSound, InteractionPosition, .75f);
            return;
        }

        Transform target = leaving && hallwayDestination != null ? hallwayDestination : destination;
        string thought = null;
        if (!leaving)
            thought = story.Step == Chapter2Progress.StoryStep.FindViktorArchive &&
                !string.IsNullOrWhiteSpace(arrivalThoughtAfterTape) ? arrivalThoughtAfterTape : arrivalThought;

        if (player.MoveWithinScene(target, thought))
        {
            story.UnlockMaintenanceApartment(apartmentNumber);
            if (openSound != null)
                GameSettings.PlayEffectAt(openSound, InteractionPosition, .75f);
        }
    }

    private bool CanEnter(Chapter2Progress story)
    {
        if (story == null)
            return false;

        return apartmentNumber == 408
            ? story.CanEnterApartment408
            : (story.HasMaintenanceKeyInBag || story.Apartment405Unlocked) &&
              story.Step != Chapter2Progress.StoryStep.ClosePanelAfterScare;
    }

    private bool IsLeaving(ApartmentSceneTraveller player)
    {
        if (isExit) return true;
        if (player == null || doorHitbox == null || destination == null || hallwayDestination == null)
            return false;

        Vector3 inward = Vector3.ProjectOnPlane(destination.position - hallwayDestination.position, Vector3.up);
        return Vector3.Dot(player.BodyCenter - doorHitbox.bounds.center, inward) > 0f;
    }
}
