using System.Collections;
using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(BoxCollider))]
public abstract class ChapterStoryInteraction : MonoBehaviour, IWorldInteraction
{
    [SerializeField] private string prompt;
    [SerializeField] private AudioSource soundSource;
    [SerializeField] private AudioClip actionSound;

    private BoxCollider hitbox;
    private PlayerMovement movement;
    private FirstPersonCamera look;
    private Coroutine routine;

    protected bool IsBusy { get; private set; }
    protected OpeningGuidance Guidance { get; private set; }
    protected virtual float InteractDistance => 1.85f;

    public int InteractionPriority => 175;
    public Vector3 InteractionPosition => hitbox.bounds.center;

    protected virtual void Awake() => hitbox = GetComponent<BoxCollider>();
    private void OnEnable() => WorldInteractionRegistry.Register(this);

    private void OnDisable()
    {
        WorldInteractionRegistry.Unregister(this);
        if (routine != null) StopCoroutine(routine);
        if (IsBusy)
        {
            RestorePresentation();
            UnlockControls();
        }
    }

    public bool CanInteract()
    {
        var story = Chapter2Progress.Instance;
        return story != null && !IsBusy &&
            !PauseMenuController.InputBlocked && !NPCDialogue.AnyDialogueActive &&
            IsAvailable(story) && IsTargeted(ApartmentSceneTraveller.Instance, hitbox);
    }

    protected virtual bool IsTargeted(ApartmentSceneTraveller player, BoxCollider target) =>
        Chapter3ApartmentEvidence.LookingAt(player, target, InteractDistance);

    public virtual string GetInteractionText() => prompt;

    public void Interact()
    {
        if (!CanInteract() || OpeningGuidance.Instance == null) return;
        var player = ApartmentSceneTraveller.Instance;
        movement = player.GetComponent<PlayerMovement>();
        look = player.GetComponentInChildren<FirstPersonCamera>(true);
        if (movement == null || look == null || !movement.enabled || !look.enabled) return;

        Chapter2Progress.Instance?.Inventory?.StowArchiveFile();
        Guidance = OpeningGuidance.Instance;
        IsBusy = true;
        movement.enabled = false;
        look.enabled = false;
        PlayerInteractor.ConsumeThisFrame();
        if (soundSource != null && actionSound != null) soundSource.PlayOneShot(actionSound);
        routine = StartCoroutine(Run(player, Chapter2Progress.Instance));
    }

    private IEnumerator Run(ApartmentSceneTraveller player, Chapter2Progress story)
    {
        bool completed = false;
        yield return Present(player, story, result => completed = result);
        RestorePresentation();
        UnlockControls();
        if (completed && story == Chapter2Progress.Instance) Advance(player, story);
    }

    private void UnlockControls()
    {
        IsBusy = false;
        routine = null;
        if (movement != null) movement.enabled = true;
        if (look != null) look.enabled = true;
    }

    protected abstract bool IsAvailable(Chapter2Progress story);
    protected abstract IEnumerator Present(ApartmentSceneTraveller player, Chapter2Progress story,
        System.Action<bool> complete);
    protected abstract void Advance(ApartmentSceneTraveller player, Chapter2Progress story);
    protected virtual void RestorePresentation() { }
}
