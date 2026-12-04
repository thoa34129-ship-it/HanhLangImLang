using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;

[DefaultExecutionOrder(900)]
public class Chapter2Checkpoint : MonoBehaviour
{
    public const string LobbyScene = "Assets/MapMain/Lobby apartment.unity";
    public const string GroundScene = "Assets/MapMain/Apartment_GroundFloor.unity";
    public static Chapter2Checkpoint Instance { get; private set; }

    private readonly Dictionary<string, bool> switches = new Dictionary<string, bool>();
    private float nextCheck;
    private string lastFingerprint;
    private string lastWarning;
    private bool restoringScene;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetSession() { Instance = null; }

    public static void EnsureExists()
    {
        if (Instance == null)
            new GameObject("Chapter2Checkpoint").AddComponent<Chapter2Checkpoint>();
    }

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        DontDestroyOnLoad(gameObject);
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void OnDestroy()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        if (Instance == this) Instance = null;
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode != LoadSceneMode.Single || Chapter1Continue.IsLoading) return;
        restoringScene = true;
        StartCoroutine(RestoreAfterStart());
    }

    private IEnumerator RestoreAfterStart()
    {
        yield return null;
        yield return null;
        while (ApartmentSceneTraveller.Instance != null &&
               ApartmentSceneTraveller.Instance.IsTravelling)
            yield return null;
        restoringScene = !ApplySceneState();
    }

    public void ImportSwitches(List<Chapter1LightData> data)
    {
        switches.Clear();
        foreach (var light in data) switches[light.id] = light.on;
    }

    public bool ApplySceneState()
    {
        var p = Chapter2Progress.Instance;
        if (p == null) return true;
        var scene = SceneManager.GetActiveScene();
        if (scene.path != LobbyScene && scene.path != GroundScene) return true;

        foreach (var light in FindObjectsOfType<LightSwitch>(true))
        {
            bool state;
            if (light.gameObject.scene == scene && switches.TryGetValue(light.switchId, out state))
                light.SetOnFromStory(state);
        }
        var hud = Chapter1Objectives.Instance;
        if (hud != null)
        {
            foreach (var door in FindObjectsOfType<DoorInteractable>())
            {
                bool state;
                if (door.gameObject.scene == scene && hud.TryGetDoorState(door.saveId, out state))
                    door.RestoreFromSave(state);
            }
        }

        if (scene.path == GroundScene && p.GalinaBoxPulledOut)
        {
            var pulls = FindObjectsOfType<Chapter2BoxPull>(true)
                .Where(x => x.gameObject.scene == scene).ToArray();
            if (pulls.Length != 1 || !pulls[0].RestorePulledCheckpoint())
                return RestoreError("Không khôi phục được thùng Galina: kiểm tra Body, Target, nhãn, sổ và nắp.");
            if (p.GalinaBoxOpened &&
                !pulls[0].GetComponent<Chapter2EvidenceBox>().RestoreOpenedCheckpoint())
                return RestoreError("Không khôi phục được nắp thùng hoặc collider cuốn sổ.");
        }
        Physics.SyncTransforms();
        p.RefreshObjective();
        return true;
    }

    private bool RestoreError(string message)
    {
        if (Chapter1Continue.IsLoading) Chapter1Continue.ReportError(message);
        else Debug.LogError(message, this);
        return false;
    }

    private void LateUpdate()
    {
        if (Time.unscaledTime < nextCheck) return;
        nextCheck = Time.unscaledTime + 0.5f;
        if (!CanSave()) return;
        var data = Capture();
        if (data == null) return;
        string fingerprint = JsonUtility.ToJson(data);
        if (fingerprint != lastFingerprint) Commit(data, fingerprint);
    }

    private bool CanSave(bool manual = false)
    {
        if (Chapter1Continue.IsReplay) return false;
        if (!Application.isPlaying || !Chapter2Progress.IsActive ||
            Chapter1Continue.IsLoading || restoringScene ||
            (!manual && (PauseMenuController.InputBlocked || Time.timeScale <= 0f)) ||
            NPCDialogue.AnyDialogueActive || Chapter2LedgerReader.AnyReading ||
            Chapter2ResidentRecordReader.Active != null) return false;
        var scene = SceneManager.GetActiveScene();
        if (scene.path != LobbyScene && scene.path != GroundScene) return false;
        var player = ApartmentSceneTraveller.Instance;
        var hud = Chapter1Objectives.Instance;
        if (player == null || player.IsTravelling || hud == null ||
            hud.FirstNightStage != 5 || !NPCMoveAway.hasRoomKey) return false;
        var movement = player.GetComponent<PlayerMovement>();
        var view = player.GetComponentInChildren<FirstPersonCamera>(true);
        if (movement == null || !movement.enabled || view == null || !view.enabled) return false;
        if (Chapter2Progress.Instance.RoomReflectionStarted &&
            !Chapter2Progress.Instance.RoomReflectionFinished) return false;
        if (OpeningGuidance.Instance == null || OpeningGuidance.Instance.BlocksWorldInteraction) return false;
        if (PlayerHandHold.Instance != null && PlayerHandHold.Instance.BlocksWorldInteraction) return false;
        if (FindObjectsOfType<Chapter2ElectricalPuzzle>().Any(x => x.IsInspecting)) return false;
        if (FindObjectsOfType<Chapter2BoxPull>(true).Any(x => x.IsMoving)) return false;
        if (FindObjectsOfType<Chapter2EvidenceBox>(true).Any(x => x.IsOpening)) return false;
        if (FindObjectsOfType<Chapter2PanelDoor>().Any(x => x.IsMoving)) return false;
        if (FindObjectsOfType<DoorInteractable>().Any(x => x.IsMoving)) return false;
        if (FindObjectsOfType<LightSwitch>().Any(x => x.IsStarting)) return false;
        var ending = FindObjectOfType<Chapter1Ending>();
        return ending == null || !ending.IsPlaying;
    }

    internal bool CanSaveManually() =>
        Chapter2Progress.Instance?.Step != Chapter2Progress.StoryStep.FinishedStory &&
        CanSave(manual: true) && ChapterManualSaves.CanCapturePlayer();

    internal Chapter1SaveData CaptureManualSave() => Capture(manual: true);

    private Chapter1SaveData Capture(bool manual = false)
    {
        var scene = SceneManager.GetActiveScene();
        var points = FindObjectsOfType<Chapter2CheckpointScene>()
            .Where(x => x.gameObject.scene == scene && x.resumePoint != null).ToArray();
        if (points.Length != 1)
        {
            WarnOnce("Mỗi scene chính cần đúng một Chapter2CheckpointScene và Resume Point.");
            return null;
        }
        var p = Chapter2Progress.Instance;
        var ch2 = p.CaptureCheckpoint();
        var player = ApartmentSceneTraveller.Instance;
        var point = manual ? player.transform :
            GetSafeStoryPoint(player, points[0], p.Step, ch2) ?? points[0].resumePoint;
        if (!SafePoint(player, point))
        {
            WarnOnce("Resume Point đang nằm trong tường/đồ vật hoặc có tọa độ không hợp lệ.");
            return null;
        }
        var suitcase = FindObjectsOfType<SuitcasePickup>(true)
            .FirstOrDefault(x => x.IsPlaced && x.PlacedScenePath == LobbyScene);
        if (suitcase == null)
        {
            WarnOnce("Không tìm thấy vali đã đặt ở phòng 403. Test bằng lượt chơi chính.");
            return null;
        }

        var seen = new HashSet<string>();
        foreach (var light in FindObjectsOfType<LightSwitch>())
        {
            if (light.gameObject.scene != scene) continue;
            if (string.IsNullOrWhiteSpace(light.switchId) || !seen.Add(light.switchId))
            {
                WarnOnce("Công tắc thiếu/trùng Switch Id: " + light.name);
                return null;
            }
            switches[light.switchId] = light.isOn;
        }
        var hud = Chapter1Objectives.Instance;
        ch2.switches = switches.OrderBy(x => x.Key, StringComparer.Ordinal)
            .Select(x => new Chapter1LightData { id = x.Key, on = x.Value }).ToList();
        var clock = FindObjectOfType<DayNightCycle>(true);
        var data = new Chapter1SaveData
        {
            version = 2,
            chapter2 = ch2,
            checkpointId = "chapter2_" + ch2.step,
            scenePath = scene.path,
            playerPosition = point.position,
            playerEuler = new Vector3(0f, point.eulerAngles.y, 0f),
            hasRoomKey = NPCMoveAway.hasRoomKey,
            driverConversationFinished = OpeningGuidance.Instance.HasFinishedDriverConversation,
            hour = clock != null ? clock.hour : (p.PowerIsOut || p.HasRestoredFloorPower ? 20f : 8f),
            progress = hud.CaptureSaveProgress(),
            doors = hud.CaptureRememberedDoors(),
            suitcasePosition = suitcase.transform.position,
            suitcaseEuler = suitcase.transform.eulerAngles,
            suitcaseScale = suitcase.transform.lossyScale
        };
        data.progress.roomLights.Sort((a,b) => StringComparer.Ordinal.Compare(a.id,b.id));
        data.progress.roomsEverLit.Sort(StringComparer.Ordinal);
        if (!IsValidSave(data)) { WarnOnce("Dữ liệu Chapter 2 chưa đủ để lưu."); return null; }
        lastWarning = null;
        return data;
    }

    internal static void ResolveResumePoint(Chapter1SaveData data, ApartmentSceneTraveller player)
    {
        // Older saves have the default location for the scene. Use the restored story step to find
        // the correct anchor without changing the save format or resetting the player's evidence.
        var scene = SceneManager.GetActiveScene();
        if (data.scenePath != scene.path ||
            !Enum.TryParse(data.chapter2.step, out Chapter2Progress.StoryStep step))
            return;

        if (data.manualSave && !Chapter1Continue.IsReplay)
        {
            if (SafePosition(player, data.playerPosition, data.playerEuler.y)) return;

            var fallbackSetup = FindObjectsOfType<Chapter2CheckpointScene>()
                .FirstOrDefault(x => x.gameObject.scene == scene && x.resumePoint != null);
            if (fallbackSetup == null) return;
            var fallback = GetSafeStoryPoint(player, fallbackSetup, step, data.chapter2) ??
                fallbackSetup.resumePoint;
            if (SafePoint(player, fallback))
            {
                data.playerPosition = fallback.position;
                data.playerEuler = new Vector3(0f, fallback.eulerAngles.y, 0f);
                data.viewPitch = 0f;
            }
            return;
        }

        if (Chapter1Continue.IsReplay && scene.path == GroundScene &&
            step == Chapter2Progress.StoryStep.GoToBasement)
        {
            var puzzle = FindObjectOfType<Chapter2ElectricalPuzzle>();
            var stand = puzzle != null ? puzzle.standPoint : null;
            if (SafePoint(player, stand))
            {
                data.playerPosition = stand.position;
                data.playerEuler = new Vector3(0f, stand.eulerAngles.y, 0f);
            }
            return;
        }

        if (scene.path != LobbyScene) return;
        var setup = FindObjectsOfType<Chapter2CheckpointScene>()
            .FirstOrDefault(x => x.gameObject.scene == scene && x.resumePoint != null);
        if (setup == null) return;

        var point = GetSafeStoryPoint(player, setup, step, data.chapter2);
        if (point == null)
            point = SafePoint(player, setup.resumePoint) ? setup.resumePoint : null;
        if (point == null) return;

        data.playerPosition = point.position;
        data.playerEuler = new Vector3(0f, point.eulerAngles.y, 0f);
    }

    private static Transform GetSafeStoryPoint(ApartmentSceneTraveller player,
        Chapter2CheckpointScene setup, Chapter2Progress.StoryStep step, Chapter2SaveData data)
    {
        var point = setup.GetStoryPoint(step, data);
        return SafePoint(player, point) ? point : null;
    }

    internal static string GetChapterName(Chapter2SaveData data)
    {
        if (data == null || !Enum.TryParse(data.step, out Chapter2Progress.StoryStep step))
            return "Chương 1";

        return step switch
        {
            Chapter2Progress.StoryStep.FollowAtticFootsteps or
                Chapter2Progress.StoryStep.ExploreSecretArchive or
                Chapter2Progress.StoryStep.FinishedStory => "Chương 5",
            _ when Chapter2Progress.IsAfterBlueprint(step) => "Chương 4",
            _ when data.hasMaintenanceKeys && step != Chapter2Progress.StoryStep.ClosePanelAfterScare => "Chương 3",
            _ => "Chương 2"
        };
    }

    private static bool SafePoint(ApartmentSceneTraveller player, Transform point) =>
        point != null && SafePosition(player, point.position, point.eulerAngles.y);

    internal static bool SafePosition(ApartmentSceneTraveller player, Vector3 position, float yaw)
    {
        if (!Finite(position) || float.IsNaN(yaw) || float.IsInfinity(yaw)) return false;
        var cc = player.GetComponent<CharacterController>();
        if (cc == null) return false;
        Vector3 scale = player.transform.lossyScale;
        float radius = cc.radius * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.z));
        float height = Mathf.Max(cc.height * Mathf.Abs(scale.y), 2f * radius);
        Vector3 center = position + Quaternion.Euler(0f, yaw, 0f) *
            Vector3.Scale(cc.center, scale);
        Vector3 half = Vector3.up * (height * 0.5f - radius);
        return !Physics.OverlapCapsule(center-half, center+half, radius*0.9f,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
            .Any(c => c.transform != player.transform && !c.transform.IsChildOf(player.transform));
    }

    [ContextMenu("Save/Write Chapter 2 checkpoint now")]
    public void WriteCheckpoint()
    {
        if (Chapter1Continue.IsReplay) return;
        if (!CanSave()) { Debug.LogWarning("Chưa thể lưu Chapter 2: chờ cảnh/tương tác kết thúc.", this); return; }
        var data = Capture();
        if (data != null) Commit(data, JsonUtility.ToJson(data));
    }

    public void AcceptLoadedCheckpoint(Chapter1SaveData data)
    {
        var snapshot = data.manualSave ? Capture() :
            JsonUtility.FromJson<Chapter1SaveData>(JsonUtility.ToJson(data));
        if (snapshot != null) snapshot.savedUtc = null;
        lastFingerprint = snapshot != null ? JsonUtility.ToJson(snapshot) : null;
        nextCheck = Time.unscaledTime + 1f;
        restoringScene = false;
    }

    private void Commit(Chapter1SaveData data, string fingerprint)
    {
        try
        {
            data.savedUtc = DateTime.UtcNow.ToString("O");
            string path = Chapter1Checkpoint.SavePath;
            Chapter1Checkpoint.WriteSaveFile(path, data);
            lastFingerprint = fingerprint;
            ChapterReplayHistory.Record(data);
            Debug.Log("Đã lưu " + GetChapterName(data.chapter2) + ": " + data.chapter2.step + "\n" + path, this);
        }
        catch (Exception e) { Debug.LogError("Không lưu được Chapter 2: " + e.Message, this); }
    }

    private void WarnOnce(string message)
    {
        if (lastWarning == message) return;
        lastWarning = message;
        Debug.LogWarning(message, this);
    }

    public static bool IsValidSave(Chapter1SaveData data)
    {
        if (data == null || data.version != 2 || data.chapter2 == null ||
            data.progress == null || !data.hasRoomKey ||
            data.progress.firstNightStage != 5 || !data.progress.hasPlacedSuitcase ||
            !data.progress.hasRested || !data.driverConversationFinished ||
            (data.scenePath != LobbyScene && data.scenePath != GroundScene) ||
            !Finite(data.playerPosition) || !Finite(data.playerEuler) ||
            !Finite(data.suitcasePosition) || !Finite(data.suitcaseEuler) ||
            !Finite(data.suitcaseScale) || data.suitcaseScale.x <= 0f ||
            data.suitcaseScale.y <= 0f || data.suitcaseScale.z <= 0f ||
            float.IsNaN(data.hour) || float.IsInfinity(data.hour) ||
            data.progress.currentStep < 2 || data.progress.currentStep > 8 ||
            data.progress.roomLights == null || data.progress.roomsEverLit == null ||
            data.doors == null || data.doors.Any(x => x == null || string.IsNullOrWhiteSpace(x.id)) ||
            data.doors.Select(x=>x.id).Distinct().Count() != data.doors.Count)
            return false;

        var c = data.chapter2;
        Chapter2Progress.StoryStep step;
        if (!Enum.TryParse(c.step, out step) || !Enum.IsDefined(typeof(Chapter2Progress.StoryStep), step) ||
            c.step != step.ToString() || data.checkpointId != "chapter2_" + c.step ||
            c.roomItems == null || c.lightsBeforeBlackout == null ||
            c.switches == null || c.switches.Count == 0 ||
            c.roomItems.Any(x => x != "clothes" && x != "books" && x != "personal") ||
            c.roomItems.Distinct().Count() != c.roomItems.Count ||
            !ValidLights(c.lightsBeforeBlackout) || !ValidLights(c.switches) ||
            !ValidLights(data.progress.roomLights) ||
            !Chapter2Progress.ValidateFinalStory(step, c)) return false;

        bool expectsMaintenanceKeys =
    step == Chapter2Progress.StoryStep.ClosePanelAfterScare ||
    step == Chapter2Progress.StoryStep.InvestigateApartment405 ||
    step == Chapter2Progress.StoryStep.InvestigateApartment408 ||
    Chapter2Progress.IsViktorArchiveStep(step);
        bool repaired = expectsMaintenanceKeys || step == Chapter2Progress.StoryStep.WaitForBasementNoise ||
            step == Chapter2Progress.StoryStep.InvestigateBasementNoise ||
            step == Chapter2Progress.StoryStep.ReadGalinaLedger ||
             step == Chapter2Progress.StoryStep.CheckOtherResidentRecords ||
            step == Chapter2Progress.StoryStep.FindMaintenanceHandover ||
            step == Chapter2Progress.StoryStep.FindMaintenanceKeys ||
            step == Chapter2Progress.StoryStep.FindResidentRecords ||
            step == Chapter2Progress.StoryStep.FindSergeiEvidence ||
            step == Chapter2Progress.StoryStep.ReportPowerRestored ||
            step == Chapter2Progress.StoryStep.ReturnTo403AfterRepair ||
step == Chapter2Progress.StoryStep.AskLocAboutGalina ||
step == Chapter2Progress.StoryStep.ReturnToGalinaBox;
        if (c.hasMaintenanceKeys != expectsMaintenanceKeys ||
            c.hasRestoredFloorPower != repaired ||
            !ValidDrop(c.flashlightDrop, c.hasFlashlight) ||
            !ValidDrop(c.maintenanceKeysDrop, c.hasMaintenanceKeys) ||
            ((c.apartment405Unlocked || c.apartment408Unlocked) && !c.hasMaintenanceKeys) ||
            ((repaired || step == Chapter2Progress.StoryStep.GoToBasement) && !c.hasFlashlight) ||
            (c.hasFlashlight && !c.flashlightOffered) ||
            (c.hasHeardBasementNoise && !repaired) ||
            (c.galinaBoxPulledOut && !repaired) ||
            (c.galinaBoxOpened && !c.galinaBoxPulledOut) ||
            (step == Chapter2Progress.StoryStep.ReadGalinaLedger && !c.galinaBoxOpened) ||
            (c.hasReadGalinaLedger && !c.galinaBoxOpened) ||
            (step == Chapter2Progress.StoryStep.FindResidentRecords && !c.hasReadGalinaLedger) ||
            (c.hasReadResidentRecord406 && !c.hasReadGalinaLedger) ||
            (step == Chapter2Progress.StoryStep.FindResidentRecords && c.hasReadResidentRecord406) ||
           ((step == Chapter2Progress.StoryStep.FindSergeiEvidence ||
  step == Chapter2Progress.StoryStep.CheckOtherResidentRecords ||
              step == Chapter2Progress.StoryStep.FindMaintenanceHandover ||
              step == Chapter2Progress.StoryStep.FindMaintenanceKeys ||
              expectsMaintenanceKeys) &&
 !c.hasReadResidentRecord406) ||
            (step == Chapter2Progress.StoryStep.ReadGalinaLedger && c.hasReadGalinaLedger) ||
            (c.roomReflectionFinished && !c.roomReflectionStarted)) return false;
        return true;
    }

    private static bool ValidDrop(Chapter2ItemDrop drop, bool collected)
    {
        // Older checkpoints omit these fields. Unity can deserialize an inline null as an empty record.
        return drop == null || string.IsNullOrEmpty(drop.scenePath) ||
            (collected && Chapter2Inventory.SupportsScene(drop.scenePath) && Finite(drop.position) &&
             !float.IsNaN(drop.yaw) && !float.IsInfinity(drop.yaw));
    }

    private static bool ValidLights(List<Chapter1LightData> lights)
    {
        return lights != null && !lights.Any(x => x == null || string.IsNullOrWhiteSpace(x.id)) &&
            lights.Select(x=>x.id).Distinct().Count() == lights.Count;
    }

    private static bool Finite(Vector3 v)
    {
        return !float.IsNaN(v.x) && !float.IsNaN(v.y) && !float.IsNaN(v.z) &&
            !float.IsInfinity(v.x) && !float.IsInfinity(v.y) && !float.IsInfinity(v.z);
    }
}
