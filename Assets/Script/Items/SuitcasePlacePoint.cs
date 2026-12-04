using UnityEngine;

[RequireComponent(typeof(BoxCollider))]
public class SuitcasePlacePoint : MonoBehaviour, IWorldInteraction
{
    private void Start()
    {
        var progress = Chapter1Objectives.Instance;

        if (progress != null && progress.HasPlacedSuitcase)
            interactionArea.enabled = false;
    }
    [Header("Vị trí vali sau khi đặt")]
    public Transform placePoint;

    [Header("Điều kiện")]
    public BoxCollider bedroomArea;
    public LightSwitch bedroomSwitch;

    [Header("Khoảng cách tương tác")]
    public float interactDistance = 2.5f;

    private BoxCollider interactionArea;

    private void Awake()
    {
        interactionArea = GetComponent<BoxCollider>();
        interactionArea.isTrigger = true;
    }

    private SuitcasePickup FindCarriedSuitcase()
    {
        var player = ApartmentSceneTraveller.Instance;

        if (player == null)
            return null;

        var suitcases =
            player.GetComponentsInChildren<SuitcasePickup>(true);

        foreach (var suitcase in suitcases)
        {
            if (suitcase.IsCarried)
                return suitcase;
        }

        return null;
    }

    public bool CanInteract()
    {
        var progress = Chapter1Objectives.Instance;
        var player = ApartmentSceneTraveller.Instance;

        if (progress == null || player == null ||
            player.IsTravelling ||
            progress.HasPlacedSuitcase ||
            !progress.HasEnteredBedroom)
            return false;

        if (placePoint == null ||
            bedroomSwitch == null ||
            !bedroomSwitch.isActiveAndEnabled ||
            bedroomSwitch.IsStarting ||
            interactionArea == null ||
            !interactionArea.enabled)
            return false;

        bool lightReady =
            bedroomSwitch.IsStableOn ||
            progress.HasRoomBeenLit(bedroomSwitch.switchId);

        if (!lightReady ||
            !IsInsideBedroom(player.BodyCenter) ||
            FindCarriedSuitcase() == null)
            return false;

        Camera camera = player.PlayerCamera;

        if (camera == null)
            return false;

        if (!Physics.Raycast(
            camera.transform.position,
            camera.transform.forward,
            out RaycastHit hit,
            interactDistance,
            Physics.DefaultRaycastLayers,
            QueryTriggerInteraction.Collide))
            return false;

        return hit.collider == interactionArea;
    }

    private bool IsInsideBedroom(Vector3 worldPoint)
    {
        if (bedroomArea == null ||
            !bedroomArea.enabled ||
            !bedroomArea.gameObject.activeInHierarchy)
            return false;

        Vector3 point =
            bedroomArea.transform.InverseTransformPoint(worldPoint)
            - bedroomArea.center;

        Vector3 halfSize = bedroomArea.size * 0.5f;

        return Mathf.Abs(point.x) <= halfSize.x &&
               Mathf.Abs(point.y) <= halfSize.y &&
               Mathf.Abs(point.z) <= halfSize.z;
    }

    public void Interact()
    {
        if (!CanInteract())
            return;

        var suitcase = FindCarriedSuitcase();

        if (suitcase == null || !suitcase.TryPlaceAt(placePoint))
            return;

        Chapter1Objectives.Instance.MarkSuitcasePlaced();
        interactionArea.enabled = false;

        if (OpeningGuidance.Instance != null)
        {
            OpeningGuidance.Instance.TryShowThought(
                "Được rồi. Nghỉ một chút thôi.",
                4f,
                replaceCurrent: true);
        }
    }

    public string GetInteractionText()
    {
        return "Đặt hành lý";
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
    }
}