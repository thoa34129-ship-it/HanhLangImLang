using System.Collections;
using UnityEngine;

public sealed class Chapter5ArchivePhoto : ChapterStoryReader
{
    [SerializeField] private string catalogueCode = "Б-07";

    protected override string ContinuePrompt => "[E / Space] Lật mặt sau";

    protected override bool IsAvailable(Chapter2Progress story) => story.ArchiveIsOpen;

    protected override IEnumerator PresentFollowUp(System.Action<bool> complete)
    {
        var photo = LiftedProp;
        if (photo != null)
        {
            var start = photo.rotation;
            float elapsed = 0f;
            const float duration = .28f;
            while (elapsed < duration)
            {
                elapsed += PauseClock.DeltaTime;
                float angle = Mathf.SmoothStep(0f, 180f, Mathf.Clamp01(elapsed / duration));
                photo.rotation = start * Quaternion.Euler(0f, angle, 0f);
                yield return null;
            }
        }

        yield return ReadPage(
            "Mã lưu trữ " + catalogueCode + ". Mấy ngăn tủ thẻ có dán mã giống vậy. Mình tra thử ngăn này.",
            "MẶT SAU TẤM ẢNH", complete, "[E / Space] Đặt ảnh lại");
    }

    protected override void Advance(ApartmentSceneTraveller player, Chapter2Progress story) =>
        story.RecordArchiveEvidence(Chapter2Progress.ArchiveEvidence.Photos);
}
