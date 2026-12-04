using UnityEngine;

public sealed class Chapter4PassagePlan : MonoBehaviour
{
    [SerializeField] private BoxCollider passageBounds;
    [SerializeField] private Texture2D originalPlan;
    [SerializeField] private Texture2D serviceDetail;
    [SerializeField] private Font interfaceFont;
    private bool visible;
    private Chapter4PuzzleUI ui;

    private bool CanRead()
    {
        var player = ApartmentSceneTraveller.Instance;
        var story = Chapter2Progress.Instance;
        return player != null && !player.IsTravelling && passageBounds != null &&
            passageBounds.bounds.Contains(player.BodyCenter) &&
            story?.CanUseTechnicalPassage == true &&
            story.Inventory?.IsOriginalPlanInHand == true &&
            !PauseMenuController.InputBlocked && !Chapter2Inventory.IsOpen &&
            !NPCDialogue.AnyDialogueActive && Cursor.lockState == CursorLockMode.Locked;
    }

    private void Update()
    {
        if (!CanRead())
        {
            SetVisible(false);
            return;
        }
        if (Input.GetKeyDown(KeyCode.Z)) SetVisible(!visible);
    }

    private void OnDisable() => SetVisible(false);

    private void SetVisible(bool show)
    {
        if (visible == show) return;
        visible = show;
        Chapter1Objectives.Instance?.SetEvidenceOverlay(this, show);
    }

    private void OnGUI()
    {
        if (!CanRead() || originalPlan == null || serviceDetail == null) return;
        ui ??= new Chapter4PuzzleUI(interfaceFont);
        ui.Begin();
        if (visible) DrawPlan();
        else DrawHeldPrompt();
        ui.End();
    }

    private void DrawHeldPrompt()
    {
        var panel = new Rect((ui.Width - 510) * .5f, ui.Height - 66, 510, 42);
        ui.Backdrop(panel);
        ui.Text(new Rect(panel.x + 12, panel.y, panel.width - 24, panel.height),
            "[Z] Xem chi tiết ống sưởi    [G] Cất bản vẽ", 19);
    }

    private void DrawPlan()
    {
        const float padding = 18f;
        const float gap = 20f;
        const float footerHeight = 66f;
        var source = new Rect(0, .21f, 1, .79f);
        float width = Mathf.Min(ui.Width * .88f, 1150);
        float imageWidth = width - padding * 2 - gap;
        float leftWidth = imageWidth * .56f;
        float rightWidth = imageWidth - leftWidth;
        float imageHeight = Mathf.Min(ui.Height * .67f, Mathf.Max(
            leftWidth * originalPlan.height / originalPlan.width,
            rightWidth * serviceDetail.height * source.height / serviceDetail.width));
        float height = imageHeight + padding * 2 + footerHeight;
        var panel = new Rect((ui.Width - width) * .5f, (ui.Height - height) * .5f, width, height);
        ui.Backdrop(panel);

        var original = new Rect(panel.x + padding, panel.y + padding, leftWidth, imageHeight);
        var detail = new Rect(original.xMax + gap, original.y, rightWidth, imageHeight);
        GUI.DrawTexture(original, originalPlan, ScaleMode.ScaleToFit);

        // The old scan's footer refers to removed plates. The current instructions are below the diagrams.
        DrawDetail(detail, source);
        var footer = new Rect(panel.x + padding, original.yMax + 5, panel.width - padding * 2, 31);
        ui.Text(footer, "Tìm nhánh sau phòng 403. Đọc bốn số sơn trên ống từ trên xuống.", 19);
        footer.y += 30;
        ui.Text(footer, "[Z] Gấp bản vẽ    [G] Cất bản vẽ", 18);
    }

    private void DrawDetail(Rect area, Rect source)
    {
        float aspect = serviceDetail.width * source.width / (serviceDetail.height * source.height);
        float width = Mathf.Min(area.width, area.height * aspect);
        float height = width / aspect;
        var target = new Rect(area.center.x - width * .5f, area.center.y - height * .5f, width, height);
        GUI.DrawTextureWithTexCoords(target, serviceDetail, source, false);
    }
}
