using UnityEngine;
using StoryStep = Chapter2Progress.StoryStep;

// Một component trong mỗi scene chính. Điểm này là vị trí bàn chân Player.
[DisallowMultipleComponent]
public class Chapter2CheckpointScene : MonoBehaviour
{
    public Transform resumePoint;
    [SerializeField] private Transform floor4Hallway;
    [SerializeField] private Transform technicalEntrance;
    [SerializeField] private Transform technicalPassage;
    [SerializeField] private Transform archiveEntrance;

    internal Transform GetStoryPoint(StoryStep step, Chapter2SaveData data)
    {
        return step switch
        {
            StoryStep.InvestigateApartment405 or StoryStep.InvestigateApartment408 or
                StoryStep.FindViktorArchive or StoryStep.CompareResidentPlan => floor4Hallway,
            StoryStep.Chapter3Complete => technicalEntrance,
            StoryStep.InspectTechnicalSightPort or StoryStep.ReadSurveillanceLedger => technicalPassage,
            StoryStep.ExploreSecretArchive when data.locConfessed || data.copiedArchive => floor4Hallway,
            StoryStep.ExploreSecretArchive => archiveEntrance,
            _ => null
        };
    }

    private void OnDrawGizmosSelected()
    {
        if (resumePoint == null) return;
        Gizmos.color = Color.green;
        Gizmos.DrawWireSphere(resumePoint.position + Vector3.up * 0.9f, 0.3f);
        Gizmos.DrawRay(resumePoint.position + Vector3.up, resumePoint.forward);
    }
}
