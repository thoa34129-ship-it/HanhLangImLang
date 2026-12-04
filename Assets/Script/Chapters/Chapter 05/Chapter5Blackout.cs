using System.Collections;
using UnityEngine;
using StoryStep = Chapter2Progress.StoryStep;

[DefaultExecutionOrder(949)]
[DisallowMultipleComponent]
public sealed class Chapter5Blackout : MonoBehaviour
{
    [SerializeField] private AudioSource[] footstepPath;
    [SerializeField] private AudioClip footstep;
    [SerializeField] private AudioClip powerCut;
    [SerializeField] private AudioSource blackoutSource;
    [SerializeField] private bool isFourthFloor;

    private StoryStep? observedStep;
    private Coroutine chase;
    private Light[] sceneLights;

    private void LateUpdate()
    {
        var story = Chapter2Progress.Instance;
        if (story == null || Chapter1Continue.IsLoading) return;

        var step = story.Step;
        if (observedStep != step)
        {
            if (step == StoryStep.FollowAtticFootsteps && isFourthFloor)
            {
                if (observedStep == StoryStep.ReturnTo403AtNight && blackoutSource != null && powerCut != null)
                    blackoutSource.PlayOneShot(powerCut, .55f);
                SetClock(23.5f);
                if (chase == null && footstepPath != null && footstepPath.Length > 0 && footstep != null)
                    chase = StartCoroutine(PlayFootsteps());
            }

            if (step == StoryStep.FinishedStory && footstepPath != null)
                foreach (var source in footstepPath)
                    if (source != null) source.Stop();

            observedStep = step;
        }

        if (!story.FinalBlackout) return;
        if (sceneLights == null)
            sceneLights = System.Array.FindAll(FindObjectsOfType<Light>(true),
                light => light.gameObject.scene == gameObject.scene);
        foreach (var light in sceneLights)
            if (light != null && light.enabled) light.enabled = false;
    }

    private void SetClock(float hour)
    {
        var clock = FindObjectOfType<DayNightCycle>(true);
        if (clock == null) return;
        clock.useComputerClock = false;
        clock.runClock = false;
        clock.hour = hour;
    }

    private IEnumerator PlayFootsteps()
    {
        yield return PauseClock.WaitRealtime(.55f);
        foreach (var source in footstepPath)
        {
            if (Chapter2Progress.Instance?.Step != StoryStep.FollowAtticFootsteps) break;
            if (source != null)
                for (int i = 0; i < 3; i++)
                {
                    source.pitch = .76f + i * .11f;
                    source.PlayOneShot(footstep, .82f);
                    yield return PauseClock.WaitRealtime(.24f);
                }
            yield return PauseClock.WaitRealtime(.42f);
        }
        chase = null;
    }
}
