using System.Collections;
using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(BoxCollider))]
public sealed class Chapter5ArchiveDrawer : MonoBehaviour, IWorldInteraction
{
    [SerializeField] private string catalogueCode;
    [SerializeField] private Transform movingDrawer;
    [SerializeField] private bool contains403File;
    [SerializeField] private AudioSource drawerSound;

    private BoxCollider hitbox;
    private Vector3 closedPosition;
    private Vector3 closedHitCenter;
    private bool opened;
    private bool moving;

    public int InteractionPriority => 171;
    public Vector3 InteractionPosition => hitbox.bounds.center;

    private void Awake()
    {
        hitbox = GetComponent<BoxCollider>();
        closedHitCenter = hitbox.center;
        if (movingDrawer != null) closedPosition = movingDrawer.localPosition;
    }

    private void OnEnable() => WorldInteractionRegistry.Register(this);

    private void OnDisable()
    {
        WorldInteractionRegistry.Unregister(this);
        StopAllCoroutines();
        if (movingDrawer != null) SetPosition(opened ? 1f : 0f);
        moving = false;
    }

    private void Update()
    {
        if (!contains403File || movingDrawer == null || moving) return;
        var story = Chapter2Progress.Instance;
        if (story == null || opened == story.Opened403Archive) return;
        opened = story.Opened403Archive;
        SetPosition(opened ? 1f : 0f);
    }

    public bool CanInteract()
    {
        return movingDrawer != null && !moving && !PauseMenuController.InputBlocked &&
            Chapter2Progress.Instance?.ArchiveIsOpen == true &&
            Chapter3ApartmentEvidence.LookingAt(ApartmentSceneTraveller.Instance, hitbox, 1.65f);
    }

    public string GetInteractionText() => (opened ? "Đẩy ngăn " : "Kéo ngăn ") + catalogueCode;

    public void Interact()
    {
        if (!CanInteract()) return;
        PlayerInteractor.ConsumeThisFrame();
        StartCoroutine(Slide());
    }

    private IEnumerator Slide()
    {
        moving = true;
        bool opening = !opened;
        if (drawerSound != null) drawerSound.Play();
        const float duration = .29f;
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += PauseClock.DeltaTime;
            float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / duration));
            SetPosition(opening ? t : 1f - t);
            yield return null;
        }
        opened = opening;
        moving = false;
        if (contains403File)
        {
            var story = Chapter2Progress.Instance;
            story?.Set403ArchiveDrawer(opened);
            if (opened)
            {
                string thought = story?.HasArchiveEvidence(Chapter2Progress.ArchiveEvidence.Photos) == true
                    ? "Đúng mã trên mặt sau ảnh. Có một bìa đề số 403."
                    : "Có một bìa hồ sơ. Mình cần đối chiếu mã ngăn với tấm ảnh trên bàn.";
                OpeningGuidance.Instance?.TryShowThought(thought, 3.5f, true);
            }
        }
        else if (opened)
            OpeningGuidance.Instance?.TryShowThought("Chỉ có thẻ cư dân cũ trong ngăn này.", 2.25f);
    }

    private void SetPosition(float fraction)
    {
        Vector3 offset = Vector3.back * (.26f * fraction);
        movingDrawer.localPosition = closedPosition + offset;
        hitbox.center = closedHitCenter + offset;
    }
}
