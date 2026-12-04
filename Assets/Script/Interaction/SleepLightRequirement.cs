using UnityEngine;

[DisallowMultipleComponent]
public class SleepLightRequirement : MonoBehaviour
{
    [Header("Chỉ kéo các công tắc bên trong căn hộ 403")]
    public LightSwitch[] roomSwitches;

    public bool CanSleep(out string reason)
    {
        reason = "";

        if (roomSwitches == null)
            return true;

        foreach (LightSwitch roomSwitch in roomSwitches)
        {
            if (roomSwitch == null)
                continue;

            if (roomSwitch.isOn || roomSwitch.IsStarting)
            {
                string name =
                    string.IsNullOrWhiteSpace(roomSwitch.lightName)
                    ? "đèn trong phòng"
                    : roomSwitch.lightName;

                reason =
                    "Mình cần tắt " + name + " trước khi ngủ.";

                return false;
            }
        }

        return true;
    }
}