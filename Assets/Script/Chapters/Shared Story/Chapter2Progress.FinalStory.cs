using System;
using UnityEngine;

public partial class Chapter2Progress
{
    [Flags]
    internal enum ArchiveEvidence
    {
        None = 0,
        ResidentDossiers = 1,
        GenerationsLedgers = 2,
        NumberedKeys = 4,
        Photos = 8,
        PipePlan = 16,
        LocFile = 32,
        Complete = ResidentDossiers | GenerationsLedgers | NumberedKeys | Photos | PipePlan | LocFile
    }

    internal enum StoryEnding { None, Escape, LocalPolice, LocHelps, Dawn }

    internal ArchiveEvidence ArchiveCollected { get; private set; }
    internal StoryEnding Ending { get; private set; }
    internal bool LocConfessed { get; private set; }
    internal bool CopiedArchive { get; private set; }
    internal bool Opened403Archive { get; private set; }
    internal bool CanRead403File => Opened403Archive && HasArchiveEvidence(ArchiveEvidence.Photos);
    internal bool ArchiveIsOpen => Step == StoryStep.ExploreSecretArchive;
    internal bool FinalBlackout => Step is StoryStep.FollowAtticFootsteps or StoryStep.ExploreSecretArchive
        || Step == StoryStep.FinishedStory && Ending != StoryEnding.Dawn;
    internal bool CanUseTechnicalPassage => IsAfterBlueprint(Step) && Step != StoryStep.FinishedStory;

    internal bool HasEvidenceForLoc =>
        (ArchiveCollected & (ArchiveEvidence.LocFile | ArchiveEvidence.GenerationsLedgers | ArchiveEvidence.ResidentDossiers)) ==
        (ArchiveEvidence.LocFile | ArchiveEvidence.GenerationsLedgers | ArchiveEvidence.ResidentDossiers);

    internal bool HasAllArchiveEvidence => ArchiveCollected == ArchiveEvidence.Complete;
    internal bool HasArchiveEvidence(ArchiveEvidence item) => (ArchiveCollected & item) == item;

    internal static bool IsAfterBlueprint(StoryStep step) =>
        step is StoryStep.Chapter3Complete or StoryStep.InspectTechnicalSightPort or
            StoryStep.ReadSurveillanceLedger or StoryStep.ReturnTo403AtNight or
            StoryStep.FollowAtticFootsteps or StoryStep.ExploreSecretArchive or StoryStep.FinishedStory;

    internal void EnterTechnicalPassage()
    {
        if (Step == StoryStep.Chapter3Complete) SetFinalStep(StoryStep.InspectTechnicalSightPort);
    }

    internal void Recognize403ThroughSightPort()
    {
        if (Step == StoryStep.InspectTechnicalSightPort) SetFinalStep(StoryStep.ReadSurveillanceLedger);
    }

    internal bool AdvanceFinalStep(StoryStep previous, StoryStep next)
    {
        if (Step != previous) return false;
        SetFinalStep(next);
        return true;
    }

    internal void Set403ArchiveDrawer(bool opened)
    {
        if (!ArchiveIsOpen || Opened403Archive == opened) return;
        Opened403Archive = opened;
        RefreshObjective();
    }

    internal void RecordArchiveEvidence(ArchiveEvidence item)
    {
        if (!ArchiveIsOpen || item == ArchiveEvidence.LocFile && !CanRead403File && !HasArchiveEvidence(item)) return;
        ArchiveCollected |= item;
        RefreshObjective();
    }

    internal void ConfirmLocConfession()
    {
        if (!ArchiveIsOpen || !HasEvidenceForLoc) return;
        LocConfessed = true;
        RefreshObjective();
    }

    internal void CopyArchive()
    {
        if (!ArchiveIsOpen || !HasAllArchiveEvidence) return;
        CopiedArchive = true;
        RefreshObjective();
    }

    internal bool CanReportToLocalPolice =>
        (Step is StoryStep.FollowAtticFootsteps or StoryStep.ExploreSecretArchive) &&
        !HasEvidenceForLoc && !CopiedArchive && !LocConfessed;

    internal StoryEnding ExitEnding =>
        CopiedArchive ? StoryEnding.Dawn : LocConfessed ? StoryEnding.LocHelps : StoryEnding.Escape;

    internal bool FinishStory(StoryEnding ending)
    {
        if (ending == StoryEnding.LocalPolice ? !CanReportToLocalPolice :
            !FinalBlackout || ending == StoryEnding.None || ending != ExitEnding)
            return false;
        if (Step == StoryStep.FinishedStory) return false;
        Ending = ending;
        SetFinalStep(StoryStep.FinishedStory);
        return true;
    }

    private void SetFinalStep(StoryStep next)
    {
        Step = next;
        RefreshObjective();
    }

    private string ArchiveObjective()
    {
        if (CopiedArchive) return "Rời chung cư qua cửa sảnh khi trời hửng sáng.";
        if (LocConfessed) return "Mang hồ sơ rời chung cư qua cửa sảnh.";
        if (HasAllArchiveEvidence) return "Quay lại bàn. Dùng điện thoại sao chép hồ sơ.";
        if (HasEvidenceForLoc) return "Tìm thêm bằng chứng hoặc đem hồ sơ 403 xuống quầy hỏi chú Lộc.";
        if (!HasArchiveEvidence(ArchiveEvidence.Photos))
            return "Kiểm tra bảng chìa khóa và tấm ảnh trên bàn.";
        if (!HasArchiveEvidence(ArchiveEvidence.LocFile))
            return "Đối chiếu mã sau ảnh với tủ thẻ. Tìm hồ sơ 403.";
        return "Kiểm tra các vật chứng còn lại trong phòng lưu trữ.";
    }

    private void SaveFinalStory(Chapter2SaveData data)
    {
        data.archiveEvidence = (int)ArchiveCollected;
        data.opened403Archive = Opened403Archive;
        data.locConfessed = LocConfessed;
        data.copiedArchive = CopiedArchive;
        data.ending = (int)Ending;
    }

    private void LoadFinalStory(Chapter2SaveData data)
    {
        ArchiveCollected = (ArchiveEvidence)data.archiveEvidence;
        Opened403Archive = data.opened403Archive;
        LocConfessed = data.locConfessed;
        CopiedArchive = data.copiedArchive;
        Ending = (StoryEnding)data.ending;
    }

    internal static bool ValidateFinalStory(StoryStep step, Chapter2SaveData data)
    {
        var evidence = (ArchiveEvidence)data.archiveEvidence;
        if ((evidence & ~ArchiveEvidence.Complete) != 0 ||
            !Enum.IsDefined(typeof(StoryEnding), data.ending))
            return false;
        if (step is not (StoryStep.ExploreSecretArchive or StoryStep.FinishedStory))
            return evidence == ArchiveEvidence.None && !data.opened403Archive && !data.locConfessed && !data.copiedArchive && data.ending == 0;

        const ArchiveEvidence locRequired =
            ArchiveEvidence.LocFile | ArchiveEvidence.GenerationsLedgers | ArchiveEvidence.ResidentDossiers;
        if (data.locConfessed && (evidence & locRequired) != locRequired ||
            data.copiedArchive && evidence != ArchiveEvidence.Complete)
            return false;
        if (step == StoryStep.ExploreSecretArchive) return data.ending == 0;
        return (StoryEnding)data.ending switch
        {
            StoryEnding.Escape => !data.locConfessed && !data.copiedArchive,
            StoryEnding.LocalPolice => !data.locConfessed && !data.copiedArchive && (evidence & locRequired) != locRequired,
            StoryEnding.LocHelps => data.locConfessed && !data.copiedArchive,
            StoryEnding.Dawn => data.copiedArchive,
            _ => false
        };
    }
}
