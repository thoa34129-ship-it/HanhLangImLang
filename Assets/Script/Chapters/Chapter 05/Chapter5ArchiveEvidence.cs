using UnityEngine;

public sealed class Chapter5ArchiveEvidence : ChapterStoryReader
{
    [SerializeField] private Chapter2Progress.ArchiveEvidence evidence;

    protected override bool IsAvailable(Chapter2Progress story) => story.ArchiveIsOpen &&
        (evidence != Chapter2Progress.ArchiveEvidence.LocFile || story.CanRead403File ||
            story.Opened403Archive && story.HasArchiveEvidence(evidence));

    protected override void Advance(ApartmentSceneTraveller player, Chapter2Progress story) =>
        story.RecordArchiveEvidence(evidence);
}
