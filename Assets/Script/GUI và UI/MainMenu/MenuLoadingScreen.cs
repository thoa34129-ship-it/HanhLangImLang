using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Minimal menu loading overlay. Does not reset or load save data.</summary>
public class MenuLoadingScreen : MonoBehaviour
{
    public GameObject menuPanel;
    public GameObject loadingPanel;
    public TMP_Text loadingText;
    public string sceneName = "Town";
    [Min(0f)] public float minimumDisplaySeconds = 1f;

    private bool isLoading;

    private void Awake()
    {
        if (loadingPanel != null) loadingPanel.SetActive(false);
        if (loadingText != null) loadingText.text = "Đang tải...";
    }

    public void LoadNewGame()
    {
        if (isLoading) return;
        if (menuPanel == null || loadingPanel == null || loadingText == null)
        {
            Debug.LogError("MenuLoadingScreen: assign Menu Panel, Loading Panel and Loading Text.", this);
            return;
        }
        if (!Application.CanStreamedLevelBeLoaded(sceneName))
        {
            Debug.LogError("MenuLoadingScreen: scene is missing from Build Settings: " + sceneName, this);
            return;
        }
        Chapter1Continue.CancelPendingLoadForNewGame();
        isLoading = true;
        StartCoroutine(LoadSceneRoutine());
    }

    private IEnumerator LoadSceneRoutine()
    {
        Time.timeScale = 1f;
        loadingText.text = "Đang tải...";
        loadingPanel.transform.SetAsLastSibling();
        loadingPanel.SetActive(true);
        menuPanel.SetActive(false);
        float startedAt = Time.realtimeSinceStartup;

        // Allow the overlay to render before starting the scene load.
        yield return null;

        AsyncOperation operation = null;
        try
        {
            operation = SceneManager.LoadSceneAsync(sceneName, LoadSceneMode.Single);
        }
        catch (System.Exception exception)
        {
            Debug.LogException(exception, this);
        }

        if (operation == null)
        {
            loadingPanel.SetActive(false);
            menuPanel.SetActive(true);
            isLoading = false;
            yield break;
        }

        operation.allowSceneActivation = false;
        while (operation.progress < 0.9f ||
               Time.realtimeSinceStartup - startedAt < minimumDisplaySeconds)
        {
            float elapsed = Time.realtimeSinceStartup - startedAt;
            int dots = 1 + Mathf.FloorToInt(elapsed / 0.4f) % 3;
            loadingText.text = "Đang tải" + new string('.', dots);
            yield return null;
        }

        operation.allowSceneActivation = true;
    }
}
