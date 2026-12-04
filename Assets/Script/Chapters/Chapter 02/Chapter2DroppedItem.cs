using UnityEngine;

[RequireComponent(typeof(BoxCollider))]
public sealed class Chapter2DroppedItem : MonoBehaviour, IWorldInteraction
{
    private Chapter2Inventory inventory;
    private Chapter2Inventory.Item item;
    private BoxCollider hitbox;

    public int InteractionPriority => 157;
    public Vector3 InteractionPosition => hitbox.bounds.center;

    private void Awake()
    {
        hitbox = GetComponent<BoxCollider>();
        hitbox.isTrigger = true;
    }

    private void OnEnable() => WorldInteractionRegistry.Register(this);
    private void OnDisable() => WorldInteractionRegistry.Unregister(this);

    internal bool SetUp(Chapter2Inventory owner, Chapter2Inventory.Item id, GameObject model)
    {
        inventory = owner;
        item = id;
        var visual = Instantiate(model, transform);
        foreach (var collider in visual.GetComponentsInChildren<Collider>(true))
            collider.enabled = false;
        foreach (var light in visual.GetComponentsInChildren<Light>(true))
            light.enabled = false;

        var renderers = visual.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0)
            return false;

        var bounds = Measure(renderers);
        float size = Mathf.Max(bounds.size.x, bounds.size.y, bounds.size.z);
        if (size <= .001f)
            return false;

        float length = item == Chapter2Inventory.Item.Flashlight ? .24f : .16f;
        visual.transform.localScale *= length / size;
        bounds = Measure(renderers);
        visual.transform.position += transform.position - bounds.center +
                                     Vector3.up * (bounds.extents.y + .008f);
        hitbox.center = Vector3.up * .07f;
        hitbox.size = new Vector3(.27f, .14f, .27f);
        return true;
    }

    private static Bounds Measure(Renderer[] renderers)
    {
        var bounds = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++)
            bounds.Encapsulate(renderers[i].bounds);
        return bounds;
    }

    public string GetInteractionText() => "Nhặt lại " + Chapter2Inventory.ItemName(item);

    public bool CanInteract() => inventory != null &&
        Chapter3ApartmentEvidence.LookingAt(ApartmentSceneTraveller.Instance, hitbox, 2f);

    public void Interact()
    {
        if (CanInteract())
            inventory.PickBackUp(item, this);
    }
}

