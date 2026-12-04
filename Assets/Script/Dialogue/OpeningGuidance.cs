using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

[DefaultExecutionOrder(200)]
public class OpeningGuidance : MonoBehaviour
{
    public static OpeningGuidance Instance { get; private set; }

    [System.Serializable]
    public class CueLine
    {
        public string speaker;

        [TextArea(2, 4)]
        public string content;

        [Min(1f)]
        public float duration = 5f;
    }

    [Header("Giao diện")]
    public GameObject dialoguePanel;
    public TMP_Text speakerText;
    public TMP_Text cueText;
    public TMP_Text continueHint;


    [Header("Điểm nhìn tài xế")]
    public Transform driverLookTarget;
    [Header("Animation tài xế")]
    public Animator driverAnimator;
    public CarArrivalSequence carArrival;

    [Header("Lời tài xế khi tới nơi")]
    public CueLine[] arrivalLines =
    {
        new CueLine
        {
            speaker = "TÀI XẾ",
            content = "Đến rồi. Khu chung cư cậu thuê ở ngay đây.",
            duration = 5f
        },
        new CueLine
        {
            speaker = "LÂM",
            content = "Vâng, cảm ơn bác. Cháu lấy hành lý rồi bác đi nhé.",
            duration = 5f
        },
        new CueLine
        {
            speaker = "TÀI XẾ",
            content = "Ừ, vali còn trong cốp. Cậu nhớ lấy đủ đồ.",
            duration = 5f
        },
        new CueLine
        {
            speaker = "LÂM",
            content = "Dạ, cháu cảm ơn.",
            duration = 3f
        }
    };

    [Header("Chú Lộc gọi sau khi lấy vali")]
    public CueLine[] locCallLines =
    {
        new CueLine
        {
            speaker = "NGƯỜI ĐÀN ÔNG",
            content = "Cậu tới nhận phòng phải không? Qua đây nhé.",
            duration = 5f
        }
    };

    public bool HasFinishedDriverConversation { get; private set; }

    // Không cho cùng một lần nhấn E vừa kết thúc bước trước
    // vừa lấy vali.
    public bool CanTakeLuggage =>
     HasFinishedDriverConversation &&
     (carArrival == null || !carArrival.HoldsPlayer) &&
     Time.frameCount > driverEndFrame;

    private bool thoughtWaitsForContinue;
    private Coroutine cueRoutine;
    // NPC borrows the existing Canvas; only its owner may update/release it.
    private NPCDialogue npcCanvasOwner;
    private bool locCalled;
    private bool driverConversationActive;
    private int driverEndFrame = -1;

    private PlayerMovement introMovement;
    private FirstPersonCamera introLook;
    private bool movementWasEnabled;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(this);
            return;
        }

        Instance = this;
        SetVisible(false);
        if (!TryGetComponent<StorySubtitleSettings>(out _)) gameObject.AddComponent<StorySubtitleSettings>();
    }

    private void Start()
    {
        var save = Chapter1Continue.ForScene(
    SceneManager.GetActiveScene().path);

        if (save != null)
        {
            HasFinishedDriverConversation =
                save.driverConversationFinished;

            locCalled = save.progress.currentStep >= 1;
            return;
        }
        if (SceneManager.GetActiveScene().name != "Town")
        {
            HasFinishedDriverConversation = true;
            return;
        }

        StartDriverConversation();
    }

    private bool HasValidUI()
    {
        return dialoguePanel != null &&
               speakerText != null &&
               cueText != null;
    }

    private bool HasValidLines(CueLine[] lines)
    {
        if (lines == null)
            return false;

        foreach (CueLine line in lines)
        {
            if (line != null &&
                !string.IsNullOrWhiteSpace(line.content))
                return true;
        }

        return false;
    }

    private void StartDriverConversation()
    {
        GameObject player = ApartmentSceneTraveller.Instance != null
            ? ApartmentSceneTraveller.Instance.gameObject
            : GameObject.Find("Player");

        if (player == null || driverLookTarget == null ||
            !HasValidUI() || !HasValidLines(arrivalLines))
        {
            Debug.LogError(
                "OpeningGuidance: thiếu Player, điểm nhìn hoặc UI/thoại.",
                this);
            return;
        }

        introMovement = player.GetComponent<PlayerMovement>();
        introLook =
            player.GetComponentInChildren<FirstPersonCamera>(true);

        if (introMovement == null ||
            introLook == null ||
            !introLook.enabled)
        {
            Debug.LogError(
                "OpeningGuidance: kiểm tra điều khiển Player.",
                this);
            return;
        }

        HideCue();
        movementWasEnabled = introMovement.enabled;

        if (carArrival != null)
        {
            if (!carArrival.BeginSeated(player))
                return;
        }
        else
        {
            introMovement.enabled = false;
            introLook.dialogueTarget = driverLookTarget;
        }

        driverConversationActive = true;

        Animator animator = player.GetComponentInChildren<Animator>();

        if (animator != null)
            animator.SetFloat("Speed", 0f);

        cueRoutine = StartCoroutine(
            ShowLines(arrivalLines, 1f, true));
    }

    public void CallLoc()
    {
        // Chỉ gọi sau đoạn tài xế, và chỉ gọi một lần.
        if (locCalled || !CanTakeLuggage ||
            npcCanvasOwner != null || NPCDialogue.AnyDialogueActive)
            return;

        if (!HasValidUI() || !HasValidLines(locCallLines))
        {
            Debug.LogWarning(
                "OpeningGuidance: thiếu UI hoặc câu gọi của chú Lộc.",
                this);
            return;
        }

        locCalled = true;
        HideCue();

        // Câu gọi từ xa không khóa người chơi.
        cueRoutine = StartCoroutine(
            ShowLines(locCallLines, 0.8f, false));
    }

    private IEnumerator ShowLines(
    CueLine[] lines,
    float delay,
    bool completesDriverConversation)
    {
        yield return PauseClock.WaitRealtime(delay);

        foreach (CueLine line in lines)
        {
            if (line == null ||
                string.IsNullOrWhiteSpace(line.content))
                continue;

            speakerText.text = line.speaker;
            cueText.text = line.content;

            if (continueHint != null)
                continueHint.text = "[E / Space] Tiếp tục";

            SetVisible(true);
            if (completesDriverConversation &&
    driverAnimator != null &&
    string.Equals(
        line.speaker?.Trim(),
        "TÀI XẾ",
        System.StringComparison.OrdinalIgnoreCase))
            {
                driverAnimator.ResetTrigger("Talk");
                driverAnimator.SetTrigger("Talk");
            }

            if (completesDriverConversation)
            {
                // Tránh một lần nhấn bị dùng cho hai câu liên tiếp.
                float acceptInputAt = Time.unscaledTime + 0.2f;

                yield return null;

                while (true)
                {
                    if (PauseMenuController.InputBlocked)
                    {
                        yield return null;
                        continue;
                    }

                    bool pressed =
                        Input.GetKeyDown(KeyCode.E) ||
                        Input.GetKeyDown(KeyCode.Space) ||
                        Input.GetMouseButtonDown(0);

                    if (Time.unscaledTime >= acceptInputAt && pressed)
                        break;

                    yield return null;
                }
            }
            else
            {
                // Câu gọi từ xa của chú Lộc vẫn tự ẩn.
                yield return PauseClock.WaitRealtime    (
                    Mathf.Max(1f, line.duration));
            }
        }

        SetVisible(false);
        cueRoutine = null;

        if (completesDriverConversation)
        {
            HasFinishedDriverConversation = true;
            driverEndFrame = Time.frameCount;
            ReleaseDriverControls();
        }
    }
    private void ReleaseDriverControls()
    {
        if (!driverConversationActive)
            return;

        driverConversationActive = false;

        if (introLook != null &&
            introLook.dialogueTarget == driverLookTarget)
        {
            introLook.dialogueTarget = null;
        }

        if (carArrival != null && carArrival.HoldsPlayer)
        {
            if (HasFinishedDriverConversation)
                carArrival.AllowExit();

            return;
        }

        if (introMovement != null)
            introMovement.enabled = movementWasEnabled;
    }
public bool TryShowThought(
        string content,
        float duration = 4f,
        bool replaceCurrent = false,
        bool waitForContinue = false)
    {
        if (!isActiveAndEnabled ||
            !HasValidUI() ||
            string.IsNullOrWhiteSpace(content) ||
            driverConversationActive ||
            npcCanvasOwner != null ||
            NPCDialogue.AnyDialogueActive)
            return false;

        if ((cueRoutine != null || thoughtWaitsForContinue) &&
            !replaceCurrent)
            return false;

        if (cueRoutine != null)
            StopCoroutine(cueRoutine);

        cueRoutine = null;
        thoughtWaitsForContinue = waitForContinue;

        speakerText.text = "LÂM";
        cueText.text = content;
        cueText.maxVisibleCharacters = int.MaxValue;

        if (waitForContinue && continueHint != null)
            continueHint.text = "[E / Space] Tiếp tục";

        SetVisible(true);

        // The owning sequence handles the timer and E/Space input.
        if (!waitForContinue)
            cueRoutine = StartCoroutine(
                HideThoughtAfter(Mathf.Max(1f, duration)));

        return true;
    }

public void UpdateThoughtReveal(int visibleCharacters, bool isTyping)
    {
        if (!thoughtWaitsForContinue ||
            npcCanvasOwner != null ||
            driverConversationActive ||
            cueText == null)
            return;

        cueText.maxVisibleCharacters = isTyping
            ? Mathf.Max(0, visibleCharacters)
            : int.MaxValue;

        if (continueHint != null)
        {
            continueHint.text = isTyping
                ? "[E / Space] Hiện nhanh"
                : "[E / Space] Tiếp tục";
        }
    }

    private IEnumerator HideThoughtAfter(float duration)
    {
        yield return new WaitForSecondsRealtime(duration);

        SetVisible(false);
        cueRoutine = null;
    }
public void HideCue()
    {
        if (cueRoutine != null)
        {
            StopCoroutine(cueRoutine);
            cueRoutine = null;
        }

        thoughtWaitsForContinue = false;

        if (cueText != null)
            cueText.maxVisibleCharacters = int.MaxValue;

        // Do not hide an NPC conversation borrowing this Canvas.
        if (npcCanvasOwner == null)
            SetVisible(false);

        ReleaseDriverControls();
    }

    public bool TryBeginNPCDialogue(NPCDialogue owner)
    {
        if (owner == null || !isActiveAndEnabled ||
            !HasValidUI() || driverConversationActive ||
            (npcCanvasOwner != null && npcCanvasOwner != owner))
            return false;

        // Cancel timed calls/thoughts, including those still waiting to appear.
        HideCue();
        npcCanvasOwner = owner;
        return true;
    }

    public bool OwnsNPCDialogue(NPCDialogue owner)
    {
        return isActiveAndEnabled && HasValidUI() &&
               owner != null && npcCanvasOwner == owner;
    }

    public void ShowNPCDialogue(
        NPCDialogue owner, string speaker, string content,
        bool isTyping, KeyCode advanceKey)
    {
        if (!OwnsNPCDialogue(owner)) return;

        speakerText.text = speaker ?? "";
        cueText.text = content ?? "";
        cueText.maxVisibleCharacters = int.MaxValue;

        if (continueHint != null)
        {
            continueHint.text = isTyping
                ? "[" + advanceKey + " / Space] Hiện nhanh"
                : "[" + advanceKey + " / Space] Tiếp tục";
        }

        SetVisible(true);
    }

    public void ReleaseNPCDialogue(NPCDialogue owner)
    {
        if (owner == null || npcCanvasOwner != owner) return;
        npcCanvasOwner = null;
        SetVisible(false);
    }

    private void SetVisible(bool visible)
    {
        if (dialoguePanel != null)
            dialoguePanel.SetActive(visible);

        if (speakerText != null)
            speakerText.gameObject.SetActive(visible);

        if (cueText != null)
            cueText.gameObject.SetActive(visible);

        if (continueHint != null)
        {
            continueHint.gameObject.SetActive(
                visible &&
                (driverConversationActive || npcCanvasOwner != null ||
                 thoughtWaitsForContinue));
        }
    }

    private void OnDisable()
    {
        if (Instance == this)
        {
            npcCanvasOwner = null;
            HideCue();
        }
    }

    private void OnDestroy()
    {
        if (Instance != this)
            return;

        HideCue();
        Instance = null;
    }

    public bool BlocksWorldInteraction =>
        driverConversationActive || Time.frameCount <= driverEndFrame;

}

