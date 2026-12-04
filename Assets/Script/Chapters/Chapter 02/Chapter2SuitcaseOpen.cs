using UnityEngine;

public class Chapter2SuitcaseOpen : MonoBehaviour, IWorldInteraction
{
    public GameObject openedVisual;
    public Vector3 closedSize = new Vector3(0.65f, 0.16f, 0.45f);

    private SuitcasePickup source;
    private Renderer[] renderers;
    private Collider[] colliders;
    private bool[] rendererStates;
    private bool[] colliderStates;
    private bool applied;

    public bool IsOpen => applied && Chapter2Progress.IsActive &&
        Chapter2Progress.Instance.HasOpenedSuitcase;

    private void Awake()
    {
        if (openedVisual != null)
            openedVisual.SetActive(false);
    }

    private void Update()
    {
        if (PauseMenuController.InputBlocked)
            return;     
        if (source == null)
        {
            foreach (var candidate in FindObjectsOfType<SuitcasePickup>(true))
            {
                if (candidate.IsPlaced &&
                    candidate.PlacedScenePath == gameObject.scene.path &&
                    candidate.gameObject.activeInHierarchy)
                {
                    source = candidate;
                    break;
                }
            }
        }

        if (!applied && source != null && Chapter2Progress.IsActive &&
            Chapter2Progress.Instance.HasOpenedSuitcase)
            ShowOpened();
    }

    private bool ShowOpened()
    {
        if (applied)
            return true;

        if (source == null || openedVisual == null ||
            closedSize.x <= 0 || closedSize.y <= 0 || closedSize.z <= 0)
            return false;

        renderers = source.GetComponentsInChildren<Renderer>(true);
        colliders = source.GetComponentsInChildren<Collider>(true);

        if (renderers.Length == 0)
            return false;

        Bounds b = renderers[0].bounds;

        foreach (var renderer in renderers)
            b.Encapsulate(renderer.bounds);

        openedVisual.transform.SetPositionAndRotation(
            new Vector3(b.center.x, b.min.y, b.center.z),
            Quaternion.identity);

        openedVisual.transform.localScale = new Vector3(
            b.size.x / closedSize.x,
            b.size.y / closedSize.y,
            b.size.z / closedSize.z);

        rendererStates = new bool[renderers.Length];
        colliderStates = new bool[colliders.Length];

        for (int i = 0; i < renderers.Length; i++)
        {
            rendererStates[i] = renderers[i].enabled;
            renderers[i].enabled = false;
        }

        for (int i = 0; i < colliders.Length; i++)
        {
            colliderStates[i] = colliders[i].enabled;
            colliders[i].enabled = false;
        }

        openedVisual.SetActive(true);
        applied = true;
        return true;
    }

    public bool CanInteract()
    {
        var player = ApartmentSceneTraveller.Instance;

        if (!Chapter2Progress.IsActive ||
                !Chapter2Progress.Instance.CanArrangeRoom ||
            Chapter2Progress.Instance.Step != Chapter2Progress.StoryStep.ReturnTo403 ||
            Chapter2Progress.Instance.HasOpenedSuitcase ||
            source == null || openedVisual == null || player == null ||
            player.IsTravelling || Chapter1Continue.IsLoading ||
            player.PlayerCamera == null || NPCDialogue.AnyDialogueActive)
            return false;

        var cam = player.PlayerCamera.transform;

        var hits = Physics.RaycastAll(
            cam.position, cam.forward, 2.5f,
            Physics.DefaultRaycastLayers,
            QueryTriggerInteraction.Collide);

        System.Array.Sort(hits,
            (a, b) => a.distance.CompareTo(b.distance));

        foreach (var hit in hits)
        {
            if (hit.transform.IsChildOf(player.transform))
                continue;

            bool belongs = hit.transform == source.transform ||
                           hit.transform.IsChildOf(source.transform);

            if (hit.collider.isTrigger && !belongs)
                continue;

            return belongs;
        }

        return false;
    }

    public void Interact()
    {
        if (CanInteract() && ShowOpened())
            Chapter2Progress.Instance.MarkSuitcaseOpened();
    }

    public string GetInteractionText() => "Mở vali để sắp xếp đồ";
    public int InteractionPriority => 110;

    public Vector3 InteractionPosition =>
        source != null ? source.transform.position : transform.position;

    private void OnEnable()
    {
        WorldInteractionRegistry.Register(this);
    }

    private void OnDisable()
    {
        WorldInteractionRegistry.Unregister(this);

        if (renderers != null && rendererStates != null)
            for (int i = 0; i < renderers.Length; i++)
                if (renderers[i] != null)
                    renderers[i].enabled = rendererStates[i];

        if (colliders != null && colliderStates != null)
            for (int i = 0; i < colliders.Length; i++)
                if (colliders[i] != null)
                    colliders[i].enabled = colliderStates[i];

        if (openedVisual != null)
            openedVisual.SetActive(false);

        applied = false;
    }
}