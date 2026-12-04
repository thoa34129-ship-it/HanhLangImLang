using System.Collections;
using UnityEngine;

public sealed class Chapter5CopyRecords : ChapterStoryReader
{
    [SerializeField] private Renderer lastLedgerPage;
    [SerializeField] private Material lastLedgerInk;
    [SerializeField] private AudioSource roofExit;
    private bool inkRevealed;

    private void Update()
    {
        if (!IsBusy && !inkRevealed && Chapter2Progress.Instance?.CopiedArchive == true)
            RevealLastPage();
    }

    protected override bool IsAvailable(Chapter2Progress story) =>
        story.ArchiveIsOpen && story.HasAllArchiveEvidence && !story.CopiedArchive;

    protected override IEnumerator PresentFollowUp(System.Action<bool> complete)
    {
        RevealLastPage();
        if (roofExit != null) roofExit.Play();
        yield return ReadPage(
            "LÂM ĐANG ĐỨNG TRONG PHÒNG NÀY.\n\nMực còn ướt. Lâm quay ngoắt lại. Một tràng bước chân chạy về phía lỗ thông gió tầng mái, rồi căn phòng im bặt.",
            "TRANG CUỐI · BẢN DỊCH", complete);
    }

    private void RevealLastPage()
    {
        if (lastLedgerPage != null && lastLedgerInk != null)
            lastLedgerPage.sharedMaterial = lastLedgerInk;
        inkRevealed = true;
    }

    protected override void Advance(ApartmentSceneTraveller player, Chapter2Progress story) =>
        story.CopyArchive();
}
