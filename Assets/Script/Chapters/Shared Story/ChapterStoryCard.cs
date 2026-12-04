using UnityEngine;

internal sealed class ChapterStoryCard
{
    private GUIStyle headingStyle;
    private GUIStyle bodyStyle;

    public void Draw(string title, string text, string prompt, bool dark)
    {
        if (headingStyle == null)
        {
            headingStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, wordWrap = true };
            bodyStyle = new GUIStyle(headingStyle);
            headingStyle.normal.textColor = new Color(.89f, .78f, .54f);
            bodyStyle.normal.textColor = new Color(.92f, .90f, .84f);
        }

        float w = Screen.width, h = Screen.height;
        headingStyle.fontSize = Mathf.Clamp(Mathf.RoundToInt(h * .043f), 17, 49);
        bodyStyle.fontSize = Mathf.Clamp(Mathf.RoundToInt(h * .022f), 12, 27);

        var old = GUI.color;
        GUI.color = new Color(.018f, .016f, .012f, dark ? 1f : .89f);
        GUI.DrawTexture(dark ? new Rect(0, 0, w, h) :
            new Rect(w * .14f, h * .34f, w * .72f, h * .29f), Texture2D.whiteTexture);
        GUI.color = Color.white;
        GUI.Label(new Rect(w * .13f, h * .36f, w * .74f, h * .1f), title, headingStyle);
        GUI.Label(new Rect(w * .20f, h * .46f, w * .60f, h * .126f), text, bodyStyle);
        if (dark) GUI.Label(new Rect(w * .17f, h * .70f, w * .66f, h * .075f), prompt, bodyStyle);
        GUI.color = old;
    }
}
