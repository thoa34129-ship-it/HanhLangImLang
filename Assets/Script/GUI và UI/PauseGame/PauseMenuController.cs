using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

[DefaultExecutionOrder(-10000)]
public class PauseMenuController : MonoBehaviour
{
    public static PauseMenuController Instance { get; private set; }

    public static bool IsPaused { get; private set; }

    // Chặn cả frame vừa đóng menu để click không lọt vào gameplay.
    private static int resumeFrame = -1;

    public static bool InputBlocked =>
        IsPaused || Time.frameCount == resumeFrame;

    [Header("Giao diện")]
    [SerializeField] private GameObject pauseOverlay;
    [SerializeField] private GameObject mainPanel;
    [SerializeField] private GameObject confirmQuitPanel;
    [SerializeField] private UnityEngine.UI.Button saveButton;
    [SerializeField] private TMPro.TMP_Text saveStatus;
    [SerializeField] private GameObject saveNamePanel;
    [SerializeField] private TMPro.TMP_InputField saveNameInput;
    [SerializeField] private UnityEngine.UI.Button confirmSaveButton;
    [SerializeField] private UnityEngine.UI.Button cancelSaveButton;
    [SerializeField] private TMPro.TMP_Text saveNameStatus;

    private float previousTimeScale;
    private bool previousAudioPause;
    private CursorLockMode previousCursorLock;
    private bool previousCursorVisible;
    private TMPro.TMP_Text quitLabel;
    private TMPro.TMP_Text confirmQuitLabel;

    [RuntimeInitializeOnLoadMethod(
        RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Instance = null;
        IsPaused = false;
        resumeFrame = -1;
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;

        // GameObject này phải ở ngoài cùng Hierarchy.
        DontDestroyOnLoad(gameObject);

        if (mainPanel != null)
            foreach (var button in mainPanel.GetComponentsInChildren<UnityEngine.UI.Button>(true))
                if (button.name == "QuitButton")
                    quitLabel = button.GetComponentInChildren<TMPro.TMP_Text>(true);

        if (confirmQuitPanel != null)
            foreach (var label in confirmQuitPanel.GetComponentsInChildren<TMPro.TMP_Text>(true))
                if (label.text.Trim().EndsWith("?"))
                    confirmQuitLabel = label;

        if (saveButton != null) saveButton.onClick.AddListener(OpenSaveName);
        if (confirmSaveButton != null) confirmSaveButton.onClick.AddListener(ConfirmSave);
        if (cancelSaveButton != null) cancelSaveButton.onClick.AddListener(CloseSaveName);
        if (saveNameInput != null)
        {
            saveNameInput.characterLimit = ChapterManualSaves.MaxNameLength;
            saveNameInput.onSubmit.AddListener(_ => ConfirmSave());
            saveNameInput.onValueChanged.AddListener(_ => saveNameStatus.text = string.Empty);
        }
        SetVisible(false);
    }

    private void Update()
    {
        if (!Input.GetKeyDown(KeyCode.Escape))
            return;

        if (Chapter2Inventory.TryCloseOpen())
            return;

        if (IsPaused)
        {
            if (GameSettingsPanel.IsOpen)
            {
                GameSettingsPanel.Back();
                return;
            }

            if (saveNamePanel != null && saveNamePanel.activeSelf)
                CloseSaveName();
            else if (confirmQuitPanel != null && confirmQuitPanel.activeSelf)
            {
                CancelQuit();
            }
            else
            {
                ResumeGame();
            }

            return;
        }

        if (CanPause())
            PauseGame();
    }

    private bool CanPause()
    {
        if (SceneManager.GetActiveScene().name == "MainMenu")
            return false;

        if (Chapter1Continue.IsLoading || Time.timeScale <= 0f)
            return false;

        var player = ApartmentSceneTraveller.Instance;

        return player != null && !player.IsTravelling;
    }

    public void PauseGame()
    {
        if (IsPaused || !CanPause())
            return;

        if (pauseOverlay == null || mainPanel == null ||
            confirmQuitPanel == null)
        {
            Debug.LogError(
                "PauseMenuController: chưa gán đủ các panel.",
                this);
            return;
        }

        previousTimeScale = Time.timeScale;
        previousAudioPause = AudioListener.pause;
        previousCursorLock = Cursor.lockState;
        previousCursorVisible = Cursor.visible;

        IsPaused = true;
        if (Chapter1Continue.IsReplay)
        {
            if (quitLabel != null) quitLabel.text = "Về menu chính";
            if (confirmQuitLabel != null) confirmQuitLabel.text = "Kết thúc lượt chơi lại?";
        }

        Time.timeScale = 0f;
        AudioListener.pause = true;

        pauseOverlay.SetActive(true);
        mainPanel.SetActive(true);
        confirmQuitPanel.SetActive(false);
        RefreshSaveButton();

        if (InteractionPromptUI.Instance != null)
            InteractionPromptUI.Instance.Hide();

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    private void RefreshSaveButton()
    {
        if (saveButton == null) return;
        bool replay = Chapter1Continue.IsReplay;
        saveButton.gameObject.SetActive(!replay);
        if (saveStatus != null)
        {
            saveStatus.gameObject.SetActive(!replay);
            saveStatus.text = "";
        }
        if (replay) return;

        saveButton.interactable = saveNamePanel != null && saveNameInput != null && ChapterManualSaves.CanSave();
        if (!saveButton.interactable && saveStatus != null)
            saveStatus.text = ChapterManualSaves.UnavailableText;
    }

    private void OpenSaveName()
    {
        if (!IsPaused || !mainPanel.activeInHierarchy || !ChapterManualSaves.CanSave()) return;
        saveNameInput.SetTextWithoutNotify(ChapterManualSaves.ExistingName() ?? "");
        saveNameStatus.text = "";
        mainPanel.SetActive(false);
        saveNamePanel.SetActive(true);
        saveNameInput.Select();
        saveNameInput.ActivateInputField();
    }

    private void ConfirmSave()
    {
        if (!IsPaused || !saveNamePanel.activeInHierarchy) return;
        if (!ChapterManualSaves.Save(saveNameInput.text, out string message))
        {
            saveNameStatus.text = message;
            return;
        }

        CloseSaveName();
        if (saveStatus != null) saveStatus.text = message;
    }

    private void CloseSaveName()
    {
        saveNamePanel.SetActive(false);
        mainPanel.SetActive(true);
        saveButton.Select();
    }

    public void ResumeGame()
    {
        if (!IsPaused)
            return;

        if (GameSettingsPanel.IsOpen) GameSettingsPanel.Close();
        resumeFrame = Time.frameCount;
        IsPaused = false;

        SetVisible(false);

        Time.timeScale = previousTimeScale;
        AudioListener.pause = previousAudioPause;

        Cursor.lockState = previousCursorLock;
        Cursor.visible = previousCursorVisible;
    }

    public void ShowSettings()
    {
        if (!IsPaused || !GameSettingsPanel.Open(CancelQuit)) return;
        mainPanel.SetActive(false);
        pauseOverlay.SetActive(false);
    }

    public void AskQuit()
    {
        if (!IsPaused)
            return;

        mainPanel.SetActive(false);
        confirmQuitPanel.SetActive(true);
    }

    public void CancelQuit()
    {
        if (!IsPaused)
            return;

        confirmQuitPanel.SetActive(false);
        mainPanel.SetActive(true);
        pauseOverlay.SetActive(true);
    }

    public void ConfirmQuit()
    {
        if (!IsPaused)
            return;

        if (Chapter1Continue.IsReplay)
        {
            var player = ApartmentSceneTraveller.Instance;
            if (player == null || player.IsTravelling) return;
            ResumeGame();
            MainMenuActions.ReturnFromGameplay(player);
            return;
        }

#if UNITY_EDITOR
        ResumeGame();
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    private void SetVisible(bool visible)
    {
        if (pauseOverlay != null)
            pauseOverlay.SetActive(visible);

        if (confirmQuitPanel != null)
            confirmQuitPanel.SetActive(false);
        if (saveNamePanel != null)
            saveNamePanel.SetActive(false);
    }

    private void OnDestroy()
    {
        if (Instance != this)
            return;

        if (IsPaused)
            ResumeGame();

        Instance = null;
    }
}

// Thời gian cho các cảnh truyện:
// vẫn dùng thời gian thực nhưng dừng khi mở Pause.
public static class PauseClock
{
    public static float DeltaTime =>
        PauseMenuController.InputBlocked
            ? 0f
            : Time.unscaledDeltaTime;

    public static IEnumerator WaitRealtime(float seconds)
    {
        float elapsed = 0f;

        while (elapsed < seconds ||
               PauseMenuController.InputBlocked)
        {
            yield return null;

            if (!PauseMenuController.InputBlocked)
                elapsed += Time.unscaledDeltaTime;
        }
    }
}