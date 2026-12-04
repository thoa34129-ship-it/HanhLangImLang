using UnityEngine;

// Attach to the filing cabinet ROOT. Does not unlock progress or inspect files.
// It translates the visible archive label after the notebook gives a reason to search.
public class Chapter2ArchiveHint : MonoBehaviour
{
    public Transform labelTarget;
    [Min(0.5f)] public float hintDistance = 4f;
    [TextArea(2, 5)]
    public string hintText =
        "Tủ này ghi “Hồ sơ cư dân cũ”. Thử tìm hồ sơ phòng 406 xem.";
    private bool shown;
    private float nextCheck;

    private void Update()
    {
        if (shown || Time.unscaledTime < nextCheck) return;
        nextCheck = Time.unscaledTime + 0.25f;
        var p = Chapter2Progress.Instance;
        if (p == null || p.Step != Chapter2Progress.StoryStep.FindResidentRecords ||
            !p.HasReadGalinaLedger || p.HasReadResidentRecord406 ||
            labelTarget == null || PauseMenuController.InputBlocked || Time.timeScale <= 0f ||
            Chapter2LedgerReader.AnyReading || Chapter2ResidentRecordReader.Active != null ||
            NPCDialogue.AnyDialogueActive || Chapter1Continue.IsLoading) return;

        var player = ApartmentSceneTraveller.Instance;
        if (player == null || player.IsTravelling) return;
        var movement = player.GetComponent<PlayerMovement>();
        var camera = player.PlayerCamera;
        var guidance = OpeningGuidance.Instance;
        if (movement == null || !movement.enabled || camera == null || guidance == null ||
            Cursor.lockState != CursorLockMode.Locked || guidance.BlocksWorldInteraction) return;

        Vector3 direction = labelTarget.position - camera.transform.position;
        float distance = direction.magnitude;
        if (distance < 0.01f || distance > hintDistance) return;
        Vector3 screen = camera.WorldToViewportPoint(labelTarget.position);
        if (screen.z <= 0f || screen.x < 0.15f || screen.x > 0.85f ||
            screen.y < 0.1f || screen.y > 0.9f) return;
        foreach (var hit in Physics.RaycastAll(camera.transform.position, direction.normalized,
            distance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            Transform t = hit.collider.transform;
            if (t.IsChildOf(transform) || t.IsChildOf(player.transform)) continue;
            return;
        }
        if (guidance.TryShowThought(hintText, 5f)) shown = true;
    }
}
