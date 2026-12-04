using TMPro;
using UnityEngine;
using System.Collections.Generic;

public class Chapter1Objectives : MonoBehaviour
{
    public bool HasUnlockedRoom403 { get; private set; }

    public void MarkRoom403Unlocked()
    {
        HasUnlockedRoom403 = true;
    }
    public void CompleteChapter1()
    {
        if (FirstNightStage != 4)
            return;

        FirstNightStage = 5;
        SetGuidance("Đã hoàn thành Chapter 1.");
    }
    // 0: chưa ngủ sang đêm
    // 1: đã sang đêm, chưa nghe xong tiếng động
    // 2: đã nghe xong, cần kiểm tra tường
    public int FirstNightStage { get; private set; }

    public void BeginFirstNight()
    {
        if (FirstNightStage != 0)
            return;

        FirstNightStage = 1;
        SetGuidance("");
    }

    public void CompleteWallSounds()
    {
        if (FirstNightStage != 1)
            return;

        FirstNightStage = 2;

        SetGuidance(
       "Đến cửa chính, lắng nghe tiếng động.");
    }
    public void CompleteWallInspection()
    {
        if (FirstNightStage != 2)
            return;

        FirstNightStage = 3;

        SetGuidance("Ra hành lang kiểm tra.");
    }
    // 4: đã gặp bóng người ngoài hành lang, cần trở về 403.
    public void CompleteHallwayEncounter()
    {
        if (FirstNightStage != 3)
            return;

        FirstNightStage = 4;

        SetGuidance(
            "Trở về phòng 403, đóng cửa và đến giường nghỉ ngơi.");
    }

    public bool HasRested { get; private set; }

    public void MarkRested()
    {
        HasRested = true;
        SetGuidance("Đã nghỉ ngơi.");
    }
    public bool HasPlacedSuitcase { get; private set; }

    public void MarkSuitcasePlaced()
    {
        HasPlacedSuitcase = true;
        SetGuidance("Lại gần giường để nghỉ ngơi.");
    }
    private MonoBehaviour evidenceOverlay;

    internal void SetEvidenceOverlay(MonoBehaviour owner, bool showing)
    {
        if (!showing && evidenceOverlay != owner) return;

        evidenceOverlay = showing ? owner : null;
        if (objectiveText != null) objectiveText.enabled = !showing;
    }

    public void SetGuidance(string content)
    {
        if (objectiveText == null)
            return;

        if (!objectiveText.gameObject.activeSelf)
            objectiveText.gameObject.SetActive(true);

        if (objectiveText.text != content)
            objectiveText.text = content;
    }
    private readonly HashSet<string> roomsEverLit =
    new HashSet<string>();

    public bool BedroomSettlingHintShown { get; private set; }

    public bool HasRoomBeenLit(string roomId)
    {
        return !string.IsNullOrWhiteSpace(roomId) &&
               roomsEverLit.Contains(roomId);
    }

    public void MarkBedroomSettlingHintShown()
    {
        BedroomSettlingHintShown = true;
    }
    public bool ApartmentLightHintShown { get; private set; }
    public bool ApartmentSettlingHintShown { get; private set; }

    // Apartment hints remain separate from the old numbered objectives.
    public bool HasEnteredBedroom { get; private set; }
    public bool ApartmentBedroomHintShown { get; private set; }

    public void MarkEnteredBedroom()
    {
        HasEnteredBedroom = true;
    }

    public void MarkApartmentBedroomHintShown()
    {
        ApartmentBedroomHintShown = true;
    }

    public void MarkApartmentLightHintShown()
    {
        ApartmentLightHintShown = true;
    }

    public void MarkApartmentSettlingHintShown()
    {
        ApartmentSettlingHintShown = true;
    }
    private readonly Dictionary<string, bool> roomLightStates =
    new Dictionary<string, bool>();

    public bool TryGetRoomLightState(string switchId, out bool on)
    {
        on = false;

        if (string.IsNullOrWhiteSpace(switchId))
            return false;

        return roomLightStates.TryGetValue(switchId, out on);
    }

    public void RememberRoomLight(string switchId, bool on)
    {
        if (string.IsNullOrWhiteSpace(switchId))
            return;

        roomLightStates[switchId] = on;

        // Chỉ ghi nhận khi bóng đèn đã sáng ổn định.
        if (on)
            roomsEverLit.Add(switchId);

        if (switchId == "living_room")
            RememberApartmentLights(on);
    }
    public static Chapter1Objectives Instance { get; private set; }

    [SerializeField] private TMP_Text objectiveText;

    private int currentStep = 0;
    public bool HasPickedUpSuitcase => currentStep >= 1;
    public bool HasTalkedToLoc => currentStep >= 2;
    public bool HasApartmentLightState { get; private set; }
    public bool ApartmentLightsOn { get; private set; }

    // Giữ lại mốc đã từng bật điện,
    // kể cả sau đó người chơi tắt đèn.
    public bool HasTurnedOnApartmentLights { get; private set; }

    public void RememberApartmentLights(bool on)
    {
        HasApartmentLightState = true;
        ApartmentLightsOn = on;

        if (on)
            HasTurnedOnApartmentLights = true;
    }
    private readonly string[] objectives =
 {
    "Lấy hành lý ở phía sau xe.",
    "Nói chuyện với chú Lộc.",
    "Lên tầng 4, tìm phòng 403.",
    "Dùng chìa khóa mở cửa phòng 403.",
    "Vào phòng và nghỉ ngơi.",
    "Kiểm tra tiếng động sau bức tường.",
    "Ra hành lang kiểm tra.",
    "Trở về phòng 403.",
    "Chapter 1 hoàn thành."
};
    public void FinishPickingUpSuitcase()
    {
        if (currentStep != 0) return;

        suitcasePickupFrame = Time.frameCount;
        SetStep(1);
    }
    private int suitcasePickupFrame = -1;

    public bool CanTalkToLoc =>
        currentStep >= 1 &&
        Time.frameCount > suitcasePickupFrame;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;

        // Đọc đường dẫn scene trước khi HUD được giữ qua scene.
        var save = Chapter1Continue.ForScene(
            gameObject.scene.path);

        DontDestroyOnLoad(gameObject);

        if (save != null)
            RestoreSaveData(save);
        else
            RefreshText();
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

    private void RefreshText()
    {
        if (objectiveText != null)
            objectiveText.text = objectives[currentStep];
    }

    public void FinishTalkingToLoc()
    {
        SetStep(2);
    }

    public void SetStep(int nextStep)
    {
        // Chỉ chuyển sang bước kế tiếp.
        // Nói chuyện lại không làm nhiệm vụ quay về bước cũ.
        if (nextStep != currentStep + 1)
            return;

        if (nextStep >= objectives.Length)
            return;

        currentStep = nextStep;
        RefreshText();
    }

    [ContextMenu("Test Next Objective")]
    private void TestNextObjective()
    {
        if (Application.isPlaying)
            SetStep(currentStep + 1);
    }
    public Chapter1ProgressData CaptureSaveProgress()
    {
        var data = new Chapter1ProgressData
        {
            currentStep = currentStep,
            firstNightStage = FirstNightStage,
            hasUnlockedRoom403 = HasUnlockedRoom403,
            hasPlacedSuitcase = HasPlacedSuitcase,
            hasRested = HasRested,
            hasEnteredBedroom = HasEnteredBedroom,

            apartmentLightHintShown = ApartmentLightHintShown,
            apartmentSettlingHintShown = ApartmentSettlingHintShown,
            apartmentBedroomHintShown = ApartmentBedroomHintShown,
            bedroomSettlingHintShown = BedroomSettlingHintShown,

            hasApartmentLightState = HasApartmentLightState,
            apartmentLightsOn = ApartmentLightsOn,
            hasTurnedOnApartmentLights = HasTurnedOnApartmentLights,

            roomsEverLit = new List<string>(roomsEverLit)
        };

        foreach (var pair in roomLightStates)
        {
            data.roomLights.Add(new Chapter1LightData
            {
                id = pair.Key,
                on = pair.Value
            });
        }

        return data;
    }
    private readonly Dictionary<string, bool> roomDoorStates =
    new Dictionary<string, bool>();

    public void RememberDoorState(string id, bool open)
    {
        if (!string.IsNullOrWhiteSpace(id))
            roomDoorStates[id] = open;
    }

    public bool TryGetDoorState(string id, out bool open)
    {
        open = false;

        return !string.IsNullOrWhiteSpace(id) &&
               roomDoorStates.TryGetValue(id, out open);
    }

    public List<Chapter1DoorData> CaptureRememberedDoors()
    {
        var result = new List<Chapter1DoorData>();
        foreach (var pair in roomDoorStates)
            result.Add(new Chapter1DoorData { id = pair.Key, open = pair.Value });
        result.Sort((a,b) => System.StringComparer.Ordinal.Compare(a.id,b.id));
        return result;
    }

    public void RestoreSaveData(Chapter1SaveData save)
    {
        var data = save.progress;

        currentStep = Mathf.Clamp(
            data.currentStep, 0, objectives.Length - 1);

        FirstNightStage = data.firstNightStage;
        HasUnlockedRoom403 =
    data.hasUnlockedRoom403 ||
    (save.hasRoomKey &&
     (data.hasRested || data.firstNightStage >= 1));

        HasPlacedSuitcase = data.hasPlacedSuitcase;
        HasRested = data.hasRested;
        HasEnteredBedroom = data.hasEnteredBedroom;

        ApartmentLightHintShown = data.apartmentLightHintShown;
        ApartmentSettlingHintShown = data.apartmentSettlingHintShown;
        ApartmentBedroomHintShown = data.apartmentBedroomHintShown;
        BedroomSettlingHintShown = data.bedroomSettlingHintShown;

        HasApartmentLightState = data.hasApartmentLightState;
        ApartmentLightsOn = data.apartmentLightsOn;
        HasTurnedOnApartmentLights =
            data.hasTurnedOnApartmentLights;

        roomLightStates.Clear();

        foreach (var light in data.roomLights)
        {
            if (light != null &&
                !string.IsNullOrWhiteSpace(light.id))
            {
                roomLightStates[light.id] = light.on;
            }
        }

        roomsEverLit.Clear();

        foreach (string id in data.roomsEverLit)
        {
            if (!string.IsNullOrWhiteSpace(id))
                roomsEverLit.Add(id);
        }

        roomDoorStates.Clear();

        foreach (var door in save.doors)
        {
            if (door != null)
                RememberDoorState(door.id, door.open);
        }

        NPCMoveAway.hasRoomKey = save.hasRoomKey;

        if (FirstNightStage == 2)
            SetGuidance("Đến cửa chính, lắng nghe tiếng động.");
        else if (FirstNightStage == 3)
            SetGuidance("Ra hành lang kiểm tra.");
        else if (FirstNightStage == 4)
        {
            SetGuidance(
                "Trở về phòng 403, đóng cửa và đến giường nghỉ ngơi.");
        }
        else if (FirstNightStage == 5)
        {
            SetGuidance("Đã hoàn thành Chapter 1.");
        }
        else
        {
            RefreshText();
        }
    }
}

