using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

public partial class Chapter2Progress : MonoBehaviour
{
    public enum StoryStep
    {
        AskLocAboutWoman,
        ReturnTo403,
        AskLocAboutPower,
        GoToBasement,
        ReportPowerRestored,
        ReturnTo403AfterRepair,

        WaitForBasementNoise,
        InvestigateBasementNoise,
        ReadGalinaLedger,
        FindResidentRecords,
        FindSergeiEvidence,
        AskLocAboutGalina,
        ReturnToGalinaBox,
        CheckOtherResidentRecords,
        FindMaintenanceKeys,
        InvestigateApartment405,
        InvestigateApartment408,
        FindViktorArchive,
        FindMaintenanceHandover,
        ClosePanelAfterScare,
        FindViktorFile,
        FindOriginalPlan1982,
        CompareResidentPlan,
        Chapter3Complete,
        InspectTechnicalSightPort,
        ReadSurveillanceLedger,
        ReturnTo403AtNight,
        FollowAtticFootsteps,
        ExploreSecretArchive,
        FinishedStory

    }
    public void BeginGalinaInquiry()
    {
        if (!HasRestoredFloorPower || !HasHeardBasementNoise ||
            GalinaBoxPulledOut ||
            Step != StoryStep.InvestigateBasementNoise)
            return;

        Step = StoryStep.AskLocAboutGalina;
        RefreshObjective();
    }

    public void FinishGalinaInquiry()
    {
        if (Step != StoryStep.AskLocAboutGalina)
            return;

        Step = StoryStep.ReturnToGalinaBox;
        RefreshObjective();
    }
    public static Chapter2Progress Instance { get; private set; }
    public static bool IsActive => Instance != null;

    public StoryStep Step { get; private set; }
    public bool HasOriginalPlan => Step == StoryStep.CompareResidentPlan || IsAfterBlueprint(Step);

    public bool HasFlashlight { get; private set; }
    public bool FlashlightOffered { get; private set; }
    public bool HasOpenedSuitcase { get; private set; }
    public bool HasRestoredFloorPower { get; private set; }
    public bool HasHeardBasementNoise { get; private set; }
    public bool GalinaBoxPulledOut { get; private set; }
    public bool GalinaBoxOpened { get; private set; }
    public bool HasReadGalinaLedger { get; private set; }
    public bool HasReadResidentRecord406 { get; private set; }
    public bool HasMaintenanceKeys { get; private set; }
    internal Chapter2Inventory Inventory { get; private set; }
    internal bool Apartment405Unlocked { get; private set; }
    internal bool Apartment408Unlocked { get; private set; }
    public bool HasMaintenanceKeyInBag =>
        Inventory != null && Inventory.IsCarrying(Chapter2Inventory.Item.MaintenanceKeys);

    public bool CanEnterApartment408 =>
    (HasMaintenanceKeyInBag || Apartment408Unlocked) &&
    (Step == StoryStep.InvestigateApartment408 || IsViktorArchiveStep(Step));

    private readonly System.Collections.Generic.Dictionary<string, bool>
        lightsBeforeBlackout =
            new System.Collections.Generic.Dictionary<string, bool>();

    public bool RoomReflectionStarted { get; private set; }
    public bool RoomReflectionFinished { get; private set; }

    public bool CanArrangeRoom =>
        Step == StoryStep.ReturnTo403 &&
        RoomReflectionFinished;

    private readonly System.Collections.Generic.HashSet<string> roomItems =
        new System.Collections.Generic.HashSet<string>();

    public int RoomItemsPlaced => roomItems.Count;

    public bool RoomSetupComplete =>
        roomItems.Contains("clothes") &&
        roomItems.Contains("books") &&
        roomItems.Contains("personal");

    public bool PowerIsOut =>
        Step == StoryStep.AskLocAboutPower ||
        Step == StoryStep.GoToBasement;

    [RuntimeInitializeOnLoadMethod(
        RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetSession()
    {
        Instance = null;
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);

        SceneManager.sceneLoaded += OnSceneLoaded;
        Inventory = Chapter2Inventory.EnsureExists();
        Chapter2Checkpoint.EnsureExists();
    }

    public static void BeginChapter()
    {
        if (IsActive)
            return;

        new GameObject("Chapter2Progress")
            .AddComponent<Chapter2Progress>();

        var clock = Object.FindObjectOfType<DayNightCycle>(true);

        if (clock != null)
        {
            clock.useComputerClock = false;
            clock.runClock = false;
            clock.hour = 8f;
        }

        Instance.RefreshObjective();
    }

    public void FinishMorningConversation()
    {
        if (Step != StoryStep.AskLocAboutWoman)
            return;

        Step = StoryStep.ReturnTo403;
        RefreshObjective();
    }

    public void BeginRoomReflection()
    {
        if (Step != StoryStep.ReturnTo403 ||
            RoomReflectionFinished)
            return;

        RoomReflectionStarted = true;
        RefreshObjective();
    }

    public void FinishRoomReflection()
    {
        if (Step != StoryStep.ReturnTo403 ||
            RoomReflectionFinished)
            return;

        RoomReflectionStarted = true;
        RoomReflectionFinished = true;

        RefreshObjective();
    }

    public void MarkSuitcaseOpened()
    {
        if (!CanArrangeRoom)
            return;

        HasOpenedSuitcase = true;
        RefreshObjective();
    }

    public bool IsRoomItemPlaced(string id)
    {
        return id != null && roomItems.Contains(id);
    }

    public void MarkRoomItemPlaced(string id)
    {
        if (!CanArrangeRoom ||
            (id != "clothes" &&
             id != "books" &&
             id != "personal"))
            return;

        if (roomItems.Add(id))
            RefreshObjective();
    }

    public void BeginBlackout()
    {
        if (Step != StoryStep.ReturnTo403)
            return;

        Step = StoryStep.AskLocAboutPower;
        RefreshObjective();
    }

    public void OfferFlashlight()
    {
        if (Step != StoryStep.AskLocAboutPower || HasFlashlight)
            return;

        // Đã nói chuyện xong, cho phép lấy đèn trên quầy.
        FlashlightOffered = true;
        RefreshObjective();
    }

    public void ReceiveFlashlight()
    {
        if (Step != StoryStep.AskLocAboutPower ||
            !FlashlightOffered ||
            HasFlashlight)
        {
            return;
        }

        HasFlashlight = true;
        Step = StoryStep.GoToBasement;

        RefreshObjective();
    }
    public void RememberLightBeforeBlackout(string id, bool on)
    {
        if (string.IsNullOrWhiteSpace(id) ||
            lightsBeforeBlackout.ContainsKey(id))
        {
            return;
        }

        lightsBeforeBlackout.Add(id, on);
    }

    public bool WasLightOnBeforeBlackout(string id)
    {
        return !string.IsNullOrWhiteSpace(id) &&
               lightsBeforeBlackout.TryGetValue(id, out bool on) &&
               on;
    }

    public void CompletePowerRepair()
    {
        if (Step != StoryStep.GoToBasement || !HasFlashlight)
            return;

        HasRestoredFloorPower = true;
        Step = StoryStep.WaitForBasementNoise;
        RefreshObjective();
    }
    public void BeginBasementNoiseInvestigation()
    {
        if (Step != StoryStep.WaitForBasementNoise)
            return;

        Step = StoryStep.InvestigateBasementNoise;
        RefreshObjective();
    }

    public void MarkGalinaBoxOpened()
    {
        if (!HasRestoredFloorPower || !GalinaBoxPulledOut ||
            (Step != StoryStep.ReturnToGalinaBox &&
             Step != StoryStep.WaitForBasementNoise &&
             Step != StoryStep.InvestigateBasementNoise))
            return;

        GalinaBoxOpened = true;
        Step = StoryStep.ReadGalinaLedger;
        RefreshObjective();
    }

    public void MarkGalinaLedgerRead()
    {
        if (HasReadGalinaLedger || !HasRestoredFloorPower || !GalinaBoxOpened ||
            Step != StoryStep.ReadGalinaLedger) return;
        HasReadGalinaLedger = true;
        Step = StoryStep.FindResidentRecords;
        RefreshObjective();
    }

    public void MarkResidentRecord406Read()
    {
        if (HasReadResidentRecord406 || !HasReadGalinaLedger ||
            !HasRestoredFloorPower || !GalinaBoxOpened ||
            Step != StoryStep.FindResidentRecords) return;

        HasReadResidentRecord406 = true;
        Step = StoryStep.FindSergeiEvidence;
        RefreshObjective();
    }
    public void MarkMikhailNewspaperRead()
    {
        if (Step != StoryStep.FindSergeiEvidence || !HasReadResidentRecord406)
            return;

        Step = StoryStep.CheckOtherResidentRecords;
        RefreshObjective();
    }
    public void MarkAnyaRecordRead()
    {
        if (Step != StoryStep.CheckOtherResidentRecords || !HasReadResidentRecord406)
            return;

        Step = StoryStep.FindMaintenanceHandover;
        RefreshObjective();
    }

    public void MarkMaintenanceHandoverRead()
    {
        if (Step != StoryStep.FindMaintenanceHandover)
            return;

        Step = StoryStep.FindMaintenanceKeys;
        RefreshObjective();
    }

    public bool TryCollectMaintenanceKeys()
    {
        if (HasMaintenanceKeys || !HasReadResidentRecord406 ||
            Step != StoryStep.FindMaintenanceKeys)
            return false;

        HasMaintenanceKeys = true;
        Step = StoryStep.ClosePanelAfterScare;
        RefreshObjective();
        return true;
    }
    private bool panelScareHeard;

    public void MarkPanelScareHeard()
    {
        if (Step != StoryStep.ClosePanelAfterScare)
            return;

        panelScareHeard = true;
        RefreshObjective();
    }

    public bool FinishPanelScare()
    {
        if (Step != StoryStep.ClosePanelAfterScare || !panelScareHeard)
            return false;

        panelScareHeard = false;
        Step = StoryStep.InvestigateApartment405;
        RefreshObjective();
        return true;
    }
    public void FinishAnyaLetter()
    {
        if (!HasMaintenanceKeys || Step != StoryStep.InvestigateApartment405)
            return;

        Step = StoryStep.InvestigateApartment408;
        RefreshObjective();
    }

    public void FinishMikhailTape()
    {
        if (!HasMaintenanceKeys || Step != StoryStep.InvestigateApartment408)
            return;

        Step = StoryStep.FindViktorArchive;
        RefreshObjective();
    }
    internal static bool IsViktorArchiveStep(StoryStep step) =>
    step == StoryStep.FindViktorArchive ||
    step == StoryStep.FindViktorFile ||
    step == StoryStep.FindOriginalPlan1982 ||
    step == StoryStep.CompareResidentPlan ||
    IsAfterBlueprint(step);

    internal void AdvanceViktorArchive(StoryStep inspectedStep)
    {
        if (!HasMaintenanceKeys || Step != inspectedStep)
            return;

        switch (Step)
        {
            case StoryStep.FindViktorArchive:
                Step = StoryStep.FindViktorFile;
                break;
            case StoryStep.FindViktorFile:
                Step = StoryStep.FindOriginalPlan1982;
                break;
            case StoryStep.FindOriginalPlan1982:
                Step = StoryStep.CompareResidentPlan;
                break;
            case StoryStep.CompareResidentPlan:
                Step = StoryStep.Chapter3Complete;
                break;
            default:
                return;
        }

        RefreshObjective();
    }
    public void MarkBasementNoiseHeard()
    {
        if (HasRestoredFloorPower) HasHeardBasementNoise = true;
    }

    public void MarkGalinaBoxPulledOut()
    {
        if (HasRestoredFloorPower)
            GalinaBoxPulledOut = true;
    }

    internal void UnlockMaintenanceApartment(int apartment)
    {
        if (!HasMaintenanceKeys) return;
        if (apartment == 405) Apartment405Unlocked = true;
        if (apartment == 408) Apartment408Unlocked = true;
    }

    public Chapter2SaveData CaptureCheckpoint()
    {
        var data = new Chapter2SaveData
        {
            step = Step.ToString(),
            hasFlashlight = HasFlashlight,
            flashlightOffered = FlashlightOffered,
            hasOpenedSuitcase = HasOpenedSuitcase,
            hasRestoredFloorPower = HasRestoredFloorPower,
            hasHeardBasementNoise = HasHeardBasementNoise,
            roomReflectionStarted = RoomReflectionStarted,
            roomReflectionFinished = RoomReflectionFinished,
            galinaBoxPulledOut = GalinaBoxPulledOut,
            galinaBoxOpened = GalinaBoxOpened,
            hasReadGalinaLedger = HasReadGalinaLedger,
            hasReadResidentRecord406 = HasReadResidentRecord406,
            hasMaintenanceKeys = HasMaintenanceKeys,
            apartment405Unlocked = Apartment405Unlocked,
            apartment408Unlocked = Apartment408Unlocked,
            roomItems = new System.Collections.Generic.List<string>(roomItems)
        };
        SaveFinalStory(data);
        Inventory.SaveTo(data);
        data.roomItems.Sort(System.StringComparer.Ordinal);
        foreach (var pair in lightsBeforeBlackout)
            data.lightsBeforeBlackout.Add(new Chapter1LightData
                { id = pair.Key, on = pair.Value });
        data.lightsBeforeBlackout.Sort((a,b) =>
            System.StringComparer.Ordinal.Compare(a.id,b.id));
        return data;
    }

    public static void RestoreCheckpoint(Chapter2SaveData data)
    {
        StoryStep step;
        if (data == null || !System.Enum.TryParse(data.step, out step) ||
            !System.Enum.IsDefined(typeof(StoryStep), step))
            throw new System.ArgumentException("Mốc Chapter 2 không hợp lệ.");

        if (!IsActive)
            new GameObject("Chapter2Progress").AddComponent<Chapter2Progress>();

        var p = Instance;
        p.Step = step;
        p.HasFlashlight = data.hasFlashlight;
        p.FlashlightOffered = data.flashlightOffered;
        p.HasOpenedSuitcase = data.hasOpenedSuitcase;
        p.HasRestoredFloorPower = data.hasRestoredFloorPower;
        p.HasHeardBasementNoise = data.hasHeardBasementNoise;
        p.RoomReflectionStarted = data.roomReflectionStarted;
        p.RoomReflectionFinished = data.roomReflectionFinished;
        p.GalinaBoxPulledOut = data.galinaBoxPulledOut;
        p.GalinaBoxOpened = data.galinaBoxOpened;
        p.HasReadGalinaLedger = data.hasReadGalinaLedger;
        p.HasReadResidentRecord406 = data.hasReadResidentRecord406;
        p.HasMaintenanceKeys = data.hasMaintenanceKeys;
        p.Apartment405Unlocked = data.apartment405Unlocked;
        p.Apartment408Unlocked = data.apartment408Unlocked;
        p.LoadFinalStory(data);
        p.Inventory.LoadFrom(data);
        p.roomItems.Clear();
        foreach (var id in data.roomItems) p.roomItems.Add(id);
        p.lightsBeforeBlackout.Clear();
        foreach (var light in data.lightsBeforeBlackout)
            p.lightsBeforeBlackout[light.id] = light.on;
        p.RefreshObjective();
    }

    public void FinishRepairReport()
    {
        if (Step != StoryStep.ReportPowerRestored)
            return;

        Step = StoryStep.ReturnTo403AfterRepair;
        RefreshObjective();
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        StartCoroutine(RefreshAfterSceneLoad());
    }

    private IEnumerator RefreshAfterSceneLoad()
    {
        yield return null;
        RefreshObjective();
    }

    public void RefreshObjective()
    {
        if (Chapter1Objectives.Instance == null)
            return;

        string text = "";

        switch (Step)
        {
            case StoryStep.CheckOtherResidentRecords:
                text = "Đối chiếu hồ sơ Anya K. — căn hộ 405.";
                break;
            case StoryStep.FindMaintenanceHandover:
                text = "Xem phiếu bàn giao chìa khóa trên nóc tủ hồ sơ.";
                break;
            case StoryStep.FindMaintenanceKeys:
                text = "Tìm chùm chìa khóa ở bàn dụng cụ dưới hầm.";
                break;
            case StoryStep.ClosePanelAfterScare:
                text = panelScareHeard ? "Quay lại đóng cửa tủ điện dưới hầm." : "";
                break;
            case StoryStep.InvestigateApartment405:
                text = "Lên tầng 4, kiểm tra căn hộ 405.";
                break;
            case StoryStep.InvestigateApartment408:
                text = "Kiểm tra căn hộ 408 của Mikhail S.";
                break;
            case StoryStep.FindViktorArchive:
                text = "Xuống hầm, tìm dấu vết người thợ bảo trì ở bàn dụng cụ.";
                break;

            case StoryStep.FindViktorFile:
                text = "Tìm hồ sơ công tác của Viktor trên kệ cạnh bàn bảo trì.";
                break;

            case StoryStep.FindOriginalPlan1982:
                text = "Tìm bản vẽ tầng 4 năm 1982 trên bàn bảo trì.";
                break;

            case StoryStep.CompareResidentPlan:
                text = "Lên tầng 4. Mở túi [Tab], cầm bản vẽ để đối chiếu ở cầu thang.";
                break;

            case StoryStep.Chapter3Complete:
                text = "Kiểm tra tủ kỹ thuật ở cuối hành lang tầng 4.";
                break;

            case StoryStep.InspectTechnicalSightPort:
                text = "Tìm mã nắp 403.\n[Tab] Lấy bản vẽ 1982";
                break;
            case StoryStep.ReadSurveillanceLedger:
                text = "Kiểm tra cuốn sổ để trên bệ gỗ.";
                break;
            case StoryStep.ReturnTo403AtNight:
                text = "Về căn 403. Đến cạnh giường trong phòng ngủ và nhấn [E] để chờ trời tối.";
                break;
            case StoryStep.FollowAtticFootsteps:
                text = "Bật đèn pin [F], quay vào lối kỹ thuật và lần theo dấu chân.";
                break;
            case StoryStep.ExploreSecretArchive:
                text = ArchiveObjective();
                break;
            case StoryStep.FinishedStory:
                text = "Đã hoàn thành Chương 5.";
                break;

            case StoryStep.AskLocAboutWoman:
                text =
                    "Xuống quầy quản lý, hỏi chú Lộc về người phụ nữ.";
                break;

            case StoryStep.ReturnTo403:
                if (!RoomReflectionFinished)
                {
                    text = RoomReflectionStarted
                        ? ""
                        : "Trở về phòng 403.";
                }
                else if (!HasOpenedSuitcase)
                {
                    text = "Mở vali cạnh giường để sắp xếp đồ.";
                }
                else if (RoomSetupComplete)
                {
                    text = "Đến bàn và bắt đầu làm bài.";
                }
                else
                {
                    text = "Sắp xếp đồ đạc (" +
                           RoomItemsPlaced +
                           "/3): lấy từng món trong vali.";
                }
                break;

            case StoryStep.AskLocAboutPower:
                text = FlashlightOffered
                    ? "Lấy đèn pin trên quầy quản lý."
                    : "Xuống quầy quản lý, báo chú Lộc về việc mất điện.";
                break;
            case StoryStep.GoToBasement:
                var player = ApartmentSceneTraveller.Instance;
                var flashlight = player != null ? player.GetComponentInChildren<Chapter2Flashlight>(true) : null;
                KeyCode toggleKey = flashlight != null ? flashlight.toggleKey : KeyCode.F;
                text = $"Bật đèn cầu thang rồi xuống hầm tìm tủ điện tầng 4.\n[{toggleKey}] Bật/tắt đèn pin.";
                break;

            case StoryStep.WaitForBasementNoise:
                text = "";
                break;

            case StoryStep.InvestigateBasementNoise:
                text = "Kiểm tra tiếng động ở góc kệ dưới hầm.";
                break;

            case StoryStep.ReadGalinaLedger:
                text = "Kiểm tra cuốn sổ trong thùng đồ phòng 412.";
                break;
            case StoryStep.FindResidentRecords:
                text = "Tìm hồ sơ của Mikhail S. — căn hộ 408.";
                break;

            case StoryStep.FindSergeiEvidence:
                text = "Tìm thêm giấy tờ về Mikhail S.";
                break;
            case StoryStep.AskLocAboutGalina:
                text = "Trở lại quầy quản lý, hỏi chú Lộc về Galina ở phòng 412.";
                break;

            case StoryStep.ReturnToGalinaBox:
                text = "Quay xuống hầm, kiểm tra thùng đồ của Galina — phòng 412.";
                break;
            case StoryStep.ReportPowerRestored:
                text =
                    "Trở lên sảnh, báo chú Lộc về nhánh điện cuối dãy.";
                break;

            case StoryStep.ReturnTo403AfterRepair:
                text =
                    "Trở về phòng 403. Nhánh điện cuối dãy vẫn được cô lập.";
                break;
        }

        Chapter1Objectives.Instance.SetGuidance(text);
    }

    private void OnDestroy()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;

        if (Instance == this)
            Instance = null;
    }
}
