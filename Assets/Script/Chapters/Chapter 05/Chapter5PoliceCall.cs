using StoryEnding = Chapter2Progress.StoryEnding;

public sealed class Chapter5PoliceCall : ChapterStoryReader
{
    protected override bool CanCancel => true;
    protected override string ContinuePrompt => "[E / Space] Gọi · [Q] Dừng";
    protected override bool IsAvailable(Chapter2Progress story) => story.CanReportToLocalPolice;

    protected override void Advance(ApartmentSceneTraveller player, Chapter2Progress story) =>
        story.FinishStory(StoryEnding.LocalPolice);
}
