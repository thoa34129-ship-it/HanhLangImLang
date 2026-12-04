using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public sealed class GameSettingsPanel : MonoBehaviour
{
    [SerializeField] private Font regularFont;
    [SerializeField] private Font headingFont;
    [SerializeField] private Texture2D wallTexture;
    [SerializeField] private Texture2D brightnessSample;
    [SerializeField] private AudioClip effectsPreview;

    private static GameSettingsPanel active;
    internal static bool IsOpen => active != null;

    private static readonly Color Ink = new Color(.94f, .92f, .86f);
    private static readonly Color Secondary = new Color(.78f, .76f, .69f);
    private static readonly Color Accent = new Color(.81f, .70f, .48f);
    private static readonly Color Border = new Color(.63f, .53f, .37f, .43f);
    private static readonly Color Item = new Color(.075f, .068f, .055f, .64f);
    private static readonly Color Hover = new Color(.28f, .235f, .153f, .82f);
    private static readonly Color Selected = new Color(.24f, .195f, .124f, .68f);
    private static readonly string[] Tabs = { "Âm thanh", "Hiển thị", "Điều khiển", "Phụ đề" };

    private Action onClose;
    private GameObject previousSelection;
    private RectTransform frame;
    private RectTransform body;
    private Button[] tabButtons;
    private Image[] tabMarkers;
    private Text[] tabLabels;
    private Text heading;
    private Material previewMaterial;
    private AudioSource preview;
    private Coroutine previewStop;

    private List<Vector2Int> resolutions;
    private int resolutionIndex;
    private bool fullscreen;
    private bool confirming;
    private Vector2Int testedResolution;
    private FullScreenMode testedMode;
    private float confirmUntil;
    private Vector2Int previousResolution;
    private FullScreenMode previousMode;
    private Text confirmationText;

    internal static bool Open(Action closed)
    {
        if (active != null) return true;
        var prefab = Resources.Load<GameSettingsPanel>("UI/GameSettings");
        if (prefab == null)
        {
            Debug.LogError("Settings panel prefab is missing.");
            return false;
        }

        active = Instantiate(prefab);
        active.onClose = closed;
        active.Build();
        return true;
    }

    internal static void Close()
    {
        if (active == null) return;
        var panel = active;
        active = null;
        if (panel.confirming) panel.RevertDisplay();
        PlayerPrefs.Save();
        var prior = panel.previousSelection;
        panel.gameObject.SetActive(false);
        Destroy(panel.gameObject);
        panel.onClose?.Invoke();
        if (prior != null && prior.activeInHierarchy && EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(prior);
    }

    internal static void Back()
    {
        if (active != null && active.confirming) active.RevertDisplay();
        else Close();
    }

    private void Update()
    {
        if (confirming)
        {
            float seconds = confirmUntil - Time.unscaledTime;
            if (seconds <= 0) RevertDisplay();
            else confirmationText.text = "Giữ chế độ hiển thị mới? Tự hoàn tác sau " + Mathf.CeilToInt(seconds) + " giây.";
        }

        if (SceneManager.GetActiveScene().name == "MainMenu" && Input.GetKeyDown(KeyCode.Escape))
            Back();
    }

    private void OnDestroy()
    {
        if (active == this) active = null;
        if (previewMaterial != null) Destroy(previewMaterial);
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

        var overlay = Rect(transform, "Overlay", new Vector2(.5f, .5f), Vector2.zero, Vector2.zero);
        overlay.anchorMin = Vector2.zero;
        overlay.anchorMax = Vector2.one;
        overlay.sizeDelta = Vector2.zero;
        overlay.gameObject.AddComponent<Image>().color = new Color(0, 0, 0, .32f);

        const float width = 1032;
        const float height = 660;
        frame = Rect(overlay, "Settings", new Vector2(.5f, .5f), Vector2.zero, new Vector2(width, height));
        frame.gameObject.AddComponent<Image>().color = new Color(.018f, .016f, .013f, .61f);

        Block(frame, "Section background", 1, 1, 247, height - 2, new Color(.032f, .026f, .018f, .47f));
        if (wallTexture != null)
        {
            var grunge = Top(frame, "Wall texture", 1, 1, 247, height - 2).gameObject.AddComponent<RawImage>();
            grunge.texture = wallTexture;
            grunge.uvRect = new Rect(.25f, 0, .375f, 1f);
            grunge.color = new Color(.40f, .32f, .21f, .29f);
            grunge.raycastTarget = false;
        }

        Block(frame, "Top edge", 0, 0, width, 1, Border);
        Block(frame, "Bottom edge", 0, height - 1, width, 1, Border);
        Block(frame, "Left edge", 0, 0, 1, height, Border);
        Block(frame, "Right edge", width - 1, 0, 1, height, Border);
        Block(frame, "Section divider", 248, 1, 1, height - 2, Border);
        Block(frame, "Title rule", 30, 103, 185, 1, Border);
        Block(frame, "Section rule", 289, 103, 699, 1, Border);

        Label(Top(frame, "Title", 30, 13, 202, 86), "Cài đặt", 53, Ink, true);
        tabButtons = new Button[Tabs.Length];
        tabMarkers = new Image[Tabs.Length];
        tabLabels = new Text[Tabs.Length];
        for (int i = 0; i < Tabs.Length; i++)
        {
            int page = i;
            var tab = Top(frame, Tabs[i], 25, 128 + 53 * i, 198, 43);
            tabButtons[i] = MakeButton(tab, Tabs[i], () => Show(page), TextAnchor.MiddleLeft, displayFont: true);
            tabMarkers[i] = Block(tab, "Active mark", 0, 0, 2, 43, Accent);
            tabLabels[i] = tab.GetComponentInChildren<Text>();
        }

        MakeButton(Top(frame, "Back", 25, 583, 198, 47), "Quay lại  [Esc]", Back);
        heading = Label(Top(frame, "Section title", 289, 13, 693, 86), "", 50, Ink, true);

        preview = gameObject.AddComponent<AudioSource>();
        preview.playOnAwake = false;
        preview.ignoreListenerPause = true;
        preview.volume = .55f;
        GameSettings.Route(preview, GameSettings.Channel.Effects);
        Show(0);
        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(tabButtons[0].gameObject);
    }

    private void Show(int tab)
    {
        if (confirming) return;
        if (body != null)
        {
            body.gameObject.SetActive(false);
            Destroy(body.gameObject);
        }
        body = Top(frame, "Controls", 289, 125, 699, 501);
        heading.text = Tabs[tab];
        for (int i = 0; i < tabButtons.Length; i++)
        {
            var colors = tabButtons[i].colors;
            bool current = i == tab;
            colors.normalColor = current ? Selected : Color.clear;
            tabButtons[i].colors = colors;
            tabMarkers[i].enabled = current;
            tabLabels[i].color = current ? Accent : Ink;
        }
        switch (tab)
        {
            case 0: DrawAudio(); break;
            case 1: DrawDisplay(); break;
            case 2: DrawControls(); break;
            case 3: DrawSubtitles(); break;
        }
    }

    private void DrawAudio()
    {
        string[] labels = { "Âm lượng tổng", "Nhạc nền kinh dị", "Âm thanh trong game" };
        for (int i = 0; i < labels.Length; i++)
        {
            var channel = (GameSettings.Channel)i;
            SliderRow(i * 68, labels[i], 0, 1, GameSettings.GetVolume(channel), value => GameSettings.SetVolume(channel, value));
            Block(body, "Audio row rule", 0, i * 68 + 53, 699, 1, new Color(Border.r, Border.g, Border.b, .22f));
        }

        MakeButton(Top(body, "Preview effects", 0, 228, 222, 42), "Nghe thử hiệu ứng",
            () => PlayPreview(effectsPreview, GameSettings.Channel.Effects));
        if (PauseMenuController.IsPaused)
            MakeButton(Top(body, "Preview music", 235, 228, 222, 42), "Nghe thử nhạc nền",
                () => PlayPreview(Resources.Load<AudioClip>("Audio/Awestruck"), GameSettings.Channel.Music));
        Label(Top(body, "Preview hint", 0, 284, 690, 33),
            "Âm thanh trong game gồm tiếng bước chân, tiếng cửa và cassette.", 17, Secondary);
    }

    private void PlayPreview(AudioClip clip, GameSettings.Channel channel)
    {
        if (clip == null) return;
        if (previewStop != null) StopCoroutine(previewStop);
        preview.Stop();
        GameSettings.Route(preview, channel);
        preview.volume = channel == GameSettings.Channel.Music ? .25f : .55f;
        preview.clip = clip;
        if (channel == GameSettings.Channel.Music && clip.length > 7f) preview.time = 5f;
        preview.Play();
        previewStop = StartCoroutine(StopPreview());
    }

    private IEnumerator StopPreview()
    {
        yield return new WaitForSecondsRealtime(4f);
        preview.Stop();
        previewStop = null;
    }

    private void DrawDisplay()
    {
        fullscreen = Screen.fullScreenMode != FullScreenMode.Windowed;
        var current = new Vector2Int(Screen.width, Screen.height);
        resolutions = Screen.resolutions.Select(mode => new Vector2Int(mode.width, mode.height))
            .Where(size => size.x >= 800 && size.y >= 450).Append(current).Distinct()
            .OrderBy(size => size.x).ThenBy(size => size.y).ToList();
        resolutionIndex = resolutions.IndexOf(current);
        ChoiceRow(0, "Chế độ màn hình", () => fullscreen ? "Toàn màn hình" : "Cửa sổ", _ => fullscreen = !fullscreen);
        ChoiceRow(61, "Độ phân giải", () => ResolutionText(resolutions[resolutionIndex]),
            direction => resolutionIndex = (resolutionIndex + direction + resolutions.Count) % resolutions.Count);
        var apply = MakeButton(Top(body, "Apply display", 438, 121, 261, 42), "Áp dụng hiển thị", ApplyDisplay);
        apply.interactable = !Application.isEditor;
        if (Application.isEditor)
            Label(Top(body, "Editor note", 0, 121, 426, 42),
                "Áp dụng chế độ màn hình trong bản game chạy riêng.", 16, Secondary);

        const int y = 178;
        SliderRow(y, "Độ sáng", -.35f, 1f, GameSettings.Brightness, value =>
        {
            GameSettings.SetBrightness(value);
            if (previewMaterial != null) previewMaterial.SetFloat("_Exposure", value);
        }, value => value.ToString("+0%;−0%;0%"));
        Label(Top(body, "Brightness caption", 0, y + 61, 699, 37),
            "Chỉnh để vừa nhìn thấy các đường nét trong vùng tối.", 17, Secondary);
        if (brightnessSample != null)
        {
            var image = Top(body, "Brightness preview", 0, y + 103, 365, 219).gameObject.AddComponent<RawImage>();
            image.texture = brightnessSample;
            image.uvRect = new Rect(0, .045f, .75f, .8f);
            image.raycastTarget = false;
            Block(body, "Brightness frame top", 0, y + 102, 365, 1, Border);
            Block(body, "Brightness frame bottom", 0, y + 322, 365, 1, Border);
            if (previewMaterial == null) previewMaterial = GameBrightness.CreateCorrection();
            if (previewMaterial != null)
            {
                previewMaterial.SetFloat("_Exposure", GameSettings.Brightness);
                image.material = previewMaterial;
            }
        }
    }

    private void DrawControls()
    {
        SliderRow(0, "Độ nhạy chuột", .3f, 2f, GameSettings.MouseMultiplier, GameSettings.SetMouse);
        var controls = new (string key, string action)[]
        {
            ("W / A / S / D", "Di chuyển"), ("Chuột", "Nhìn xung quanh"), ("E", "Tương tác"),
            ("F", "Bật / tắt đèn pin"), ("Tab", "Mở túi đồ"), ("G", "Cất vật đang cầm"),
            ("Z", "Xem chi tiết bản vẽ"), ("Esc", "Tạm dừng")
        };
        for (int i = 0; i < controls.Length; i++)
        {
            float y = 78 + i * 44;
            Label(Top(body, "Key", 0, y, 166, 40), controls[i].key, 18, Ink);
            Label(Top(body, "Action", 179, y, 515, 40), controls[i].action, 18, Secondary);
        }
    }

    private void DrawSubtitles()
    {
        ChoiceRow(0, "Cỡ chữ", () => GameSettings.LargeSubtitles ? "Lớn" : "Thường",
            _ => GameSettings.SetLargeSubtitles(!GameSettings.LargeSubtitles));
        var example = Label(Top(body, "Subtitle sample", 0, 110, 690, 72),
            "Lâm: Tiếng gõ phát ra từ sau bức tường.", GameSettings.LargeSubtitles ? 28 : 23, Ink);
        foreach (var button in body.GetComponentsInChildren<Button>())
            button.onClick.AddListener(() => example.fontSize = GameSettings.LargeSubtitles ? 28 : 23);
        Label(Top(body, "Subtitle note", 0, 199, 690, 37),
            "Áp dụng cho lời thoại và bản dịch vật chứng.", 17, Secondary);
    }

    private void ApplyDisplay()
    {
        previousResolution = new Vector2Int(Screen.width, Screen.height);
        previousMode = Screen.fullScreenMode;
        var requested = resolutions[resolutionIndex];
        var mode = fullscreen ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed;
        Screen.SetResolution(requested.x, requested.y, mode);
        confirming = true;
        testedResolution = requested;
        testedMode = mode;
        confirmUntil = Time.unscaledTime + 12f;
        body.gameObject.SetActive(false);
        var confirm = Top(frame, "Display confirmation", 289, 140, 699, 390);
        confirmationText = Label(Top(confirm, "Countdown", 0, 6, 699, 75), "", 22, Ink);
        MakeButton(Top(confirm, "Keep", 0, 97, 188, 44), "Giữ thay đổi", () =>
        {
            GameSettings.SaveDisplay(testedResolution.x, testedResolution.y, testedMode);
            EndConfirmation();
        });
        MakeButton(Top(confirm, "Revert", 207, 97, 188, 44), "Hoàn tác", RevertDisplay);
        Destroy(body.gameObject);
        body = confirm;
    }

    private void RevertDisplay()
    {
        Screen.SetResolution(previousResolution.x, previousResolution.y, previousMode);
        EndConfirmation();
    }

    private void EndConfirmation()
    {
        confirming = false;
        Show(1);
    }

    private static string ResolutionText(Vector2Int size) => $"{size.x} × {size.y}";

    private void ChoiceRow(int y, string title, Func<string> value, Action<int> change)
    {
        Label(Top(body, title, 0, y, 350, 45), title, 21, Ink);
        var readout = Label(Top(body, "Selected value", 400, y, 242, 45), value(), 19, Ink, align: TextAnchor.MiddleCenter);
        MakeButton(Top(body, title + " previous", 350, y, 46, 45), "‹", () => { change(-1); readout.text = value(); });
        MakeButton(Top(body, title + " next", 653, y, 46, 45), "›", () => { change(1); readout.text = value(); });
    }

    private void SliderRow(int y, string title, float min, float max, float value, Action<float> change,
        Func<float, string> format = null)
    {
        format ??= v => Mathf.RoundToInt(v * 100) + "%";
        Label(Top(body, title, 0, y, 275, 44), title, 21, Ink);
        var number = Label(Top(body, title + " value", 624, y, 75, 44), format(value), 19, Ink, align: TextAnchor.MiddleRight);
        var bar = Top(body, title + " slider", 292, y, 315, 44);
        var slider = bar.gameObject.AddComponent<Slider>();
        var hit = bar.gameObject.AddComponent<Image>();
        hit.color = new Color(1, 1, 1, 0);
        var track = Rect(bar, "Track", new Vector2(0, .5f), Vector2.zero, new Vector2(0, 5));
        track.anchorMax = new Vector2(1, .5f);
        track.gameObject.AddComponent<Image>().color = new Color(.42f, .36f, .26f, .49f);
        var fillArea = Rect(bar, "Fill area", new Vector2(0, .5f), Vector2.zero, new Vector2(0, 5));
        fillArea.anchorMax = new Vector2(1, .5f);
        var fill = Rect(fillArea, "Fill", new Vector2(0, .5f), Vector2.zero, Vector2.zero);
        fill.gameObject.AddComponent<Image>().color = Accent;
        var handleArea = Rect(bar, "Handle area", new Vector2(.5f, .5f), Vector2.zero, new Vector2(-16, 0));
        handleArea.anchorMin = new Vector2(0, .5f);
        handleArea.anchorMax = new Vector2(1, .5f);
        var handle = Rect(handleArea, "Handle", new Vector2(0, .5f), Vector2.zero, new Vector2(18, 28));
        var grip = Block(handle, "Handle mark", 5, 6, 8, 16, Accent);
        slider.targetGraphic = grip;
        var colors = slider.colors;
        colors.highlightedColor = Ink;
        colors.selectedColor = Ink;
        slider.colors = colors;
        slider.fillRect = fill;
        slider.handleRect = handle;
        slider.minValue = min;
        slider.maxValue = max;
        slider.SetValueWithoutNotify(value);
        slider.onValueChanged.AddListener(v => { number.text = format(v); change(v); });
    }

    private Button MakeButton(RectTransform rect, string text, Action click,
        TextAnchor align = TextAnchor.MiddleCenter, bool displayFont = false)
    {
        var image = rect.gameObject.AddComponent<Image>();
        var button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        var colors = button.colors;
        colors.normalColor = Item;
        colors.highlightedColor = Hover;
        colors.selectedColor = new Color(.26f, .218f, .141f, .67f);
        colors.pressedColor = Selected;
        colors.disabledColor = new Color(.16f, .143f, .108f, .35f);
        colors.fadeDuration = .1f;
        button.colors = colors;
        float padding = rect.sizeDelta.x > 80 ? 15 : 4;
        var label = Top(rect, "Text", padding, 0, rect.sizeDelta.x - padding * 2, rect.sizeDelta.y);
        Label(label, text, displayFont ? 29 : 20, Ink, displayFont, align);
        if (align != TextAnchor.MiddleLeft)
            Block(rect, "Button rule", 0, rect.sizeDelta.y - 1, rect.sizeDelta.x, 1, Border);
        button.onClick.AddListener(() => click());
        return button;
    }

    private Text Label(RectTransform rect, string content, int size, Color color,
        bool title = false, TextAnchor align = TextAnchor.MiddleLeft)
    {
        var text = rect.gameObject.AddComponent<Text>();
        text.font = title ? headingFont : regularFont;
        text.fontSize = size;
        text.alignment = align;
        text.text = content;
        text.color = color;
        text.raycastTarget = false;
        return text;
    }

    private static Image Block(Transform parent, string name, float x, float y, float w, float h, Color color)
    {
        var image = Top(parent, name, x, y, w, h).gameObject.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    private static RectTransform Top(Transform parent, string name, float x, float y, float w, float h)
    {
        var rect = Rect(parent, name, new Vector2(0, 1), new Vector2(x, -y), new Vector2(w, h));
        rect.pivot = new Vector2(0, 1);
        rect.anchoredPosition = new Vector2(x, -y);
        return rect;
    }

    private static RectTransform Rect(Transform parent, string name, Vector2 anchor, Vector2 position, Vector2 size)
    {
        var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = anchor;
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        return rect;
    }
}
