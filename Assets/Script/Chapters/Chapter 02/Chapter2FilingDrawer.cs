using UnityEngine;

// Uses the project's existing E key and interaction prompt.
[DisallowMultipleComponent]
[RequireComponent(typeof(BoxCollider))]
public class Chapter2FilingDrawer : MonoBehaviour, IWorldInteraction
{
    [Header("Moving drawer (Drawer_01, Drawer_02, ...) ")]
    public Transform drawer;
    [Tooltip("Offset in the drawer parent's local space. This FBX opens toward +Z.")]
    public Vector3 openOffset = new Vector3(0f, 0f, 0.5f);
    [Min(0.1f)] public float moveDuration = 0.65f;

    [Header("Interaction")]
    [Min(0.1f)] public float interactDistance = 2f;
    public string openPrompt = "Mở ngăn hồ sơ";
    public string closePrompt = "Đóng ngăn hồ sơ";

    [Header("Optional sound")]
    public AudioSource drawerAudio;
    public AudioClip openSound;
    public AudioClip closeSound;

    public bool IsOpen { get { return wantsOpen && !moving; } }
    public bool IsMoving { get { return moving; } }
    public int InteractionPriority { get { return 140; } }
    public Vector3 InteractionPosition
    {
        get { return hitbox != null ? hitbox.bounds.center : transform.position; }
    }

    private BoxCollider hitbox;
    private Vector3 closedPosition;
    private Vector3 fromPosition;
    private Vector3 targetPosition;
    private float elapsed;
    private bool wantsOpen;
    private bool moving;

    private void Awake()
    {
        hitbox = GetComponent<BoxCollider>();
        if (drawer == null || drawer == transform || !transform.IsChildOf(drawer))
        {
            Debug.LogError("Chapter2FilingDrawer: attach this script to the Interact child and assign its parent Drawer.", this);
            enabled = false;
            return;
        }

        // Author the drawer closed in Edit Mode. Never reset its authored position.
        closedPosition = drawer.localPosition;
        hitbox.isTrigger = true;
        if (drawerAudio == null)
            drawerAudio = GetComponent<AudioSource>();
        if (drawerAudio != null)
        {
            drawerAudio.playOnAwake = false;
            drawerAudio.loop = false;
        }
    }

    private void OnEnable()
    {
        WorldInteractionRegistry.Register(this);
    }

    private void OnDisable()
    {
        WorldInteractionRegistry.Unregister(this);
    }

    public bool CanInteract()
    {
        if (drawer == null || hitbox == null || !hitbox.enabled || moving ||
            PauseMenuController.InputBlocked || Time.timeScale <= 0f)
            return false;

        var traveller = ApartmentSceneTraveller.Instance;
        Camera view = traveller != null ? traveller.PlayerCamera : Camera.main;
        if (view == null) return false;

        Ray ray = new Ray(view.transform.position, view.transform.forward);
        RaycastHit target;
        if (!hitbox.Raycast(ray, out target, interactDistance)) return false;

        // Other triggers (hints, paper hitboxes) do not block the handle.
        // Solid geometry still prevents interaction through walls or the cabinet.
        var blockers = Physics.RaycastAll(ray, target.distance + 0.001f,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        Transform playerRoot = view.transform.root;
        foreach (var blocker in blockers)
        {
            if (blocker.collider == hitbox ||
                blocker.collider.transform.IsChildOf(playerRoot)) continue;
            if (blocker.distance + 0.005f < target.distance) return false;
        }
        return true;
    }

    public string GetInteractionText()
    {
        return wantsOpen ? closePrompt : openPrompt;
    }

    public void Interact()
    {
        if (!CanInteract()) return;
        wantsOpen = !wantsOpen;
        fromPosition = drawer.localPosition;
        targetPosition = closedPosition + (wantsOpen ? openOffset : Vector3.zero);
        elapsed = 0f;
        moving = true;
        if (drawerAudio != null && wantsOpen && openSound != null)
            drawerAudio.PlayOneShot(openSound);
    }

    private void Update()
    {
        if (!moving || PauseMenuController.InputBlocked) return;
        elapsed += Time.deltaTime;
        float t = Mathf.Clamp01(elapsed / Mathf.Max(0.1f, moveDuration));
        drawer.localPosition = Vector3.Lerp(fromPosition, targetPosition,
            Mathf.SmoothStep(0f, 1f, t));
        if (t < 1f) return;

        drawer.localPosition = targetPosition;
        moving = false;
        if (drawerAudio != null && !wantsOpen && closeSound != null)
            drawerAudio.PlayOneShot(closeSound);
    }
}
