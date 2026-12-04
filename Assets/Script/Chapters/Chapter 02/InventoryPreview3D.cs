using System.Collections.Generic;
using UnityEngine;

public sealed class InventoryPreview3D : MonoBehaviour
{
    [SerializeField] private Camera previewCamera;
    [SerializeField] private Transform itemPivot;

    private sealed class Entry
    {
        public Transform slot;
        public Renderer[] renderers;
    }

    private const float Spacing = 1f;
    private readonly List<Entry> entries = new List<Entry>();
    private float focus;
    private float targetFocus;
    private float focusVelocity;

    public RenderTexture Texture => previewCamera != null ? previewCamera.targetTexture : null;
    public bool IsConfigured => Texture != null && itemPivot != null &&
        LayerMask.NameToLayer("InventoryPreview") >= 0;

    public bool HasModel(int index) =>
        index >= 0 && index < entries.Count && entries[index] != null;

    public void SetModels(IReadOnlyList<GameObject> models, int selectedIndex)
    {
        foreach (var entry in entries)
        {
            if (entry == null) continue;
            entry.slot.gameObject.SetActive(false);
            Destroy(entry.slot.gameObject);
        }
        entries.Clear();

        if (!IsConfigured)
            return;

        int layer = LayerMask.NameToLayer("InventoryPreview");
        foreach (var model in models)
            entries.Add(model != null ? CreateEntry(model, layer) : null);

        focus = targetFocus = Mathf.Clamp(selectedIndex, 0, Mathf.Max(0, entries.Count - 1));
        focusVelocity = 0f;
        Layout();
    }

    private Entry CreateEntry(GameObject source, int layer)
    {
        var slot = new GameObject(source.name + " Preview").transform;
        slot.SetParent(itemPivot, false);

        var model = Instantiate(source, slot).transform;
        model.localPosition = Vector3.zero;
        model.localRotation = Quaternion.Euler(13f, -22f, 0f);

        foreach (var part in model.GetComponentsInChildren<Transform>(true))
            part.gameObject.layer = layer;
        foreach (var collider in model.GetComponentsInChildren<Collider>(true))
            collider.enabled = false;
        foreach (var light in model.GetComponentsInChildren<Light>(true))
            light.enabled = false;

        var renderers = model.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0)
        {
            Destroy(slot.gameObject);
            return null;
        }

        Bounds bounds = Measure(renderers);
        float longest = Mathf.Max(bounds.size.x, bounds.size.y, bounds.size.z);
        if (longest >= .001f)
            model.localScale *= .90f / longest;
        model.position += slot.position - Measure(renderers).center;

        return new Entry { slot = slot, renderers = renderers };
    }

    public float FocusViewportX =>
        previewCamera.WorldToViewportPoint(itemPivot.TransformPoint(new Vector3(SlotX(focus), 0f, 0f))).x;

    private float SlotX(float index)
    {
        float middle = (entries.Count - 1) * .5f;
        return (index - middle) * Spacing - (focus - middle) * .28f;
    }

    public void SetFocus(float index)
    {
        targetFocus = Mathf.Clamp(index, 0f, Mathf.Max(0, entries.Count - 1));
    }

    private void LateUpdate()
    {
        if (Mathf.Abs(focus - targetFocus) < .0005f)
        {
            if (focus == targetFocus)
                return;

            focus = targetFocus;
            focusVelocity = 0f;
        }
        else
        {
            focus = Mathf.SmoothDamp(focus, targetFocus, ref focusVelocity, .12f,
                Mathf.Infinity, Time.unscaledDeltaTime);
        }

        Layout();
    }

    private void Layout()
    {
        for (int i = 0; i < entries.Count; i++)
        {
            var entry = entries[i];
            if (entry == null) continue;

            float emphasis = Mathf.SmoothStep(0f, 1f, 1f - Mathf.Clamp01(Mathf.Abs(i - focus)));
            entry.slot.localPosition = new Vector3(SlotX(i),
                Mathf.Lerp(-.06f, .05f, emphasis), Mathf.Lerp(.14f, 0f, emphasis));
            float smaller = entries.Count == 1 ? 1f : .76f;
            entry.slot.localScale = Vector3.one * Mathf.Lerp(smaller, 1.08f, emphasis);
        }
    }

    public int ModelAt(Vector2 viewportPoint)
    {
        var ray = previewCamera.ViewportPointToRay(viewportPoint);
        float closest = float.PositiveInfinity;
        int hit = -1;
        for (int i = 0; i < entries.Count; i++)
        {
            var entry = entries[i];
            if (entry == null) continue;
            foreach (var renderer in entry.renderers)
            {
                var bounds = renderer.bounds;
                bounds.Expand(.045f);
                if (!bounds.IntersectRay(ray, out float distance) || distance >= closest) continue;
                closest = distance;
                hit = i;
            }
        }
        return hit;
    }

    private static Bounds Measure(Renderer[] renderers)
    {
        var bounds = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++)
            bounds.Encapsulate(renderers[i].bounds);
        return bounds;
    }
}
