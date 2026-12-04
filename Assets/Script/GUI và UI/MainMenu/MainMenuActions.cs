using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using UnityEngine.SceneManagement;

public class MainMenuActions : MonoBehaviour
{
    public GameObject menuPanel;
    public GameObject settingsPanel;
    public GameObject helpPanel;
    [SerializeField] private GameObject quitPanel;

    private GameObject previousSelection;

    private void Start()
    {
        Chapter1Continue.ClearReplayMode();
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        Time.timeScale = 1f;
        ShowMenu();
    }

    private void Update()
    {
        if (Input.GetKeyDown(KeyCode.Escape) &&
            ((helpPanel != null && helpPanel.activeSelf) || (quitPanel != null && quitPanel.activeSelf)))
            ShowMenu();
    }

    public void PlayGame()
    {
        ChapterReplayHistory.PreserveLegacySaves();
        Chapter1Continue.CancelPendingLoadForNewGame();
        SceneManager.LoadScene("Town");
    }

    internal void PlayChapterOneReplay()
    {
        Chapter1Continue.BeginReplayFromTown();
        SceneManager.LoadScene("Town");
    }

    public void ShowSettings()
    {
        if (GameSettingsPanel.Open(ShowMenu) && menuPanel != null)
            menuPanel.SetActive(false);
    }

    public void ShowHelp() => OpenPanel(helpPanel);

    private void OpenPanel(GameObject panel)
    {
        if (panel == null || menuPanel == null || !menuPanel.activeInHierarchy) return;

        previousSelection = EventSystem.current?.currentSelectedGameObject;
        menuPanel.SetActive(false);
        panel.SetActive(true);
        var back = panel.GetComponentInChildren<Button>();
        if (back != null) back.Select();
    }

    public void ShowMenu()
    {
        if (menuPanel != null)
            menuPanel.SetActive(true);

        if (settingsPanel != null)
            settingsPanel.SetActive(false);

        if (helpPanel != null)
            helpPanel.SetActive(false);

        if (quitPanel != null)
            quitPanel.SetActive(false);

        if (previousSelection != null && previousSelection.activeInHierarchy)
            EventSystem.current?.SetSelectedGameObject(previousSelection);
        previousSelection = null;
    }

    internal static void ReturnFromGameplay(ApartmentSceneTraveller player)
    {
        if (player == null || player.IsTravelling) return;

        var roots = player.gameObject.scene.GetRootGameObjects();
        foreach (var root in roots)
        {
            if (root.GetComponent<ApartmentSceneTraveller>() != null ||
                root.GetComponent<Chapter2Progress>() != null ||
                root.GetComponent<Chapter2Inventory>() != null ||
                root.GetComponent<Chapter2Checkpoint>() != null ||
                root.GetComponent<Chapter1Objectives>() != null ||
                root.GetComponent<DayNightCycle>() != null ||
                root.GetComponent<PauseMenuController>() != null ||
                root.GetComponent<SuitcasePickup>() != null)
                Destroy(root);
        }

        SceneManager.LoadScene("MainMenu");
    }

    public void QuitGame() => OpenPanel(quitPanel);

    public void ConfirmQuit()
    {
        if (quitPanel == null || !quitPanel.activeInHierarchy) return;

#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}