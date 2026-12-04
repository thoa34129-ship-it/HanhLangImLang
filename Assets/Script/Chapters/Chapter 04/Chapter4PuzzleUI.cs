using UnityEngine;

internal sealed class Chapter4PuzzleUI
{
    private readonly Font font;
    private GUIStyle label;
    private Matrix4x4 previousMatrix;
    private Color previousColor;

    internal float Width { get; private set; }
    internal float Height { get; private set; }

    internal Chapter4PuzzleUI(Font font) => this.font = font;

    internal void Begin()
    {
        previousMatrix = GUI.matrix;
        previousColor = GUI.color;
        float scale = Mathf.Min(Screen.width / 960f, Screen.height / 720f);
        Width = Screen.width / scale;
        Height = Screen.height / scale;
        GUI.matrix = previousMatrix * Matrix4x4.Scale(new Vector3(scale, scale, 1f));
        GUI.color = Color.white;
        if (label == null)
            label = new GUIStyle(GUI.skin.label)
            {
                font = font,
                padding = new RectOffset(),
                clipping = TextClipping.Clip,
                alignment = TextAnchor.MiddleCenter,
                wordWrap = true
            };
    }

    internal void End()
    {
        GUI.color = previousColor;
        GUI.matrix = previousMatrix;
    }

    internal void Backdrop(Rect rect)
    {
        GUI.color = new Color(0f, 0f, 0f, .83f);
        GUI.DrawTexture(rect, Texture2D.whiteTexture);
        GUI.color = Color.white;
    }

    internal void Text(Rect rect, string value, int size, bool bold = false)
    {
        label.fontSize = size;
        label.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
        label.normal.textColor = Color.white;
        GUI.Label(rect, value, label);
    }
}
