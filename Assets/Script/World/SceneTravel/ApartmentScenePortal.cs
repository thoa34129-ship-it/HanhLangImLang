using UnityEngine;

[RequireComponent(typeof(BoxCollider))]
public class ApartmentScenePortal : MonoBehaviour, IWorldInteraction
{
    public bool requireRoomKey;
    public string destinationScene = "Assets/MapMain/Lobby apartment.unity";
    public string destinationSpawnId = "Hall_FromTown";
    public string prompt = "Nhan E de vao chung cu";
    public KeyCode interactKey = KeyCode.E;
    [Range(10f, 90f)] public float maximumLookAngle = 65f;
    public Transform lookTarget;
    BoxCollider area;

    void Awake()
    {
        area = GetComponent<BoxCollider>();
        area.isTrigger = true;
    }

    public bool CanInteract()
    {
        if (requireRoomKey && !NPCMoveAway.hasRoomKey)
            return false;
        var player = ApartmentSceneTraveller.Instance;
        if (player == null || player.IsTravelling || area == null ||
            Time.unscaledTime < player.NextInteractionTime ||
            !area.bounds.Contains(player.BodyCenter))
            return false;
        var camera = player.PlayerCamera;
        if (camera == null) return false;
        Vector3 target = lookTarget != null ? lookTarget.position : area.bounds.center;
        Vector3 direction = target - camera.transform.position;
        return direction.sqrMagnitude < 0.01f ||
               Vector3.Angle(camera.transform.forward, direction) <= maximumLookAngle;
    }





    private void OnEnable()
    {
        WorldInteractionRegistry.Register(this);
    }

    private void OnDisable()
    {
        WorldInteractionRegistry.Unregister(this);
    }

    // A directly aimed door/NPC/switch takes precedence over a travel area.
    public int InteractionPriority => 0;

    public Vector3 InteractionPosition =>
        lookTarget != null ? lookTarget.position :
        area != null ? area.bounds.center : transform.position;

    public string GetInteractionText()
    {
        string text = System.Text.RegularExpressions.Regex.Replace(
            prompt ?? "",
            @"^\s*(?:\[\s*E\s*\]|Nhấn\s+E|Nhan\s+E)\s*(?:để|de)?\s*",
            "",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase);

        return string.IsNullOrWhiteSpace(text)
            ? "Chuyển khu vực" : text.Trim();
    }

    public void Interact()
    {
        if (CanInteract())
            ApartmentSceneTraveller.Instance.TravelTo(
                destinationScene, destinationSpawnId);
    }

}

