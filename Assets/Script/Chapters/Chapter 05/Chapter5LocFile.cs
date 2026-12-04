using System.Collections;

public sealed class Chapter5LocFile : ChapterStoryReader
{
    protected override bool StowAfterReading => true;
    protected override string ContinuePrompt => "[E / Space] Đọc thư";

    protected override bool IsAvailable(Chapter2Progress story) => story.ArchiveIsOpen &&
        story.CanRead403File && !story.HasArchiveEvidence(Chapter2Progress.ArchiveEvidence.LocFile);

    private void LateUpdate()
    {
        if (IsBusy || LiftedProp == null) return;
        bool carried = Chapter2Progress.Instance?.HasArchiveEvidence(Chapter2Progress.ArchiveEvidence.LocFile) == true;
        if (LiftedProp.gameObject.activeSelf == carried) LiftedProp.gameObject.SetActive(!carried);
    }

    protected override IEnumerator PresentFollowUp(System.Action<bool> complete)
    {
        yield return ReadPage(
            "Chú từng bị theo dõi. Chú nhận trông coi chung cư để sống sót. Lời dặn đừng mở cửa sau 11 giờ là cách chú cảnh báo người mới.",
            "THƯ CỦA CHÚ LỘC", complete, "[E / Space] Cất hồ sơ vào túi");
    }

    protected override void Advance(ApartmentSceneTraveller player, Chapter2Progress story)
    {
        story.RecordArchiveEvidence(Chapter2Progress.ArchiveEvidence.LocFile);
        if (LiftedProp != null) LiftedProp.gameObject.SetActive(false);
        Guidance.TryShowThought("Mình giữ hộ chiếu và lá thư này để hỏi chú Lộc.", 3.5f);
    }
}
