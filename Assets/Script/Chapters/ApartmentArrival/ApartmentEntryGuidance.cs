using UnityEngine;

[DefaultExecutionOrder(300)]
[RequireComponent(typeof(BoxCollider))]
public class ApartmentEntryGuidance : MonoBehaviour
{
    [Header("Công tắc")]
    public LightSwitch livingRoomSwitch;
    public LightSwitch bedroomSwitch;

    [Header("Vùng bên trong phòng ngủ")]
    public BoxCollider bedroomArea;

    [Header("Lời tự nhủ")]
    [TextArea(2, 3)]
    public string darkRoomLine =
        "Tối quá… tìm công tắc bật đèn đã.";

    [TextArea(2, 3)]
    public string lightsOnLine =
        "Sáng rồi. Tìm phòng ngủ để nghỉ một chút đã.";

    [TextArea(2, 3)]
    public string bedroomEnteredLine =
        "Phòng tối quá… công tắc ở cạnh cửa thì phải.";

    [TextArea(2, 3)]
    public string bedroomLightsOnLine =
        "Để vali cạnh giường rồi nghỉ một chút vậy.";

    [Min(1f)]
    public float lineDuration = 4.5f;

    private BoxCollider area;

    private void Awake()
    {
        area = GetComponent<BoxCollider>();
        area.isTrigger = true;
    }

    private void Start()
    {
        if (livingRoomSwitch == null ||
            bedroomSwitch == null ||
            bedroomArea == null ||
            bedroomArea == area)
        {
            Debug.LogError(
                "ApartmentEntryGuidance: chưa gắn đủ hai " +
                "công tắc và vùng phòng ngủ riêng.", this);

            enabled = false;
        }
    }
    private void UpdatePersistentHint(
    Chapter1Objectives progress, Vector3 bodyCenter)
    {
        bool livingRoomReady =
            livingRoomSwitch.IsStableOn ||
            progress.HasTurnedOnApartmentLights;

        if (!livingRoomReady)
        {
            if (!IsInside(area, bodyCenter))
            {
                progress.SetGuidance("Mở cửa vào phòng 403.");
            }
            else if (livingRoomSwitch.IsStarting)
            {
                progress.SetGuidance("Chờ đèn phòng khách sáng.");
            }
            else
            {
                progress.SetGuidance("Tìm công tắc bật đèn phòng khách.");
            }

            return;
        }

        if (!progress.HasEnteredBedroom &&
            !IsInside(bedroomArea, bodyCenter))
        {
            progress.SetGuidance("Tìm phòng ngủ trong căn hộ.");
            return;
        }

        if (bedroomSwitch.IsStarting)
        {
            progress.SetGuidance("Chờ đèn phòng ngủ sáng ổn định.");
            return;
        }

        bool bedroomReady =
            bedroomSwitch.IsStableOn ||
            progress.HasRoomBeenLit(bedroomSwitch.switchId);

        if (!bedroomReady)
        {
            progress.SetGuidance("Bật đèn phòng ngủ.");
            return;
        }

        progress.SetGuidance("Tìm chỗ đặt hành lý cạnh giường.");
    }
    private void Update()
    {
        if (PauseMenuController.InputBlocked)
            return;
        var player = ApartmentSceneTraveller.Instance;
        var progress = Chapter1Objectives.Instance;
        var dialogue = OpeningGuidance.Instance;

        if (player == null || player.IsTravelling ||
            progress == null || dialogue == null)
            return;
        if (progress.HasPlacedSuitcase)
        {
            if (!progress.HasRested)
                progress.SetGuidance("Lại gần giường để nghỉ ngơi.");

            return;
        }

        if (!livingRoomSwitch.isActiveAndEnabled ||
            !bedroomSwitch.isActiveAndEnabled)
            return;
        UpdatePersistentHint(progress, player.BodyCenter);

        if (!IsInside(area, player.BodyCenter))
            return;

        bool livingRoomReady =
            livingRoomSwitch.IsStableOn ||
            progress.HasTurnedOnApartmentLights;

        if (!livingRoomReady)
        {
            if (livingRoomSwitch.IsStarting)
                return;

            if (!progress.ApartmentLightHintShown &&
                dialogue.TryShowThought(
                    darkRoomLine, lineDuration))
            {
                progress.MarkApartmentLightHintShown();
            }

            return;
        }

        if (IsInside(bedroomArea, player.BodyCenter))
        {
            progress.MarkEnteredBedroom();
            if (bedroomSwitch.IsStarting)
                return;
            bool bedroomReady =
                bedroomSwitch.IsStableOn ||
                progress.HasRoomBeenLit(bedroomSwitch.switchId);

            if (!bedroomReady)
            {
                if (bedroomSwitch.IsStarting)
                    return;

                if (!progress.ApartmentBedroomHintShown &&
                    dialogue.TryShowThought(
                        bedroomEnteredLine, lineDuration, replaceCurrent: true))
                {
                    progress.MarkApartmentBedroomHintShown();
                }

                return;
            }

            // Chỉ tới đây sau khi đèn phòng ngủ đã sáng ổn định.
            if (!progress.BedroomSettlingHintShown &&
                dialogue.TryShowThought(
                    bedroomLightsOnLine, lineDuration, replaceCurrent: true))
            {
                progress.MarkBedroomSettlingHintShown();
            }

            return;
        }

        if (!progress.HasEnteredBedroom &&
            !progress.ApartmentSettlingHintShown &&
            dialogue.TryShowThought(
                lightsOnLine, lineDuration, replaceCurrent: true))
        {
            progress.MarkApartmentSettlingHintShown();
        }
    }

    private static bool IsInside(
        BoxCollider volume, Vector3 worldPoint)
    {
        if (volume == null || !volume.enabled ||
            !volume.gameObject.activeInHierarchy)
            return false;

        Vector3 point =
            volume.transform.InverseTransformPoint(worldPoint)
            - volume.center;

        Vector3 halfSize = volume.size * 0.5f;

        return Mathf.Abs(point.x) <= halfSize.x &&
               Mathf.Abs(point.y) <= halfSize.y &&
               Mathf.Abs(point.z) <= halfSize.z;
    }
}