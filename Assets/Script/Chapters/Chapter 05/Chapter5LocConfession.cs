
using System.Collections;
using UnityEngine;

public sealed class Chapter5LocConfession : ChapterStoryReader
{
    protected override float InteractDistance => 2.25f;
    protected override bool StowAfterReading => true;
    protected override string ContinuePrompt => "[E / Space] Nghe tiếp";
    protected override bool IsAvailable(Chapter2Progress story) =>
        story.ArchiveIsOpen && story.HasEvidenceForLoc && !story.LocConfessed;

    protected override IEnumerator Present(ApartmentSceneTraveller player, Chapter2Progress story,
        System.Action<bool> complete)
    {
        var documents = LiftedProp;
        if (documents != null)
        {
            var view = player.PlayerCamera.transform;
            documents.SetPositionAndRotation(
                view.position + view.rotation * new Vector3(-.25f, -.47f, .38f), view.rotation);
            documents.gameObject.SetActive(true);
        }
        yield return base.Present(player, story, complete);
    }

    protected override IEnumerator PresentFollowUp(System.Action<bool> complete)
    {
        yield return ReadPage(
            "Tôi chỉ mong lời dặn sau 11 giờ giữ được cậu an toàn. Cậu cất hồ sơ đi. Tôi sẽ giúp cậu ra ngoài, đem chúng thẳng đến cảnh sát tỉnh.",
            "CHÚ LỘC", complete, "[E / Space] Cất hồ sơ lại");
    }

    protected override void RestorePresentation()
    {
        base.RestorePresentation();
        if (LiftedProp != null) LiftedProp.gameObject.SetActive(false);
    }

    protected override void Advance(ApartmentSceneTraveller player, Chapter2Progress story) =>
        story.ConfirmLocConfession();
}
