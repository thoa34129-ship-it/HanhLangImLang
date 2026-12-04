using System.Collections;
using UnityEngine;

[RequireComponent(typeof(BoxCollider))]
public class Chapter2RoomReflection : MonoBehaviour
{
    [TextArea(2, 4)]
    public string[] thoughts =
    {
        "Chú Lộc nói cuối dãy không có ai… Vậy người mình thấy tối qua là ai?",
        "Mình đã nhìn rất rõ. Cả tiếng bước chân nữa…",
        "Cứ để đồ gọn lại đã. Mình cần bình tĩnh rồi tính tiếp."
    };

    public float startDelay = 0.8f;
    public float lineDuration = 4.5f;

    [Header("Hiệu ứng chữ giống hội thoại")]
    [Min(0f)] public float typeSpeed = 0.025f;
    public bool autoAdvance = false;

    private BoxCollider area;
    private bool busy;
    private bool waitingForAdvance;
    private bool advanceRequested;
    private float acceptAdvanceAt;
    private OpeningGuidance thoughtDialogue;
    private bool controlsLocked;

    private PlayerMovement movement;
    private FirstPersonCamera look;

    private bool movementWasEnabled;
    private bool lookWasEnabled;

    private void Awake()
    {
        area = GetComponent<BoxCollider>();
        area.isTrigger = true;
    }

private void Update()
    {
        if (PauseMenuController.InputBlocked)
            return;

        if (busy)
        {
            if (waitingForAdvance &&
                Time.unscaledTime >= acceptAdvanceAt &&
                (Input.GetKeyDown(KeyCode.E) ||
                 Input.GetKeyDown(KeyCode.Space)))
            {
                advanceRequested = true;
                PlayerInteractor.ConsumeThisFrame();
            }

            return;
        }

        var progress = Chapter2Progress.Instance;
        var player = ApartmentSceneTraveller.Instance;

        if (progress == null ||
            player == null ||
            progress.Step != Chapter2Progress.StoryStep.ReturnTo403 ||
            progress.RoomReflectionFinished ||
            player.IsTravelling ||
            Chapter1Continue.IsLoading ||
            NPCDialogue.AnyDialogueActive)
            return;

        var playerMovement = player.GetComponent<PlayerMovement>();
        if (playerMovement != null && !playerMovement.enabled)
            return;

        if (!area.bounds.Contains(player.BodyCenter))
            return;

        busy = true;
        StartCoroutine(PlayThoughts(progress, player));
    }

private IEnumerator PlayThoughts(
        Chapter2Progress progress,
        ApartmentSceneTraveller player)
    {
        LockControls(player);

        try
        {
            progress.BeginRoomReflection();

            yield return PauseClock.WaitRealtime(
                Mathf.Max(0f, startDelay));

            if (thoughts != null)
            {
                foreach (string line in thoughts)
                {
                    if (string.IsNullOrWhiteSpace(line))
                        continue;

                    bool shown = false;
                    while (!shown)
                    {
                        if (progress == null)
                            yield break;

                        if (!PauseMenuController.InputBlocked)
                        {
                            var dialogue = OpeningGuidance.Instance;
                            shown = dialogue != null &&
                                dialogue.TryShowThought(
                                    line, lineDuration, true, true);

                            if (shown)
                                thoughtDialogue = dialogue;
                        }

                        if (!shown)
                            yield return null;
                    }

                    thoughtDialogue.cueText.ForceMeshUpdate();
                    int total = thoughtDialogue.cueText.textInfo.characterCount;
                    bool isTyping = typeSpeed > 0f && total > 0;
                    int visible = isTyping ? 0 : total;
                    float typingElapsed = 0f;
                    float readingElapsed = 0f;

                    thoughtDialogue.UpdateThoughtReveal(visible, isTyping);

                    advanceRequested = false;
                    waitingForAdvance = true;
                    acceptAdvanceAt = Time.unscaledTime + 0.15f;

                    // Never reuse the key press that started this line.
                    yield return null;

                    while (true)
                    {
                        if (progress == null || thoughtDialogue == null)
                            yield break;

                        if (PauseMenuController.InputBlocked)
                        {
                            yield return null;
                            continue;
                        }

                        if (advanceRequested)
                        {
                            advanceRequested = false;

                            if (!isTyping)
                                break;

                            // First press reveals this line; it does not advance.
                            isTyping = false;
                            visible = total;
                            readingElapsed = 0f;
                            thoughtDialogue.UpdateThoughtReveal(total, false);
                            acceptAdvanceAt = Time.unscaledTime + 0.15f;
                        }
                        else if (isTyping)
                        {
                            typingElapsed += PauseClock.DeltaTime;
                            int nextVisible = Mathf.Clamp(
                                Mathf.FloorToInt(
                                    typingElapsed / Mathf.Max(0.001f, typeSpeed)),
                                0, total);

                            if (nextVisible != visible)
                            {
                                visible = nextVisible;
                                isTyping = visible < total;
                                thoughtDialogue.UpdateThoughtReveal(
                                    visible, isTyping);
                            }
                        }
                        else if (autoAdvance)
                        {
                            readingElapsed += PauseClock.DeltaTime;
                            if (readingElapsed >= Mathf.Max(1f, lineDuration))
                                break;
                        }

                        yield return null;
                    }

                    waitingForAdvance = false;
                    PlayerInteractor.ConsumeThisFrame();
                }
            }

            ReleaseThoughtUI();

            if (progress != null)
                progress.FinishRoomReflection();
        }
        finally
        {
            waitingForAdvance = false;
            advanceRequested = false;
            ReleaseThoughtUI();
            PlayerInteractor.ConsumeThisFrame();
            RestoreControls();
            busy = false;
        }
    }

    private void LockControls(ApartmentSceneTraveller player)
    {
        movement = player.GetComponent<PlayerMovement>();

        look = player.GetComponentInChildren<FirstPersonCamera>(
            true);

        movementWasEnabled =
            movement != null && movement.enabled;

        lookWasEnabled =
            look != null && look.enabled;

        controlsLocked = true;

        if (movement != null)
            movement.enabled = false;

        if (look != null)
            look.enabled = false;

        // Dừng animation bước đi khi nhân vật đứng suy nghĩ.
        var animator = player.GetComponentInChildren<Animator>();

        if (animator != null)
            animator.SetFloat("Speed", 0f);

        if (InteractionPromptUI.Instance != null)
            InteractionPromptUI.Instance.Hide();
    }

    private void RestoreControls()
    {
        if (!controlsLocked)
            return;

        controlsLocked = false;

        if (movement != null)
            movement.enabled = movementWasEnabled;

        if (look != null)
            look.enabled = lookWasEnabled;
    }

private void OnDisable()
    {
        StopAllCoroutines();

        waitingForAdvance = false;
        advanceRequested = false;
        ReleaseThoughtUI();

        if (controlsLocked)
            PlayerInteractor.ConsumeThisFrame();

        RestoreControls();
        busy = false;
    }


private void ReleaseThoughtUI()
    {
        if (thoughtDialogue != null)
            thoughtDialogue.HideCue();

        thoughtDialogue = null;
    }
}