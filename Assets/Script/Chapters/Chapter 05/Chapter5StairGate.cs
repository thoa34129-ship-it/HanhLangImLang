using System.Collections;
using UnityEngine;
using StoryStep = Chapter2Progress.StoryStep;

public sealed class Chapter5StairGate : ChapterStoryInteraction
{
    [SerializeField] private Transform stairGate;
    private Vector3 closedPosition;
    private Quaternion closedRotation;
    private Vector3 hinge;
    private bool gateOpen;

    protected override void Awake()
    {
        base.Awake();
        if (stairGate == null) return;
        closedPosition = stairGate.position;
        closedRotation = stairGate.rotation;
        hinge = stairGate.TransformPoint(Vector3.right * .36f);
    }

    private void Update()
    {
        if (stairGate == null || IsBusy || Chapter1Continue.IsLoading) return;
        var story = Chapter2Progress.Instance;
        bool open = story != null && (story.ArchiveIsOpen ||
            story.Step == StoryStep.FinishedStory &&
            story.ArchiveCollected != Chapter2Progress.ArchiveEvidence.None);
        if (open == gateOpen) return;
        SetAngle(open ? 100f : 0f);
        gateOpen = open;
    }

    protected override bool IsAvailable(Chapter2Progress story) =>
        story.Step == StoryStep.FollowAtticFootsteps && stairGate != null;

    protected override IEnumerator Present(ApartmentSceneTraveller player, Chapter2Progress story,
        System.Action<bool> complete)
    {
        float elapsed = 0f;
        while (elapsed < .68f)
        {
            elapsed += PauseClock.DeltaTime;
            SetAngle(Mathf.SmoothStep(0f, 100f, Mathf.Clamp01(elapsed / .68f)));
            yield return null;
        }
        SetAngle(100f);
        gateOpen = true;
        complete(true);
    }

    private void SetAngle(float angle)
    {
        var delta = Quaternion.AngleAxis(angle, Vector3.up);
        stairGate.SetPositionAndRotation(hinge + delta * (closedPosition - hinge), delta * closedRotation);
    }

    protected override void RestorePresentation()
    {
        if (stairGate != null) SetAngle(gateOpen ? 100f : 0f);
    }

    protected override void Advance(ApartmentSceneTraveller player, Chapter2Progress story) =>
        story.AdvanceFinalStep(StoryStep.FollowAtticFootsteps, StoryStep.ExploreSecretArchive);
}
