using System.Collections;
using UnityEngine;
using StoryStep = Chapter2Progress.StoryStep;

public sealed class Chapter4WaitForNight : ChapterStoryReader
{
    private float fade;

    protected override string ContinuePrompt => "[E / Space] Bắt đầu chờ";

    protected override bool IsTargeted(ApartmentSceneTraveller player, BoxCollider target)
    {
        return player != null && !player.IsTravelling && Time.unscaledTime >= player.NextInteractionTime &&
            target.bounds.Contains(player.BodyCenter);
    }

    protected override bool IsAvailable(Chapter2Progress story) =>
        story.Step == StoryStep.ReturnTo403AtNight;

    protected override IEnumerator PresentFollowUp(System.Action<bool> complete)
    {
        yield return FadeTo(1f, .36f);
        yield return PauseClock.WaitRealtime(.75f);
        yield return FadeTo(0f, .28f);
        complete(true);
    }

    private IEnumerator FadeTo(float target, float duration)
    {
        while (fade != target)
        {
            fade = Mathf.MoveTowards(fade, target, PauseClock.DeltaTime / duration);
            yield return null;
        }
    }

    private void OnGUI()
    {
        if (fade <= 0f || PauseMenuController.InputBlocked) return;
        var color = GUI.color;
        int depth = GUI.depth;
        GUI.depth = -100;
        GUI.color = new Color(0f, 0f, 0f, fade);
        GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
        GUI.color = color;
        GUI.depth = depth;
    }

    protected override void RestorePresentation()
    {
        base.RestorePresentation();
        fade = 0f;
    }

    protected override void Advance(ApartmentSceneTraveller player, Chapter2Progress story) =>
        story.AdvanceFinalStep(StoryStep.ReturnTo403AtNight, StoryStep.FollowAtticFootsteps);
}
