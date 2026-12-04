using UnityEngine;
using StoryStep = Chapter2Progress.StoryStep;

[DefaultExecutionOrder(950)]
[DisallowMultipleComponent]
public sealed class ChapterCompletionBanner : MonoBehaviour
{
    private StoryStep? previousStep;
    private readonly ChapterStoryCard card = new ChapterStoryCard();
    private float cardUntil;
    private string cardTitle;
    private string cardBody;

    private void LateUpdate()
    {
        var story = Chapter2Progress.Instance;
        if (story == null || Chapter1Continue.IsLoading) return;
        if (previousStep == StoryStep.CompareResidentPlan && story.Step == StoryStep.Chapter3Complete)
            Show("HOÀN THÀNH CHƯƠNG 3", "Chương 4 · Sau bức tường");
        if (previousStep == StoryStep.ReturnTo403AtNight && story.Step == StoryStep.FollowAtticFootsteps)
            Show("HOÀN THÀNH CHƯƠNG 4", "Chương 5 · Căn phòng không tồn tại");
        previousStep = story.Step;
    }

    private void Show(string title, string body)
    {
        cardTitle = title;
        cardBody = body;
        cardUntil = Time.unscaledTime + 2.8f;
    }

    private void OnGUI()
    {
        if (!PauseMenuController.InputBlocked && !Chapter1Continue.IsLoading &&
            Chapter2Progress.Instance?.Step != StoryStep.FinishedStory && Time.unscaledTime < cardUntil)
            card.Draw(cardTitle, cardBody, "", false);
    }
}
