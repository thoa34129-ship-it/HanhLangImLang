using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

internal sealed class ChapterReplayMenu : MonoBehaviour
{
    private static readonly Color Ink = new Color(.94f, .92f, .86f);
    private static readonly Color Secondary = new Color(.78f, .76f, .69f);
    private static readonly Color Accent = new Color(.81f, .70f, .48f);
    private static readonly string[] Chapters =
    {
        "Đêm đầu tiên", "Mất điện", "Dấu vết cư dân", "Sau bức tường", "Phòng lưu trữ"
    };

    private TMP_FontAsset font;
    private MainMenuActions menu;
    private Chapter1Continue loader;
    private Chapter1SaveData latest;
    private Chapter1SaveData automatic;
    private Dictionary<int, Chapter1SaveData> manualSaves;
    private Dictionary<ChapterReplayHistory.Point, Chapter1SaveData> checkpoints;
    private RectTransform panel;
    private RectTransform list;
    private readonly TextMeshProUGUI[] chapterLabels = new TextMeshProUGUI[5];
    private GameObject previousSelection;
    private bool closing;

    internal static bool Open(MainMenuActions menu, Chapter1Continue loader, TMP_FontAsset font)
    {
        if (FindObjectOfType<ChapterReplayMenu>() != null) return true;
        Chapter1Checkpoint.TryRead(out var automatic);
        var manualSaves = ChapterManualSaves.ReadAll();
        var latest = manualSaves.Values.Append(automatic).Where(data => data != null)
            .OrderByDescending(ChapterManualSaves.SavedAt).FirstOrDefault();
        if (latest == null) return false;
        var screen = new GameObject("Chapter Replay Menu").AddComponent<ChapterReplayMenu>();
        screen.font = font;
        screen.menu = menu;
        screen.loader = loader;
        screen.latest = latest;
        screen.automatic = automatic;
        screen.manualSaves = manualSaves;
        screen.checkpoints = ChapterReplayHistory.ReadAll();
        screen.Build();
        return true;
    }

    private void Build()
    {
        previousSelection = EventSystem.current?.currentSelectedGameObject;
        var canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 900;
        var scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1280, 800);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        gameObject.AddComponent<GraphicRaycaster>();

        var backdrop = new GameObject("Backdrop", typeof(RectTransform), typeof(Image));
        var background = (RectTransform)backdrop.transform;
        background.SetParent(transform, false);
        background.anchorMin = Vector2.zero;
        background.anchorMax = Vector2.one;
        background.offsetMin = background.offsetMax = Vector2.zero;
        backdrop.GetComponent<Image>().color = new Color(0, 0, 0, .55f);

        panel = Box(background, "Progress", 0, 0, 1032, 680);
        panel.anchorMin = panel.anchorMax = new Vector2(.5f, .5f);
        panel.pivot = new Vector2(.5f, .5f);
        panel.anchoredPosition = Vector2.zero;
        panel.gameObject.AddComponent<Image>().color = new Color(.018f, .016f, .013f, .78f);

        Label(panel, "Tiến trình", 32, 19, 968, 59, 44, Ink);
        int current = ChapterReplayHistory.ChapterOf(latest);
        var resume = SaveRow(panel, $"Tiếp tục  ·  Chương {current}  ·  {ChapterManualSaves.DisplayName(latest)}",
            latest, 32, 88, 968, 46);
        Rule(150);
        for (int i = 0; i < Chapters.Length; i++)
        {
            int chapter = i + 1;
            var selected = Button(panel, $"Chương {chapter}  ·  {Chapters[i]}", 32, 169 + i * 54, 280, 46,
                () => ShowChapter(chapter));
            chapterLabels[i] = selected.GetComponentInChildren<TextMeshProUGUI>();
        }
        ShowChapter(current);
        Rule(601);
        Button(panel, "Quay lại  [Esc]", 32, 616, 210, 44, Back);
        Label(panel, "Lượt chơi chính được giữ khi chơi lại.", 332, 616, 668, 44, 23, Secondary);
        EventSystem.current?.SetSelectedGameObject(resume.gameObject);
    }

    private void ShowChapter(int chapter)
    {
        if (list != null)
        {
            list.gameObject.SetActive(false);
            Destroy(list.gameObject);
        }

        list = Box(panel, "Chapter checkpoints", 332, 165, 668, 430);
        for (int i = 0; i < chapterLabels.Length; i++)
            chapterLabels[i].color = i + 1 == chapter ? Accent : Ink;

        Label(list, Chapters[chapter - 1], 0, 0, 440, 42, 31, Accent);
        const float viewportHeight = 375;
        var viewport = Box(list, "Chapter progress viewport", 0, 49, 668, viewportHeight);
        viewport.gameObject.AddComponent<RectMask2D>();
        viewport.gameObject.AddComponent<Image>().color = Color.clear;
        var rows = Box(viewport, "Replay rows", 0, 0, 662, viewportHeight);
        var scroll = viewport.gameObject.AddComponent<ScrollRect>();
        scroll.viewport = viewport;
        scroll.content = rows;
        scroll.horizontal = false;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 35;
        float row = 0;
        if (manualSaves.TryGetValue(chapter, out var manual))
        {
            SaveRow(rows, ChapterManualSaves.DisplayName(manual), manual, 0, row, 662, 39);
            row += 43;
        }

        if (automatic != null && ChapterReplayHistory.ChapterOf(automatic) == chapter)
        {
            SaveRow(rows, $"Tiếp tục · {ChapterManualSaves.DisplayName(automatic)}", automatic, 0, row, 662, 39);
            row += 43;
        }

        if (chapter == 1)
        {
            Button(rows, "Từ đầu ở thị trấn", 0, row, 662, 44, () =>
            {
                if (closing) return;
                closing = true;
                menu.PlayChapterOneReplay();
                Destroy(gameObject);
            });
            row += 48;
        }

        foreach (var point in ChapterReplayHistory.Points.Where(point => point.Chapter == chapter))
        {
            if (!checkpoints.TryGetValue(point, out var data)) continue;
            Button(rows, point.Label, 0, row, 662, 36, () => Play(data, true));
            row += 40;
        }

        if (row == 0)
            Label(rows, "Chưa có tiến trình ở chương này.", 0, row, 662, 51, 24, Secondary);
        rows.sizeDelta = new Vector2(662, Mathf.Max(viewportHeight, row));
        if (row > viewportHeight)
            RightLabel(list, "Cuộn để xem thêm", 440, 0, 212, 42);
    }

    private void Play(Chapter1SaveData data, bool replay)
    {
        if (closing || !loader.StartFrom(data, replay)) return;
        closing = true;
        Destroy(gameObject);
    }

    private void Update()
    {
        if (Input.GetKeyDown(KeyCode.Escape)) Back();
    }

    private void Back()
    {
        if (closing) return;
        closing = true;
        menu.ShowMenu();
        if (previousSelection != null && previousSelection.activeInHierarchy)
            EventSystem.current?.SetSelectedGameObject(previousSelection);
        Destroy(gameObject);
    }

    private void Rule(float y)
    {
        var rule = Box(panel, "Divider", 32, y, 968, 1).gameObject.AddComponent<Image>();
        rule.color = new Color(Accent.r, Accent.g, Accent.b, .30f);
        rule.raycastTarget = false;
    }

    private Button Button(Transform parent, string value, float x, float y, float width, float height, Action click)
    {
        var node = Box(parent, value, x, y, width, height);
        var image = node.gameObject.AddComponent<Image>();
        var button = node.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        var colors = button.colors;
        colors.normalColor = new Color(.10f, .08f, .05f, .62f);
        colors.highlightedColor = colors.selectedColor = new Color(.28f, .235f, .153f, .82f);
        colors.pressedColor = new Color(.25f, .18f, .10f, .88f);
        button.colors = colors;
        Label(node, value, 14, 0, width - 28, height, 25, Ink);
        button.onClick.AddListener(() => click());
        return button;
    }

    private Button SaveRow(Transform parent, string title, Chapter1SaveData data,
        float x, float y, float width, float height)
    {
        var button = Button(parent, title, x, y, width, height, () => Play(data, false));
        string time = ChapterManualSaves.DisplayTime(data);
        if (time.Length > 0)
        {
            var name = button.GetComponentInChildren<TextMeshProUGUI>();
            name.rectTransform.sizeDelta = new Vector2(width - 260, height);
            RightLabel(button.transform, time, width - 246, 0, 232, height);
        }
        return button;
    }

    private void RightLabel(Transform parent, string value, float x, float y, float width, float height)
    {
        var date = Label(parent, value, x, y, width, height, 21, Secondary);
        date.alignment = TextAlignmentOptions.MidlineRight;
    }

    private TextMeshProUGUI Label(Transform parent, string value, float x, float y, float width, float height,
        int size, Color color)
    {
        var text = Box(parent, "Text", x, y, width, height).gameObject.AddComponent<TextMeshProUGUI>();
        if (font != null) text.font = font;
        text.richText = false;
        text.text = value;
        text.color = color;
        text.fontSizeMin = 18;
        text.fontSizeMax = size;
        text.enableAutoSizing = true;
        text.fontSize = size;
        text.enableWordWrapping = false;
        text.overflowMode = TextOverflowModes.Ellipsis;
        text.alignment = TextAlignmentOptions.MidlineLeft;
        text.raycastTarget = false;
        return text;
    }

    private static RectTransform Box(Transform parent, string name, float x, float y, float width, float height)
    {
        var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1);
        rect.anchoredPosition = new Vector2(x, -y);
        rect.sizeDelta = new Vector2(width, height);
        return rect;
    }
}
