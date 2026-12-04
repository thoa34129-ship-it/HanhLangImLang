using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

[RequireComponent(typeof(NPCDialogue))]
public class Chapter2LocDialogue : MonoBehaviour
{
    [Header("Buổi sáng: hỏi về người phụ nữ")]
    public List<NPCDialogue.DialogueLine> morningLines =
        new List<NPCDialogue.DialogueLine>();

    [Header("Chiều tối: báo mất điện")]
    public List<NPCDialogue.DialogueLine> blackoutLines =
        new List<NPCDialogue.DialogueLine>();

    [Header("Sau khi cấp lại điện")]
    public List<NPCDialogue.DialogueLine> repairLines =
        new List<NPCDialogue.DialogueLine>();
    [Header("Hỏi về Galina sau khi thấy nhãn thùng")]
    public List<NPCDialogue.DialogueLine> galinaLines =
        new List<NPCDialogue.DialogueLine>();
    private NPCDialogue npc;
    private int currentMode = -1;

    private void Awake()
    {
        npc = GetComponent<NPCDialogue>();
        npc.requireLuggageBeforeTalking = false;

        if (npc.onDialogueEnd == null)
            npc.onDialogueEnd = new UnityEvent();

        npc.onDialogueEnd.AddListener(OnConversationFinished);
        npc.enabled = Chapter2Progress.IsActive;
    }

    private void Update()
    {
        if (PauseMenuController.InputBlocked)
            return;

        if (!Chapter2Progress.IsActive)
        {
            npc.enabled = false;
            return;
        }

        npc.enabled = true;

        if (NPCDialogue.AnyDialogueActive)
            return;

        int mode = (int)Chapter2Progress.Instance.Step;

        if (mode == currentMode)
            return;

        currentMode = mode;

        List<NPCDialogue.DialogueLine> lines;

        switch (Chapter2Progress.Instance.Step)
        {
            case Chapter2Progress.StoryStep.AskLocAboutGalina:
                lines = galinaLines;
                break;
            case Chapter2Progress.StoryStep.AskLocAboutWoman:
                lines = morningLines;
                break;

            case Chapter2Progress.StoryStep.ReturnTo403:
                lines = Reminder(
                    "Cháu cứ về phòng nghỉ đi. Đừng lại gần căn cuối dãy.");
                break;

            case Chapter2Progress.StoryStep.AskLocAboutPower:
                lines = blackoutLines;
                break;

            case Chapter2Progress.StoryStep.ReportPowerRestored:
                lines = repairLines;
                break;

            case Chapter2Progress.StoryStep.ReturnTo403AfterRepair:
                lines = Reminder(
                    "Cứ để nguyên nhánh đó. Mai tôi gọi người xuống kiểm tra.");
                break;

            case Chapter2Progress.StoryStep.ReadGalinaLedger:
            case Chapter2Progress.StoryStep.FindResidentRecords:
            case Chapter2Progress.StoryStep.FindSergeiEvidence:
            case Chapter2Progress.StoryStep.CheckOtherResidentRecords:
            case Chapter2Progress.StoryStep.FindMaintenanceHandover:
            case Chapter2Progress.StoryStep.FindMaintenanceKeys:
            case Chapter2Progress.StoryStep.InvestigateApartment405:
            case Chapter2Progress.StoryStep.InvestigateApartment408:
            case Chapter2Progress.StoryStep.FindViktorArchive:
                lines = Reminder(
                    "Đồ cũ dưới hầm để nguyên chỗ. Sửa điện xong thì lên nghỉ đi.");
                break;

            default:
                lines = Reminder(
                    "Cửa xuống hầm ở cạnh cầu thang. Tìm cầu dao có nhãn tầng 4.");
                break;
        }

        npc.dialogueLines = lines;
        npc.repeatDialogueLines = lines;
    }

    private static List<NPCDialogue.DialogueLine> Reminder(string content)
    {
        return new List<NPCDialogue.DialogueLine>
        {
            new NPCDialogue.DialogueLine
            {
                speaker = "CHÚ LỘC",
                content = content
            }
        };
    }

    private void OnConversationFinished()
    {
        if (!Chapter2Progress.IsActive)
            return;

        var progress = Chapter2Progress.Instance;
        if (progress.Step == Chapter2Progress.StoryStep.AskLocAboutGalina)
        {
            progress.FinishGalinaInquiry();
            return;
        }

        if (progress.Step == Chapter2Progress.StoryStep.AskLocAboutWoman)
        {
            progress.FinishMorningConversation();
            return;
        }

        if (progress.Step == Chapter2Progress.StoryStep.ReportPowerRestored)
        {
            progress.FinishRepairReport();
            return;
        }

        if (progress.Step == Chapter2Progress.StoryStep.AskLocAboutPower)
            progress.OfferFlashlight();
    }

    private void OnDestroy()
    {
        if (npc != null && npc.onDialogueEnd != null)
            npc.onDialogueEnd.RemoveListener(OnConversationFinished);
    }
}
