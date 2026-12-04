using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class Chapter1Continue : MonoBehaviour
{
    public Button continueButton;

    public static Chapter1SaveData Pending { get; private set; }
    public static bool WorldReady { get; private set; }
    public static string LoadError { get; private set; }

    public static bool IsLoading => Pending != null;
    internal static bool IsReplay { get; private set; }

    private bool loading;

    [RuntimeInitializeOnLoadMethod(
        RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetSession()
    {
        IsReplay = false;
        Pending = null;
        WorldReady = false;
        LoadError = null;
        NPCMoveAway.hasRoomKey = false;
    }

    private void Start()
    {
        if (continueButton != null)
        {
            continueButton.interactable =
                Chapter1Checkpoint.TryRead(out _) || ChapterManualSaves.ReadAll().Count > 0;
        }
    }

    public static Chapter1SaveData ForScene(string scenePath)
    {
        return Pending != null && LoadError == null &&
               Pending.scenePath == scenePath
            ? Pending
            : null;
    }

    public static void CancelPendingLoadForNewGame()
    {
        foreach (var loader in FindObjectsOfType<Chapter1Continue>(true))
        {
            loader.StopAllCoroutines();
            loader.loading = false;
            if (loader.gameObject.scene.name == "DontDestroyOnLoad")
                Destroy(loader.gameObject);
        }
        Pending = null;
        WorldReady = false;
        LoadError = null;
        NPCMoveAway.hasRoomKey = false;
        IsReplay = false;
        Time.timeScale = 1f;
    }

    internal static void ClearReplayMode() => IsReplay = false;

    internal static void BeginReplayFromTown()
    {
        CancelPendingLoadForNewGame();
        IsReplay = true;
    }

    public static void MarkWorldReady()
    {
        WorldReady = true;
    }

    public static void ReportError(string message)
    {
        LoadError = message;
        Debug.LogError(message);
    }

    public void ContinueGame()
    {
        if (loading || IsLoading) return;
        var menu = FindObjectOfType<MainMenuActions>();
        var label = continueButton != null
            ? continueButton.GetComponentInChildren<TMPro.TMP_Text>(true)
            : null;
        if (menu != null && ChapterReplayMenu.Open(menu, this, label != null ? label.font : null))
            menu.menuPanel.SetActive(false);
    }

    internal bool StartFrom(Chapter1SaveData data, bool replay = false)
    {
        if (loading || IsLoading || data == null)
            return false;

        // Bản đầu tiên tải từ menu khi chưa có lượt chơi đang chạy.
        if (SceneManager.GetActiveScene().name != "MainMenu" ||
            ApartmentSceneTraveller.Instance != null ||
            Chapter1Objectives.Instance != null)
        {
            Debug.LogWarning(
                "Hãy bắt đầu từ scene MainMenu, " +
                "khi chưa có Player/HUD của lượt chơi khác.");
            return false;
        }

        if (!Application.CanStreamedLevelBeLoaded(data.scenePath))
        {
            Debug.LogError(
                "Thêm scene vào Build Settings: " +
                data.scenePath);
            return false;
        }

        if (!Finite(data.playerPosition) ||
            !Finite(data.playerEuler) ||
            !Finite(data.suitcasePosition) ||
            !Finite(data.suitcaseEuler) ||
            !Finite(data.suitcaseScale) ||
            data.suitcaseScale.x <= 0f ||
            data.suitcaseScale.y <= 0f ||
            data.suitcaseScale.z <= 0f ||
            float.IsNaN(data.hour) ||
            float.IsInfinity(data.hour))
        {
            Debug.LogError("Checkpoint có tọa độ không hợp lệ.");
            return false;
        }

        if (data.IsChapter2 &&
            !Application.CanStreamedLevelBeLoaded(Chapter2Checkpoint.LobbyScene))
        {
            Debug.LogError("Thêm Lobby apartment vào Build Settings.");
            return false;
        }

        ChapterReplayHistory.PreserveLegacySaves();
        loading = true;
        IsReplay = replay;
        Pending = data;
        WorldReady = false;
        LoadError = null;

        NPCMoveAway.hasRoomKey = data.hasRoomKey;

        if (continueButton != null)
            continueButton.interactable = false;

        // Giữ script này sống cho tới khi tải xong.
        DontDestroyOnLoad(gameObject);

        if (data.IsChapter2)
            StartCoroutine(LoadChapter2Checkpoint());
        else
            StartCoroutine(LoadCheckpoint());
        return true;
    }

    private IEnumerator LoadCheckpoint()
    {
        // Tạm dừng gameplay trong lúc khôi phục.
        Time.timeScale = 0f;

        AsyncOperation operation = null;

        try
        {
            operation = SceneManager.LoadSceneAsync(
                Pending.scenePath,
                LoadSceneMode.Single);
        }
        catch (System.Exception exception)
        {
            Debug.LogError(exception.Message);
        }

        if (operation == null)
        {
            Pending = null;
            IsReplay = false;
            Time.timeScale = 1f;
            loading = false;

            if (continueButton != null)
                continueButton.interactable = true;

            yield break;
        }

        while (!operation.isDone)
            yield return null;

        // Đợi scene xác nhận đã dựng lại đồ vật.
        for (int frame = 0;
             frame < 120 && !WorldReady && LoadError == null;
             frame++)
        {
            yield return null;
        }

        if (!WorldReady || LoadError != null)
        {
            Debug.LogError(
                "Chưa khôi phục xong checkpoint. " +
                "Kiểm tra Console, CheckpointSystem và prefab vali. " +
                "Dừng Play để sửa thiết lập.");

            // Giữ gameplay dừng để không ghi đè bản lưu
            // bằng một thế giới chưa khôi phục đủ.
            yield break;
        }

        ChapterManualSaves.RestoreView(Pending, ApartmentSceneTraveller.Instance);
        Pending = null;
        Time.timeScale = 1f;

        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;

        Debug.Log("Đã tiếp tục từ checkpoint.");

        Destroy(gameObject);
    }

    private IEnumerator LoadChapter2Checkpoint()
    {
        Time.timeScale = 0f;
        bool restored = false;
        try
        {
            Chapter2Progress.RestoreCheckpoint(Pending.chapter2);
            Chapter2Checkpoint.Instance.ImportSwitches(Pending.chapter2.switches);
            restored = true;
        }
        catch (System.Exception e) { ReportError(e.Message); }
        if (!restored)
        {
            Pending = null;
            IsReplay = false;
            WorldReady = false;
            loading = false;
            Time.timeScale = 1f;
            if (continueButton != null)
                continueButton.interactable = true;
            var menu = SceneManager.GetActiveScene();
            if (menu.name == "MainMenu" && transform.parent == null)
                SceneManager.MoveGameObjectToScene(gameObject, menu);
            yield break;
        }

        // Scene này đã có Player/HUD được setup đúng cho lượt chơi chính.
        yield return LoadChapter2Scene(Chapter2Checkpoint.LobbyScene);
        if (LoadError != null) yield break;
        yield return null;
        yield return null;

        var hud = Chapter1Objectives.Instance;
        var player = ApartmentSceneTraveller.Instance;
        var system = FindObjectOfType<Chapter1Checkpoint>();
        if (hud == null || player == null || system == null ||
            system.suitcasePrefab == null)
        {
            ReportError("Lobby apartment thiếu Player/HUD/CheckpointSystem hoặc Suitcase Prefab.");
            yield break;
        }

        hud.RestoreSaveData(Pending);
        var suitcaseData = JsonUtility.FromJson<Chapter1SaveData>(
            JsonUtility.ToJson(Pending));
        suitcaseData.scenePath = Chapter2Checkpoint.LobbyScene;
        var suitcase = Instantiate(system.suitcasePrefab);
        suitcase.gameObject.SetActive(true);
        if (!suitcase.RestorePlacedFromSave(suitcaseData))
        {
            ReportError("Không khôi phục được vali Chapter 2.");
            yield break;
        }
        Chapter2Checkpoint.Instance.ApplySceneState();
        if (LoadError != null) yield break;

        if (Pending.scenePath != Chapter2Checkpoint.LobbyScene)
        {
            yield return LoadChapter2Scene(Pending.scenePath);
            if (LoadError != null) yield break;
            yield return null;
            yield return null;
            if (!Chapter2Checkpoint.Instance.ApplySceneState())
                yield break;
        }

        player = ApartmentSceneTraveller.Instance;
        if (player == null || player.IsTravelling)
        {
            ReportError("Player chưa sẵn sàng sau khi tải Chapter 2.");
            yield break;
        }
        Physics.SyncTransforms();
        Chapter2Checkpoint.ResolveResumePoint(Pending, player);
        var controller = player.GetComponent<CharacterController>();
        bool controllerEnabled = controller != null && controller.enabled;
        if (controller != null) controller.enabled = false;
        player.transform.SetPositionAndRotation(Pending.playerPosition,
            Quaternion.Euler(Pending.playerEuler));
        Physics.SyncTransforms();
        if (controller != null) controller.enabled = controllerEnabled;
        ChapterManualSaves.RestoreView(Pending, player);
        var clock = FindObjectOfType<DayNightCycle>(true);
        if (clock != null)
        {
            clock.useComputerClock = false;
            clock.runClock = false;
            clock.hour = Pending.hour;
        }
        Chapter2Progress.Instance.RefreshObjective();
        Chapter2Checkpoint.Instance.AcceptLoadedCheckpoint(Pending);
        string chapter = Chapter2Checkpoint.GetChapterName(Pending.chapter2);
        bool resumeExteriorEnding = Pending.chapter2.step == Chapter2Progress.StoryStep.FinishedStory.ToString() &&
            Pending.chapter2.ending is (int)Chapter2Progress.StoryEnding.Escape or (int)Chapter2Progress.StoryEnding.Dawn;
        MarkWorldReady();
        Pending = null;
        Time.timeScale = 1f;
        loading = false;
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
        Debug.Log("Đã tiếp tục " + chapter + ".");
        if (resumeExteriorEnding)
            player.TravelTo("Assets/MapMain/Town.unity", "Town_FromLobby");
        Destroy(gameObject);
    }

    private IEnumerator LoadChapter2Scene(string scenePath)
    {
        AsyncOperation operation = null;
        try { operation = SceneManager.LoadSceneAsync(scenePath, LoadSceneMode.Single); }
        catch (System.Exception e) { ReportError(e.Message); }
        if (operation == null)
        {
            if (LoadError == null) ReportError("Không tải được scene: " + scenePath);
            yield break;
        }
        while (!operation.isDone) yield return null;
    }

    private void OnGUI()
    {
        if (!loading) return;
        GUI.DrawTexture(new Rect(0,0,Screen.width,Screen.height), Texture2D.blackTexture);
        GUI.Label(new Rect(30,30,Screen.width-60,80),
            LoadError == null ? "Đang tải tiến trình..." : LoadError);
    }

    private static bool Finite(Vector3 value)
    {
        return !float.IsNaN(value.x) &&
               !float.IsNaN(value.y) &&
               !float.IsNaN(value.z) &&
               !float.IsInfinity(value.x) &&
               !float.IsInfinity(value.y) &&
               !float.IsInfinity(value.z);
    }
}