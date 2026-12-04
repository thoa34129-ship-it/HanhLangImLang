using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(BoxCollider))]
public class Chapter2BasementLightHint : MonoBehaviour
{
    [SerializeField] private LightSwitch basementSwitch;

    [TextArea(2, 4)]
    [SerializeField] private string entranceThought =
        "Có công tắc ngay cạnh cửa. Thử bật đèn dưới hầm xem.";

    [TextArea(2, 4)]
    [SerializeField] private string lightThought =
        "Chỉ sáng được từng khoảng… Chỗ tủ điện vẫn tối. " +
        "Mình phải dùng thêm đèn pin.";

    private BoxCollider area;
    private bool entranceHintShown;
    private bool lightHintShown;

    private void Awake()
    {
        area = GetComponent<BoxCollider>();
        area.isTrigger = true;
        gameObject.layer = LayerMask.NameToLayer("Ignore Raycast");
    }

    private void Update()
    {
        if (PauseMenuController.InputBlocked || basementSwitch == null)
            return;

        var progress = Chapter2Progress.Instance;
        var player = ApartmentSceneTraveller.Instance;
        var dialogue = OpeningGuidance.Instance;

        if (progress == null ||
            progress.Step != Chapter2Progress.StoryStep.GoToBasement ||
            player == null || player.IsTravelling ||
            dialogue == null || Chapter1Continue.IsLoading ||
            NPCDialogue.AnyDialogueActive)
            return;

        Vector3 body = player.BodyCenter;
        if ((area.ClosestPoint(body) - body).sqrMagnitude > 0.0001f)
            return;

        if (!basementSwitch.isOn && !entranceHintShown)
        {
            entranceHintShown = dialogue.TryShowThought(entranceThought, 4f);
        }
        else if (basementSwitch.IsStableOn && !lightHintShown)
        {
            lightHintShown = dialogue.TryShowThought(lightThought, 5f, true);
            if (lightHintShown)
                entranceHintShown = true;
        }
    }
}
