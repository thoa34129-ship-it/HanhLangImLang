using System.Collections;
using UnityEngine;
using StoryStep = Chapter2Progress.StoryStep;

public sealed class Chapter4SurveillanceLedger : ChapterStoryReader
{
    [SerializeField] private AudioSource soundBeyondWall;

    protected override bool IsAvailable(Chapter2Progress story) =>
        story.Step is StoryStep.ReadSurveillanceLedger or StoryStep.ReturnTo403AtNight;

    protected override IEnumerator PresentFollowUp(System.Action<bool> complete)
    {
        if (Chapter2Progress.Instance?.Step != StoryStep.ReadSurveillanceLedger)
        {
            complete(true);
            yield break;
        }

        yield return PauseClock.WaitRealtime(.35f);
        if (soundBeyondWall != null) soundBeyondWall.Play();
        yield return ReadPage(
            "Cả giờ mình đi mua nước cũng có trong sổ. Hắn đã nhìn mình từ đây... Mực còn mới. Hắn có thể vẫn quanh đây.\n\nPhải ra khỏi lối này trước. Về 403, mình chờ cạnh giường. Nếu hắn quay lại, mình sẽ nghe thấy từ bên kia vách.",
            "LÂM", complete, "[E / Space] Đặt sổ lại");
    }

    protected override void Advance(ApartmentSceneTraveller player, Chapter2Progress story) =>
        story.AdvanceFinalStep(StoryStep.ReadSurveillanceLedger, StoryStep.ReturnTo403AtNight);
}
