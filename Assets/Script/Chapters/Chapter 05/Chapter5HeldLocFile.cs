using UnityEngine;

// Keeps the file in Lâm's left hand while the right hand can carry the flashlight.
[DefaultExecutionOrder(440)]
public sealed class Chapter5HeldLocFile : MonoBehaviour
{
    private static readonly Vector3 Offset = new Vector3(-.035f, -.015f, .49f);

    private ApartmentSceneTraveller player;
    private PlayerMovement movement;
    private FirstPersonCamera look;
    private PlayerLedgerLeftHandPose hand;
    private Transform grip;
    private Renderer[] paper;
    private Light readingLight;
    private bool visible;
    private bool visibilityInitialized;

    internal bool Attach(ApartmentSceneTraveller owner)
    {
        grip = transform.Find("LeftHandGrip");
        if (owner == null || owner.PlayerCamera == null || grip == null) return false;

        player = owner;
        movement = owner.GetComponent<PlayerMovement>();
        look = owner.GetComponentInChildren<FirstPersonCamera>(true);
        if (movement == null || look == null) return false;

        hand = owner.GetComponent<PlayerLedgerLeftHandPose>();
        if (hand == null) hand = owner.gameObject.AddComponent<PlayerLedgerLeftHandPose>();
        paper = GetComponentsInChildren<Renderer>();
        transform.localScale *= 1.9f;

        var lightObject = new GameObject("Light on held file");
        lightObject.transform.SetParent(transform, false);
        readingLight = lightObject.AddComponent<Light>();
        readingLight.type = LightType.Spot;
        readingLight.range = .90f;
        readingLight.spotAngle = 68f;
        readingLight.innerSpotAngle = 52f;
        readingLight.intensity = 1.35f;
        readingLight.color = new Color(1f, .93f, .82f);
        SetVisible(false);
        return true;
    }

    private void LateUpdate()
    {
        if (player == null || player.PlayerCamera == null) return;
        bool canShow = !player.IsTravelling && movement.enabled && look.enabled &&
            !Chapter2Inventory.IsOpen && !NPCDialogue.AnyDialogueActive &&
            !PauseMenuController.InputBlocked;
        if (canShow)
        {
            var view = player.PlayerCamera.transform;
            transform.SetPositionAndRotation(view.position + view.rotation * Offset, view.rotation);
            readingLight.transform.SetPositionAndRotation(view.position, view.rotation);
        }
        SetVisible(canShow);
    }

    private void SetVisible(bool show)
    {
        if (visibilityInitialized && visible == show) return;
        visibilityInitialized = true;
        visible = show;
        foreach (var page in paper) page.enabled = show;
        readingLight.enabled = show;
        if (show) hand.SetTarget(grip, true, true);
        else if (hand != null) hand.ClearTarget(grip);
    }

    private void OnDisable()
    {
        if (hand != null) hand.ClearTarget(grip);
    }
}
