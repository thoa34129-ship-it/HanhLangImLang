using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;
[DefaultExecutionOrder(700)]
public class Chapter1Checkpoint : MonoBehaviour
{
    [Header("Prefab vali dùng khi tải checkpoint")]
    public SuitcasePickup suitcasePrefab;
    [Header("Giường trong scene chung cư")]
    public BedRestInteractable bed;

    private int observedStage;
    private int pendingStage;

#if UNITY_EDITOR
    internal static string EditorSaveDirectory;
#endif

    public static string SavePath
    {
        get
        {
#if UNITY_EDITOR
            if (!string.IsNullOrEmpty(EditorSaveDirectory))
                return Path.Combine(EditorSaveDirectory, "chapter1_checkpoint.json");
#endif
            return Path.Combine(Application.persistentDataPath, "chapter1_checkpoint.json");
        }
    }

    private void Start()
    {
        if (Chapter1Continue.Pending != null &&
            Chapter1Continue.Pending.IsChapter2)
            return;
        var progress = Chapter1Objectives.Instance;

        observedStage =
            progress != null ? progress.FirstNightStage : 0;

        var save = Chapter1Continue.ForScene(gameObject.scene.path);

        if (save == null)
            return;

        if (progress == null ||
            ApartmentSceneTraveller.Instance == null ||
            suitcasePrefab == null)
        {
            Chapter1Continue.ReportError(
                "CheckpointSystem: thiếu Player, HUD hoặc Suitcase Prefab.");
            return;
        }

        // Kiểm tra các cửa trong bản lưu có tồn tại trong scene.
        var sceneDoors = FindObjectsOfType<DoorInteractable>();

        foreach (var savedDoor in save.doors)
        {
            if (savedDoor == null)
            {
                Chapter1Continue.ReportError(
                    "Bản lưu chứa dữ liệu cửa không hợp lệ.");
                return;
            }

            bool found = false;

            foreach (var door in sceneDoors)
            {
                if (door.gameObject.scene == gameObject.scene &&
                    door.saveId == savedDoor.id)
                {
                    found = true;
                    break;
                }
            }

            if (!found)
            {
                Chapter1Continue.ReportError(
                    "Không tìm thấy cửa có Save Id: " + savedDoor.id);
                return;
            }
        }

        var suitcase = Instantiate(suitcasePrefab);

        suitcase.gameObject.SetActive(true);

        if (!suitcase.RestorePlacedFromSave(save))
        {
            Chapter1Continue.ReportError(
                "Không khôi phục được vali.");
            return;
        }

        Chapter1Continue.MarkWorldReady();
    }

    private void LateUpdate()
    {
        if (Chapter2Progress.IsActive || Chapter1Continue.IsReplay)
            return;
        var progress = Chapter1Objectives.Instance;

        if (progress == null)
            return;

        int stage = progress.FirstNightStage;

        if (stage != observedStage)
        {
            observedStage = stage;

            if (stage == 2 || stage == 3 ||
    stage == 4 || stage == 5)
                pendingStage = stage;
            else
                pendingStage = 0;
        }

        if (pendingStage == 0 ||
            pendingStage != stage ||
            !IsSafeToSave())
            return;

        // Một lần thử cho mỗi mốc.
        // Nếu thiếu thiết lập, sửa rồi dùng lệnh ghi thử.
        pendingStage = 0;
        WriteCheckpoint();
    }

    private bool IsSafeToSave(bool manual = false)
    {
        if (Chapter1Continue.IsLoading)
            return false;
        var ending = FindObjectOfType<Chapter1Ending>();

        if (ending != null && ending.IsPlaying)
            return false;

        var shadow = FindObjectOfType<HallwayShadowScare>();

        if (shadow != null && shadow.IsRunning)
            return false;
        var player = ApartmentSceneTraveller.Instance;

        if (SceneManager.GetActiveScene().name !=
                "Lobby apartment" ||
            player == null ||
            player.IsTravelling ||
            bed == null ||
            bed.IsResting ||
            (!manual && Time.timeScale <= 0f) ||
            NPCDialogue.AnyDialogueActive)
            return false;

        var movement = player.GetComponent<PlayerMovement>();

        bool completedScreen =
    ending != null &&
    ending.IsCompleteScreen &&
    Chapter1Objectives.Instance != null &&
    Chapter1Objectives.Instance.FirstNightStage == 5;

        if (movement == null ||
            (!movement.enabled && (!completedScreen || manual)))
        {
            return false;
        }

        var opening = OpeningGuidance.Instance;

        if (opening == null || opening.BlocksWorldInteraction)
            return false;

        var hand = PlayerHandHold.Instance;

        if (hand != null && hand.BlocksWorldInteraction)
            return false;

        foreach (var door in FindObjectsOfType<DoorInteractable>())
        {
            if (door.gameObject.scene ==
                    SceneManager.GetActiveScene() &&
                door.IsMoving)
                return false;
        }

        foreach (var lightSwitch in FindObjectsOfType<LightSwitch>())
        {
            if (lightSwitch.gameObject.scene ==
                    SceneManager.GetActiveScene() &&
                lightSwitch.IsStarting)
                return false;
        }

        return true;
    }

    [ContextMenu("Save/Write checkpoint now")]
    public void WriteCheckpoint()
    {
        if (Chapter1Continue.IsReplay) return;
        if (Chapter2Progress.IsActive)
        {
            if (Chapter2Checkpoint.Instance != null)
                Chapter2Checkpoint.Instance.WriteCheckpoint();
            return;
        }
        var data = Capture(false);
        if (data == null) return;

        try
        {
            WriteSaveFile(SavePath, data);
            ChapterReplayHistory.Record(data);
            Debug.Log("Đã lưu checkpoint: " + data.checkpointId + "\n" + SavePath, this);
        }
        catch (Exception exception)
        {
            Debug.LogError("Không ghi được checkpoint: " + exception.Message, this);
        }
    }

    internal bool CanSaveManually()
    {
        var progress = Chapter1Objectives.Instance;
        return progress != null && progress.FirstNightStage >= 2 && progress.FirstNightStage <= 5 &&
            progress.HasPlacedSuitcase && progress.HasRested && progress.HasTalkedToLoc &&
            NPCMoveAway.hasRoomKey && IsSafeToSave(manual: true) && ChapterManualSaves.CanCapturePlayer();
    }

    internal Chapter1SaveData CaptureManualSave() => Capture(true);

    private Chapter1SaveData Capture(bool manual)
    {
        if (!Application.isPlaying || !IsSafeToSave(manual))
        {
            Debug.LogWarning(
                "Chưa thể lưu: cần đang chơi trong chung cư, " +
                "đã đứng dậy và không có cảnh đang chạy.",
                this);
            return null;
        }

        var progress = Chapter1Objectives.Instance;
        var player = ApartmentSceneTraveller.Instance;

        int stage = progress.FirstNightStage;

        if ((stage != 2 && stage != 3 &&
     stage != 4 && stage != 5) ||
            !progress.HasPlacedSuitcase ||
            !progress.HasRested ||
            !progress.HasTalkedToLoc ||
            !NPCMoveAway.hasRoomKey)
        {
            Debug.LogWarning(
                "Bản lưu đầu tiên yêu cầu đã lấy vali, " +
                "nhận chìa khóa, đặt vali và thức dậy. " +
                "Hãy test bằng tuyến Town → chung cư.",
                this);
            return null;
        }

        Scene scene = SceneManager.GetActiveScene();
        SuitcasePickup placedSuitcase = null;

        foreach (var suitcase in
            FindObjectsOfType<SuitcasePickup>(true))
        {
            if (suitcase.IsPlaced &&
                suitcase.PlacedScenePath == scene.path)
            {
                placedSuitcase = suitcase;
                break;
            }
        }

        if (placedSuitcase == null)
        {
            Debug.LogWarning(
                "Không tìm thấy vali đã đặt bằng chức năng đặt vali.",
                this);
            return null;
        }

        var clock = FindObjectOfType<DayNightCycle>(true);

        var data = new Chapter1SaveData
        {
            checkpointId = stage == 2
    ? "night_awake"
    : stage == 3
        ? "door_listened"
        : stage == 4
            ? "hallway_shadow_passed"
            : "chapter1_complete",

            savedUtc = DateTime.UtcNow.ToString("O"),
            scenePath = scene.path,

            playerPosition = player.transform.position,
            playerEuler = player.transform.eulerAngles,

            hasRoomKey = NPCMoveAway.hasRoomKey,
            driverConversationFinished =
                OpeningGuidance.Instance.HasFinishedDriverConversation,

            hour = clock != null ? clock.hour : 0.1f,
            progress = progress.CaptureSaveProgress(),

            suitcasePosition = placedSuitcase.transform.position,
            suitcaseEuler = placedSuitcase.transform.eulerAngles,
            suitcaseScale = placedSuitcase.transform.lossyScale
        };

        var doorIds = new HashSet<string>();

        foreach (var door in FindObjectsOfType<DoorInteractable>())
        {
            if (door.gameObject.scene != scene ||
                !door.isActiveAndEnabled)
                continue;

            if (string.IsNullOrWhiteSpace(door.saveId) ||
                !doorIds.Add(door.saveId))
            {
                Debug.LogWarning(
                    "Cửa thiếu Save Id hoặc trùng mã: " +
                    door.name,
                    door);
                return null;
            }

            data.doors.Add(new Chapter1DoorData
            {
                id = door.saveId,
                open = door.IsOpen
            });
        }

        if (data.doors.Count == 0)
        {
            Debug.LogWarning(
                "Chưa tìm thấy cửa có trạng thái để lưu.",
                this);
            return null;
        }

        return data;
    }

    internal static void WriteSaveFile(string path, Chapter1SaveData data)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        string temp = path + ".tmp";
        File.WriteAllText(temp, JsonUtility.ToJson(data, true));
        if (File.Exists(path)) File.Replace(temp, path, path + ".bak");
        else File.Move(temp, path);
    }

    public static bool TryRead(out Chapter1SaveData data)
    {
        if (TryReadFile(SavePath, out data))
            return true;

        if (TryReadFile(SavePath + ".bak", out data))
        {
            Debug.LogWarning(
                "Đang dùng checkpoint dự phòng.");
            return true;
        }

        data = null;
        return false;
    }

    internal static bool TryReadFile(
        string path, out Chapter1SaveData data)
    {
        data = null;

        if (!File.Exists(path))
            return false;

        try
        {
            // Bản lưu hiện tại rất nhỏ.
            if (new FileInfo(path).Length > 1024 * 1024)
                return false;

            var candidate = JsonUtility.FromJson<Chapter1SaveData>(
                File.ReadAllText(path));

            if (candidate != null && candidate.version == 2)
            {
                if (!Chapter2Checkpoint.IsValidSave(candidate))
                    return false;
                data = candidate;
                return true;
            }

            if (candidate == null ||
                candidate.version != 1 ||
                candidate.progress == null ||
                candidate.scenePath !=
                    "Assets/MapMain/Lobby apartment.unity" ||
                !candidate.hasRoomKey ||
                !candidate.progress.hasPlacedSuitcase ||
                !candidate.progress.hasRested ||
                candidate.progress.currentStep < 2 ||
                candidate.progress.currentStep > 8 ||
                candidate.progress.roomLights == null ||
                candidate.progress.roomsEverLit == null ||
                candidate.doors == null ||
                candidate.doors.Count == 0)
                return false;

            int stage = candidate.progress.firstNightStage;

            if ((stage == 2 &&
     candidate.checkpointId == "night_awake") ||
    (stage == 3 &&
     candidate.checkpointId == "door_listened") ||
    (stage == 4 &&
     candidate.checkpointId == "hallway_shadow_passed") ||
    (stage == 5 &&
     candidate.checkpointId == "chapter1_complete"))
            {
                // Do not let an empty deserialized Chapter 2 block classify a v1 save.
                candidate.chapter2 = null;
                data = candidate;
                return true;
            }

            return false;
        }
        catch (Exception exception)
        {
            Debug.LogWarning(
                "Không đọc được bản lưu: " +
                exception.Message);
            return false;
        }
    }

    [ContextMenu("Save/Read checkpoint for inspection")]
    private void ReadForInspection()
    {
        if (!TryRead(out var data))
        {
            Debug.LogWarning(
                "Chưa có checkpoint hợp lệ.",
                this);
            return;
        }

        Debug.Log(
            "Đọc bản lưu thành công" +
            "\nCheckpoint: " + data.checkpointId +
            "\nScene: " + data.scenePath +
            "\nMốc đêm: " + data.progress.firstNightStage +
            "\nCó chìa khóa: " + data.hasRoomKey +
            "\nSố cửa: " + data.doors.Count +
            "\nVị trí vali: " + data.suitcasePosition,
            this);
    }
}
