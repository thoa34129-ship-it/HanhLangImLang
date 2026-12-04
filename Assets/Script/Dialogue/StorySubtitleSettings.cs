using TMPro;
using UnityEngine;

[RequireComponent(typeof(OpeningGuidance))]
public sealed class StorySubtitleSettings : MonoBehaviour
{
    private OpeningGuidance guidance;
    private float cueSize;
    private float speakerSize;
    private float hintSize;
    private RectTransform panelRect;
    private string measuredText;
    private float measuredWidth;

    private void Awake()
    {
        guidance = GetComponent<OpeningGuidance>();
        if (guidance.cueText != null) cueSize = guidance.cueText.fontSize;
        if (guidance.speakerText != null) speakerSize = guidance.speakerText.fontSize;
        if (guidance.continueHint != null) hintSize = guidance.continueHint.fontSize;
    }

    private void OnEnable()
    {
        GameSettings.SubtitleSizeChanged += Refresh;
        Refresh();
    }

    private void OnDisable() => GameSettings.SubtitleSizeChanged -= Refresh;

    private void Refresh()
    {
        if (guidance.dialoguePanel == null || guidance.cueText == null ||
            guidance.speakerText == null || guidance.continueHint == null ||
            !(guidance.dialoguePanel.transform is RectTransform panel))
            return;

        bool large = GameSettings.LargeSubtitles;
        panelRect = panel;
        measuredText = null;
        var cue = guidance.cueText.rectTransform;
        var speaker = guidance.speakerText.rectTransform;
        var hint = guidance.continueHint.rectTransform;
        if (cue.parent != panel || (speaker.parent != cue && speaker.parent != panel) || hint.parent != panel)
            return;

        panel.anchorMin = new Vector2(.18f, 0f);
        panel.anchorMax = new Vector2(.82f, 0f);
        panel.pivot = new Vector2(.5f, 0f);
        panel.sizeDelta = new Vector2(0, large ? 285 : 229);
        panel.anchoredPosition = new Vector2(0, 20);

        cue.anchorMin = Vector2.zero;
        cue.anchorMax = Vector2.one;
        cue.offsetMin = new Vector2(24, 49);
        cue.offsetMax = new Vector2(-24, -61);

        speaker.anchorMin = new Vector2(0, 1);
        speaker.anchorMax = Vector2.one;
        speaker.pivot = new Vector2(.5f, 0);
        speaker.offsetMin = speaker.parent == cue ? new Vector2(0, 5) : new Vector2(24, -51);
        speaker.offsetMax = speaker.parent == cue ? new Vector2(0, 43) : new Vector2(-24, -13);

        hint.anchorMin = Vector2.zero;
        hint.anchorMax = Vector2.right;
        hint.pivot = new Vector2(.5f, 0);
        hint.offsetMin = new Vector2(24, 7);
        hint.offsetMax = new Vector2(-24, 43);
        guidance.continueHint.alignment = TextAlignmentOptions.MidlineRight;
        guidance.cueText.alignment = TextAlignmentOptions.TopLeft;
        guidance.speakerText.alignment = TextAlignmentOptions.MidlineLeft;
        guidance.cueText.margin = Vector4.zero;
        guidance.speakerText.margin = Vector4.zero;
        guidance.continueHint.margin = Vector4.zero;

        SetFont(guidance.cueText, Mathf.Clamp(cueSize, 23, 34), large);
        SetFont(guidance.speakerText, Mathf.Clamp(speakerSize, 20, 28), large);
        SetFont(guidance.continueHint, Mathf.Clamp(hintSize, 18, 23), large);
        guidance.cueText.overflowMode = TextOverflowModes.Overflow;
    }

    private void LateUpdate()
    {
        var cue = guidance.cueText;
        if (panelRect == null || cue == null || !cue.isActiveAndEnabled) return;

        float width = cue.rectTransform.rect.width;
        if (measuredText == cue.text && Mathf.Approximately(measuredWidth, width)) return;

        measuredText = cue.text;
        measuredWidth = width;
        float minimum = GameSettings.LargeSubtitles ? 285 : 229;
        float preferred = cue.GetPreferredValues(cue.text, width, 0).y;
        panelRect.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, Mathf.Max(minimum, preferred + 116));
    }

    private static void SetFont(TMP_Text text, float size, bool large)
    {
        text.enableAutoSizing = false;
        text.fontSize = size * (large ? 1.20f : 1f);
    }
}
