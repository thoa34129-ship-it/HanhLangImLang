using StoryStep = Chapter2Progress.StoryStep;
using StoryEnding = Chapter2Progress.StoryEnding;

public sealed class Chapter5LobbyExit : ChapterStoryReader
{
    protected override bool CanCancel => true;
    protected override string ContinuePrompt => "[E / Space] Rời đi · [Q] Ở lại";
    protected override bool IsAvailable(Chapter2Progress story) =>
        story.FinalBlackout && story.Step != StoryStep.FinishedStory;

    public override string GetInteractionText()
    {
        var story = Chapter2Progress.Instance;
        if (story == null) return base.GetInteractionText();
        return story.ExitEnding switch
        {
            StoryEnding.Dawn => "Rời chung cư cùng bản sao",
            StoryEnding.LocHelps => "Rời chung cư cùng hồ sơ",
            _ => "Bỏ chạy ra khỏi chung cư"
        };
    }

    protected override string ReadContent(Chapter2Progress story) => story.ExitEnding switch
    {
        StoryEnding.Escape => "Mình có thể chạy ngay bây giờ. Nếu đi, mình sẽ bỏ lại mọi thứ trong tòa nhà.",
        StoryEnding.LocHelps => "Chú Lộc đã chỉ lối ra. Mình sẽ mang hồ sơ đến cảnh sát tỉnh.",
        _ => "Mình đã sao chép tài liệu. Trời bắt đầu sáng. Đến lúc ra khỏi đây."
    };

    protected override void Advance(ApartmentSceneTraveller player, Chapter2Progress story)
    {
        if (!story.FinishStory(story.ExitEnding)) return;
        Chapter2Checkpoint.Instance?.WriteCheckpoint();
        if (story.Ending != StoryEnding.LocHelps ||
            UnityEngine.Object.FindObjectOfType<Chapter5EndingPresentation>() == null)
            player.TravelTo("Assets/MapMain/Town.unity", "Town_FromLobby");
    }
}
