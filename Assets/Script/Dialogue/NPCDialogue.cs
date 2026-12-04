using UnityEngine.Events;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Gắn script này vào NPC (ví dụ: Người quản lý chung cư).
/// Người chơi lại gần nhìn vào NPC bấm E để bắt đầu cuộc trò chuyện.
/// </summary>
public class NPCDialogue : MonoBehaviour, IWorldInteraction
{
    [Header("Điểm camera nhìn khi hội thoại")]
    public Transform conversationLookTarget;
    public float preparationDelay = 0f;

    public UnityEvent onDialogueStarted = new UnityEvent();
    public UnityEvent onDialogueClosed = new UnityEvent();

    private bool isPreparingDialogue;
    private bool previousLookEnabled;
    private Coroutine preparationRoutine;
    [System.Serializable]
    public class DialogueLine
    {
        [Tooltip("Tên người nói (ví dụ: Người quản lý, Lâm...)")]
        public string speaker;

        [TextArea(2, 5)]
        [Tooltip("Nội dung lời thoại")]
        public string content;
    }

    [Header("Thông tin NPC")]
    public string npcDisplayName = "Người quản lý";
    public float interactDistance = 2.5f;
    public KeyCode interactKey = KeyCode.E;

    [Header("Kịch bản hội thoại chính (Lần đầu gặp)")]
    public List<DialogueLine> dialogueLines = new List<DialogueLine>();

    [Header("Kịch bản lặp lại (Khi nói chuyện lại sau đó)")]
    [Tooltip("Lời thoại nhắc nhở ngắn khi người chơi nói chuyện lại")]
    public List<DialogueLine> repeatDialogueLines = new List<DialogueLine>();

    [Header("Hiệu ứng chữ")]
    [Tooltip("Tốc độ chạy từng ký tự (giây mỗi chữ, để 0 nếu muốn hiện ngay lập tức)")]
    public float typeSpeed = 0.025f;

    [Header("Quay về phía người chơi")]
    [Tooltip("Tốc độ quay ngang khi nói chuyện, tính bằng độ mỗi giây.")]
    [Min(0f)] public float dialogueTurnSpeed = 240f;

    private NPCMoveAway npcMover;
    private OpeningGuidance dialogueUI;
    private int dialogueStartFrame = -1;

    [Header("Âm thanh (tùy chọn)")]
    public AudioClip dialogueAdvanceSound;

    [Header("Sự kiện sau khi thoại")]
    public UnityEvent onDialogueEnd; // Tiếng click nhẹ khi qua câu tiếp theo

    private Transform playerCamera;
    private PlayerMovement playerMovement;
    private FirstPersonCamera playerLook;
    private AudioSource audioSource;
    private Collider npcCollider;

    // Trạng thái hội thoại
    private bool isDialogueActive = false;
    private int currentLineIndex = 0;
    private bool hasCompletedFirstDialogue = false;
    private List<DialogueLine> activeDialogueList;

    // Typewriter
    private string currentDisplayedText = "";
    private bool isTyping = false;
    private Coroutine typingCoroutine;
    public bool requireLuggageBeforeTalking;
    bool IsStoryInteractionAllowed()
    {
        if (!requireLuggageBeforeTalking)
            return true;

        return Chapter1Objectives.Instance != null &&
               Chapter1Objectives.Instance.CanTalkToLoc;
    }

    void Start()
    {
        npcCollider = GetComponent<Collider>();
        if (npcCollider == null)
        {
            var cap = gameObject.AddComponent<CapsuleCollider>();
            cap.height = 2f;
            cap.center = new Vector3(0, 1f, 0);
            npcCollider = cap;
        }

        if (dialogueAdvanceSound != null)
        {
            audioSource = GetComponent<AudioSource>();
            if (audioSource == null)
            {
                audioSource = gameObject.AddComponent<AudioSource>();
                GameSettings.Route(audioSource, GameSettings.Channel.Effects);
                audioSource.spatialBlend = 0f; // 2D sound for UI dialogue
            }
        }

        FindPlayer();
        var progress = Chapter1Objectives.Instance;

        if (requireLuggageBeforeTalking &&
            progress != null &&
            progress.HasTalkedToLoc)
        {
            hasCompletedFirstDialogue = true;
        }
    }

    void FindPlayer()
    {
        var playerObj = GameObject.Find("Player");
        if (playerObj != null)
        {
            playerMovement = playerObj.GetComponent<PlayerMovement>();
            playerLook = playerObj.GetComponentInChildren<FirstPersonCamera>();
        }

        Camera cam = Camera.main;
        if (cam == null && ApartmentSceneTraveller.Instance != null)
            cam = ApartmentSceneTraveller.Instance.PlayerCamera;
        if (cam == null)
            cam = FindObjectOfType<Camera>();

        if (cam != null)
            playerCamera = cam.transform;
    }

    Vector3 GetNpcCenter()
    {
        if (npcCollider != null)
            return npcCollider.bounds.center;
        return transform.position + Vector3.up * 1f;
    }

    public bool CanInteract()
    {
        if (AnyDialogueActive || !IsStoryInteractionAllowed())
            return false;

        if (PlayerHandHold.Instance != null &&
            PlayerHandHold.Instance.BlocksWorldInteraction)
            return false;

        if (playerCamera == null)
        {
            FindPlayer();
            if (playerCamera == null) return false;
        }

        Vector3 npcCenter = GetNpcCenter();
        Vector3 cameraFlat = playerCamera.position;
        cameraFlat.y = 0f;
        Vector3 npcFlat = npcCenter;
        npcFlat.y = 0f;

        float scaleFactor = Mathf.Max(1f, transform.lossyScale.y / 2f);
        float effectiveDistance = interactDistance * scaleFactor;

        if (Vector3.Distance(cameraFlat, npcFlat) > effectiveDistance)
            return false;

        if (!Physics.Raycast(
            playerCamera.position, playerCamera.forward,
            out RaycastHit hit, effectiveDistance + 2f,
            Physics.DefaultRaycastLayers,
            QueryTriggerInteraction.Collide))
            return false;

        return hit.transform == transform ||
               hit.transform.IsChildOf(transform);
    }

    private void Update()
    {
        if (PauseMenuController.InputBlocked)
            return;
        if (!isDialogueActive || isPreparingDialogue)
            return;

        if (dialogueUI == null || !dialogueUI.OwnsNPCDialogue(this))
        {
            CancelDialogue();
            return;
        }

        if (Time.frameCount <= dialogueStartFrame) return;

        if (Input.GetKeyDown(interactKey) ||
            Input.GetKeyDown(KeyCode.Space) ||
            Input.GetMouseButtonDown(0))
        {
            PlayerInteractor.ConsumeThisFrame();
            AdvanceDialogue();
        }
    }

    void LateUpdate()
    {
        if (!isDialogueActive || playerCamera == null) return;

        Vector3 direction = playerCamera.position - transform.position;
        direction.y = 0f;
        if (direction.sqrMagnitude < 0.001f) return;

        Quaternion targetRotation = Quaternion.LookRotation(direction);
        transform.rotation = Quaternion.RotateTowards(
            transform.rotation,
            targetRotation,
            dialogueTurnSpeed * Time.deltaTime
        );
    }


    public void StartDialogue()
    {
        if (PlayerHandHold.Instance != null &&
        PlayerHandHold.Instance.BlocksWorldInteraction)
        {
            return;
        }

        if (isDialogueActive || AnyDialogueActive) return;
        if (!IsStoryInteractionAllowed()) return;

        if (!hasCompletedFirstDialogue ||
            repeatDialogueLines == null ||
            repeatDialogueLines.Count == 0)
        {
            activeDialogueList = dialogueLines;
        }
        else
        {
            activeDialogueList = repeatDialogueLines;
        }

        if (activeDialogueList == null ||
            activeDialogueList.Count == 0)
            return;

        FindPlayer();
        if (playerCamera == null) return;

        dialogueUI = OpeningGuidance.Instance;
        if (dialogueUI == null || !dialogueUI.TryBeginNPCDialogue(this))
        {
            Debug.LogWarning(
                "NPCDialogue: kiểm tra OpeningGuidance trên GameHUD " +
                "và các ô StoryDialoguePanel, SpeakerText, StoryCueText. " +
                "Không bắt đầu thoại khi UI thiếu hoặc tài xế còn nói.", this);
            dialogueUI = null;
            return;
        }

        npcMover = GetComponent<NPCMoveAway>();

        if (npcMover != null)
            npcMover.SetDialoguePaused(true);

        // Chỉ bật sau khi đã chuẩn bị xong.
        isDialogueActive = true;
        AnyDialogueActive = true;
        currentLineIndex = 0;
        dialogueStartFrame = Time.frameCount;
        PlayerInteractor.ConsumeThisFrame();

        BeginPresentation();
    }
    private void BeginPresentation()
    {
        previousLookEnabled =
            playerLook != null && playerLook.enabled;

        LockPlayer(true);

        isPreparingDialogue = preparationDelay > 0f;

        if (isPreparingDialogue && playerLook != null)
            playerLook.enabled = false;

        onDialogueStarted?.Invoke();

        if (isPreparingDialogue)
        {
            preparationRoutine =
                StartCoroutine(ShowAfterPreparation());
        }
        else
        {
            ShowCurrentLine();
        }
    }

    private IEnumerator ShowAfterPreparation()
    {
        yield return PauseClock.WaitRealtime(
            preparationDelay);

        preparationRoutine = null;
        isPreparingDialogue = false;

        if (!isDialogueActive)
            yield break;

        if (playerLook != null)
            playerLook.enabled = previousLookEnabled;

        ShowCurrentLine();
    }

    private void StopPresentationDelay()
    {
        if (preparationRoutine != null)
        {
            StopCoroutine(preparationRoutine);
            preparationRoutine = null;
        }

        if (isPreparingDialogue && playerLook != null)
        {
            var player = ApartmentSceneTraveller.Instance;

            if (player == null || !player.IsTravelling)
                playerLook.enabled = previousLookEnabled;
        }

        isPreparingDialogue = false;
    }
    void ShowCurrentLine()
    {
        if (currentLineIndex < 0 || currentLineIndex >= activeDialogueList.Count)
        {
            EndDialogue();
            return;
        }

        string fullText = activeDialogueList[currentLineIndex].content ?? "";

        if (typeSpeed > 0f)
        {
            if (typingCoroutine != null) StopCoroutine(typingCoroutine);
            typingCoroutine = StartCoroutine(TypeText(fullText));
        }
        else
        {
            currentDisplayedText = fullText;
            isTyping = false;
            RefreshDialogueCanvas();
        }
    }

    IEnumerator TypeText(string text)
    {
        isTyping = true;
        currentDisplayedText = "";
        RefreshDialogueCanvas();
        foreach (char c in text)
        {
            currentDisplayedText += c;
            RefreshDialogueCanvas();
            yield return new WaitForSeconds(typeSpeed);
        }
        isTyping = false;
        RefreshDialogueCanvas();
    }

    void AdvanceDialogue()
    {
        // Nếu đang chạy chữ dở, bấm phím sẽ hiện ngay toàn bộ câu thoại
        if (isTyping)
        {
            if (typingCoroutine != null) StopCoroutine(typingCoroutine);
            currentDisplayedText = activeDialogueList[currentLineIndex].content;
            isTyping = false;
            RefreshDialogueCanvas();
            return;
        }

        if (audioSource != null && dialogueAdvanceSound != null)
        {
            audioSource.PlayOneShot(dialogueAdvanceSound);
        }

        currentLineIndex++;
        if (currentLineIndex < activeDialogueList.Count)
        {
            ShowCurrentLine();
        }
        else
        {
            EndDialogue();
        }
    }

    public void EndDialogue()
    {
        // Avoid duplicate rewards/events if called after dialogue has closed.
        if (!isDialogueActive) return;
        StopPresentationDelay();

        isDialogueActive = false;
        AnyDialogueActive = false;
        PlayerInteractor.ConsumeThisFrame();
        hasCompletedFirstDialogue = true;
        currentDisplayedText = "";
        isTyping = false;

        if (typingCoroutine != null)
        {
            StopCoroutine(typingCoroutine);
            typingCoroutine = null;
        }

        LockPlayer(false);
        if (npcMover != null)
            npcMover.SetDialoguePaused(false);

        ReleaseDialogueCanvas();
        onDialogueClosed?.Invoke();

        // Preserve existing key, movement and objective callbacks.
        onDialogueEnd?.Invoke();
    }

    void OnDisable()
    {
        WorldInteractionRegistry.Unregister(this);
        CancelDialogue();
    }

    private void CancelDialogue()
    {
        if (!isDialogueActive) return;
        StopPresentationDelay();

        // Cancel safely without completing the dialogue or granting a key.
        isDialogueActive = false;
        AnyDialogueActive = false;
        PlayerInteractor.ConsumeThisFrame();
        isTyping = false;
        currentDisplayedText = "";
        if (typingCoroutine != null)
        {
            StopCoroutine(typingCoroutine);
            typingCoroutine = null;
        }

        LockPlayer(false);
        if (npcMover != null)
            npcMover.SetDialoguePaused(false);
        ReleaseDialogueCanvas();
        onDialogueClosed?.Invoke();
    }


    void LockPlayer(bool isLocked)
    {
        if (playerMovement != null)
            playerMovement.enabled = !isLocked;

        if (playerLook != null)
        {
            playerLook.dialogueTarget = isLocked
                ? conversationLookTarget
                : null;
        }

        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }
    private void RefreshDialogueCanvas()
    {
        if (!isDialogueActive || dialogueUI == null ||
            activeDialogueList == null ||
            currentLineIndex < 0 ||
            currentLineIndex >= activeDialogueList.Count)
            return;

        var line = activeDialogueList[currentLineIndex];
        dialogueUI.ShowNPCDialogue(
            this, line.speaker, currentDisplayedText, isTyping, interactKey);
    }

    private void ReleaseDialogueCanvas()
    {
        if (dialogueUI != null)
            dialogueUI.ReleaseNPCDialogue(this);
        dialogueUI = null;
    }

    private void OnEnable()
    {
        WorldInteractionRegistry.Register(this);
    }

    public static bool AnyDialogueActive { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetDialogueState()
    {
        AnyDialogueActive = false;
    }

    public int InteractionPriority => 100;
    public Vector3 InteractionPosition => GetNpcCenter();

    public string GetInteractionText()
    {
        return "Nói chuyện với " + npcDisplayName;
    }

    public void Interact()
    {
        if (CanInteract()) StartDialogue();
    }

}

