using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

[DefaultExecutionOrder(-100)]
public sealed class Chapter2Inventory : MonoBehaviour
{
    internal enum Item { Flashlight, MaintenanceKeys, Room403Key, OriginalPlan, Archive403File }

    internal const KeyCode ToggleKey = KeyCode.Tab;
    private static readonly Item[] ItemOrder = { Item.Room403Key, Item.Flashlight, Item.MaintenanceKeys, Item.OriginalPlan, Item.Archive403File };
    private static Chapter2Inventory instance;

    private readonly Chapter2ItemDrop[] drops = new Chapter2ItemDrop[2];
    private readonly Chapter2DroppedItem[] worldItems = new Chapter2DroppedItem[2];
    private Chapter2InventoryAssets assets;
    private GameObject panel;
    private InventoryPreview3D preview;
    private TextMeshProUGUI itemTitle;
    private TextMeshProUGUI itemDescription;
    private readonly List<Item> carriedItems = new List<Item>();
    private readonly List<GameObject> previewModels = new List<GameObject>();
    private RawImage previewView;
    private RectTransform selectionMarker;
    private Vector2 pointerStart;
    private bool pointerDown;
    private CursorLockMode previousCursorLock;
    private bool previousCursorVisible;
    private TextMeshProUGUI controls;
    private PlayerMovement movement;
    private FirstPersonCamera look;
    private Chapter2Flashlight flashlight;
    private GameObject propInHand;
    private Item heldProp;
    private Item selected;
    private bool open;
    private bool openedWithRoomKey;

    public static bool IsOpen => instance != null && instance.open;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetSession()
    {
        instance = null;
    }

    internal static Chapter2Inventory EnsureExists()
    {
        if (instance != null)
            return instance;

        var root = new GameObject("Player Inventory");
        DontDestroyOnLoad(root);
        instance = root.AddComponent<Chapter2Inventory>();
        return instance;
    }

    internal void StowArchiveFile()
    {
        if (propInHand != null && heldProp == Item.Archive403File) StowProp();
    }

    internal bool IsOriginalPlanInHand => propInHand != null && heldProp == Item.OriginalPlan;

    internal void StowOriginalPlan()
    {
        if (IsOriginalPlanInHand) StowProp();
    }

    public static bool TryCloseOpen()
    {
        var bag = instance;
        if (bag == null || !bag.open) return false;
        bag.Close();
        return true;
    }

    private void Awake()
    {
        assets = Resources.Load<Chapter2InventoryAssets>("Chapter2Inventory/Items");
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void OnDestroy()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        StowProp();
        Close();
        if (instance == this) instance = null;
    }

    internal bool IsCarrying(Item item)
    {
        if (item == Item.Room403Key)
            return NPCMoveAway.hasRoomKey;

        var progress = Chapter2Progress.Instance;
        if (progress == null)
            return false;

        if (item == Item.OriginalPlan)
            return progress.HasOriginalPlan;
        if (item == Item.Archive403File)
            return progress.HasArchiveEvidence(Chapter2Progress.ArchiveEvidence.LocFile);

        bool collected = item == Item.Flashlight ? progress.HasFlashlight : progress.HasMaintenanceKeys;
        return collected && drops[(int)item] == null;
    }

    internal static string ItemName(Item item) => item switch
    {
        Item.Room403Key => "chìa khóa phòng 403",
        Item.Flashlight => "đèn pin",
        Item.OriginalPlan => "bản vẽ tầng 4 năm 1982",
        Item.Archive403File => "hồ sơ 403",
        _ => "chùm chìa khóa bảo trì"
    };

    private GameObject Model(Item item) => assets == null ? null : item switch
    {
        Item.Room403Key => assets.room403KeyModel,
        Item.Flashlight => assets.flashlightModel,
        Item.OriginalPlan => assets.originalPlanModel,
        Item.Archive403File => assets.archived403FileModel,
        _ => assets.maintenanceKeysModel
    };

    private bool CanDropSelected() =>
        (selected == Item.Flashlight || selected == Item.MaintenanceKeys) && IsCarrying(selected);

    internal void SaveTo(Chapter2SaveData data)
    {
        data.flashlightDrop = drops[(int)Item.Flashlight];
        data.maintenanceKeysDrop = drops[(int)Item.MaintenanceKeys];
    }

    internal void LoadFrom(Chapter2SaveData data)
    {
        StowProp();
        ClearWorldItem(Item.Flashlight);
        ClearWorldItem(Item.MaintenanceKeys);
        drops[(int)Item.Flashlight] = ReadDrop(data.flashlightDrop);
        drops[(int)Item.MaintenanceKeys] = ReadDrop(data.maintenanceKeysDrop);
        RestoreWorldItems(SceneManager.GetActiveScene());
    }

    private static Chapter2ItemDrop ReadDrop(Chapter2ItemDrop drop) =>
        drop != null && SupportsScene(drop.scenePath) ? drop : null;

    internal static bool SupportsScene(string path) =>
        path == Chapter2Checkpoint.LobbyScene || path == Chapter2Checkpoint.GroundScene;

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        Close();
        RestoreWorldItems(scene);
    }

    private void RestoreWorldItems(Scene scene)
    {
        for (int i = 0; i < drops.Length; i++)
        {
            var drop = drops[i];
            if (drop != null && drop.scenePath == scene.path && worldItems[i] == null)
                Spawn((Item)i, drop, scene);
        }
    }

    private bool Spawn(Item item, Chapter2ItemDrop drop, Scene scene)
    {
        var model = Model(item);
        if (model == null)
            return false;

        var prop = new GameObject("Vật phẩm đã bỏ - " + ItemName(item));
        SceneManager.MoveGameObjectToScene(prop, scene);
        prop.transform.SetPositionAndRotation(drop.position, Quaternion.Euler(0f, drop.yaw, 0f));
        var interaction = prop.AddComponent<Chapter2DroppedItem>();
        if (!interaction.SetUp(this, item, model))
        {
            prop.SetActive(false);
            Destroy(prop);
            return false;
        }
        worldItems[(int)item] = interaction;
        Physics.SyncTransforms();
        return true;
    }

    internal void PickBackUp(Item item, Chapter2DroppedItem instance)
    {
        int slot = (int)item;
        if (drops[slot] == null || worldItems[slot] != instance)
            return;
        drops[slot] = null;
        ClearWorldItem(item);
        PlayerInteractor.ConsumeThisFrame();
    }

    private void ClearWorldItem(Item item)
    {
        int slot = (int)item;
        if (worldItems[slot] != null)
        {
            worldItems[slot].gameObject.SetActive(false);
            Destroy(worldItems[slot].gameObject);
        }
        worldItems[slot] = null;
    }

    private void Update()
    {
        var player = ApartmentSceneTraveller.Instance;
        if (open)
        {
            if (PauseMenuController.InputBlocked || player == null || player.IsTravelling ||
                NPCDialogue.AnyDialogueActive || Input.GetKeyDown(ToggleKey) || Input.GetKeyDown(KeyCode.Escape))
            {
                Close();
                return;
            }

            HandlePointer();

            if (Input.GetKeyDown(KeyCode.X) && CanDropSelected())
                DropSelected(player);
            else if (Input.GetKeyDown(KeyCode.E) && IsCarrying(selected))
                EquipSelected();

            return;
        }

        if (propInHand != null && CanOpen(player) &&
            (Input.GetKeyDown(KeyCode.G) || (heldProp != Item.Archive403File &&
                flashlight != null && Input.GetKeyDown(flashlight.toggleKey))))
            StowProp();

        if (Input.GetKeyDown(ToggleKey) && CanOpen(player))
            Open(player);
    }

    private void LateUpdate()
    {
        if (!open || selectionMarker == null || !selectionMarker.gameObject.activeSelf)
            return;

        var anchor = new Vector2(preview.FocusViewportX, .13f);
        selectionMarker.anchorMin = selectionMarker.anchorMax = anchor;
    }

    private void Open(ApartmentSceneTraveller player)
    {
        movement = player.GetComponent<PlayerMovement>();
        look = player.GetComponentInChildren<FirstPersonCamera>(true);
        if (movement == null || !movement.enabled || look == null || !look.enabled)
            return;

        flashlight = player.GetComponentInChildren<Chapter2Flashlight>(true);
        movement.enabled = false;
        look.enabled = false;
        if (panel == null) CreatePanel();
        previousCursorLock = Cursor.lockState;
        previousCursorVisible = Cursor.visible;
        open = true;
        if (NPCMoveAway.hasRoomKey)
            openedWithRoomKey = true;
        pointerDown = false;
        panel.SetActive(true);
        Cursor.lockState = CursorLockMode.Confined;
        Cursor.visible = true;
        carriedItems.Clear();
        previewModels.Clear();
        bool hasPreviewModel = false;
        foreach (var item in ItemOrder)
        {
            if (!IsCarrying(item)) continue;
            carriedItems.Add(item);
            var model = Model(item);
            previewModels.Add(model);
            hasPreviewModel |= model != null;
        }
        if (carriedItems.Count > 0 && !carriedItems.Contains(selected))
            selected = carriedItems[0];

        if (preview != null)
        {
            preview.SetModels(previewModels, carriedItems.IndexOf(selected));
            preview.gameObject.SetActive(hasPreviewModel);
            previewView.enabled = hasPreviewModel;
            selectionMarker.gameObject.SetActive(hasPreviewModel && carriedItems.Count > 1);
        }
        Select(selected);
        InteractionPromptUI.Instance?.Hide();
        PlayerInteractor.ConsumeThisFrame();
    }

    private static float SwipeDistance => Mathf.Max(36f, Screen.width * .10f);

    private void HandlePointer()
    {
        if (Input.GetMouseButtonDown(0))
        {
            pointerStart = Input.mousePosition;
            pointerDown = true;
        }

        if (!pointerDown) return;

        Vector2 current = Input.mousePosition;
        Vector2 delta = current - pointerStart;
        if (Input.GetMouseButtonUp(0))
        {
            pointerDown = false;
            ApplyPointerGesture(pointerStart, current);
        }
        else if (!Input.GetMouseButton(0))
        {
            pointerDown = false;
            preview?.SetFocus(carriedItems.IndexOf(selected));
        }
        else if (preview != null && Mathf.Abs(delta.x) > Mathf.Abs(delta.y))
        {
            preview.SetFocus(carriedItems.IndexOf(selected) - delta.x / SwipeDistance);
        }
    }

    private void ApplyPointerGesture(Vector2 start, Vector2 end)
    {
        if (carriedItems.Count == 0) return;

        Vector2 delta = end - start;
        float horizontal = Mathf.Abs(delta.x);
        int current = carriedItems.IndexOf(selected);
        if (horizontal >= SwipeDistance * .42f && horizontal > Mathf.Abs(delta.y))
        {
            int steps = Mathf.Max(1, Mathf.RoundToInt(horizontal / SwipeDistance));
            int next = Mathf.Clamp(current + (delta.x < 0f ? steps : -steps), 0, carriedItems.Count - 1);
            Select(carriedItems[next]);
            return;
        }

        preview?.SetFocus(current);
        float clickTolerance = Mathf.Max(6f, Screen.height * .012f);
        if (delta.sqrMagnitude > clickTolerance * clickTolerance)
            return;

        int clicked = ModelAt(end);
        if (clicked < 0)
            return;

        Select(carriedItems[clicked]);
        itemTitle.gameObject.SetActive(true);
        itemDescription.gameObject.SetActive(true);
    }

    private int ModelAt(Vector2 screenPoint)
    {
        if (previewView == null || !previewView.enabled)
            return -1;

        var rect = previewView.rectTransform;
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(rect, screenPoint, null, out var local) ||
            !rect.rect.Contains(local))
            return -1;

        return preview.ModelAt(Rect.PointToNormalized(rect.rect, local));
    }

    internal static bool ShouldShowChapter1Hint(ApartmentSceneTraveller player) =>
        instance != null && !instance.openedWithRoomKey && NPCMoveAway.hasRoomKey &&
        !Chapter2Progress.IsActive && CanOpen(player);

    private static bool CanOpen(ApartmentSceneTraveller player) =>
        player != null && !player.IsTravelling && !Chapter1Continue.IsLoading &&
        (SupportsScene(SceneManager.GetActiveScene().path) ||
         (NPCMoveAway.hasRoomKey && SceneManager.GetActiveScene().name == "Town")) &&
        Time.timeScale > 0f && !Chapter2LedgerReader.AnyReading && Chapter2ResidentRecordReader.Active == null &&
        Cursor.lockState == CursorLockMode.Locked && !PauseMenuController.InputBlocked &&
        !NPCDialogue.AnyDialogueActive &&
        !(OpeningGuidance.Instance != null && OpeningGuidance.Instance.BlocksWorldInteraction) &&
        !(PlayerHandHold.Instance != null && PlayerHandHold.Instance.BlocksWorldInteraction);

    private void Close()
    {
        if (!open) return;
        open = false;
        pointerDown = false;
        Cursor.lockState = previousCursorLock;
        Cursor.visible = previousCursorVisible;
        if (panel != null) panel.SetActive(false);
        if (preview != null) preview.gameObject.SetActive(false);
        if (movement != null) movement.enabled = true;
        if (look != null) look.enabled = true;
        PlayerInteractor.ConsumeThisFrame();
    }

    private void EquipSelected()
    {
        if (!IsCarrying(selected))
            return;

        if (selected == Item.Archive403File)
        {
            EquipArchiveFile();
            return;
        }

        if (selected == Item.Room403Key)
        {
            var handWithRoomKey = PlayerHandHold.Instance;
            if (handWithRoomKey == null || handWithRoomKey.keyInHand == null)
            {
                controls.text = "Chưa thể cầm chìa khóa phòng 403.";
                return;
            }

            StowProp();
            if (flashlight != null) flashlight.Stow();
            Close();
            handWithRoomKey.HoldKey();
            return;
        }

        if (selected == Item.Flashlight)
        {
            Close();
            StowProp();
            if (flashlight != null) flashlight.EquipFromInventory();
            return;
        }

        if (propInHand != null && heldProp == selected)
        {
            Close();
            return;
        }

        bool holdingPlan = selected == Item.OriginalPlan;
        var hand = PlayerHandHold.Instance;
        var prefab = holdingPlan ? null : Resources.Load<GameObject>("Chapter2Inventory/MaintenanceKeysHeld");
        var model = prefab != null ? prefab : Model(selected);
        if (hand == null || model == null)
        {
            controls.text = "Chưa thể cầm " + ItemName(selected) + ".";
            return;
        }

        StowProp();
        if (flashlight != null) flashlight.Stow();
        var visual = Instantiate(model);
        var grip = visual.transform.Find("GripPoint");
        if (grip == null)
        {
            grip = new GameObject("GripPoint").transform;
            grip.SetParent(visual.transform, false);

            foreach (var part in visual.GetComponentsInChildren<Transform>(true))
            {
                if (part.name != "MaintenanceKeyRing") continue;
                grip.position = part.TransformPoint(new Vector3(.02f, 0f, 0f));
                break;
            }
        }

        Vector3 offset = holdingPlan ? Vector3.zero : new Vector3(-.054f, .026f, .043f);
        Vector3 rotation = holdingPlan ? Vector3.zero : new Vector3(-72f, 0f, 19f);
        if (!hand.TryHoldItem(this, visual, offset, rotation))
        {
            Destroy(visual);
            controls.text = "Hãy cất món đang cầm rồi thử lại.";
            return;
        }

        propInHand = visual;
        heldProp = selected;
        Close();
    }

    private void EquipArchiveFile()
    {
        if (propInHand != null && heldProp == Item.Archive403File)
        {
            Close();
            return;
        }

        var model = Model(Item.Archive403File);
        if (model == null) return;
        StowProp();
        var visual = Instantiate(model);
        if (!visual.AddComponent<Chapter5HeldLocFile>().Attach(ApartmentSceneTraveller.Instance))
        {
            Destroy(visual);
            controls.text = "Chưa thể cầm hồ sơ 403.";
            return;
        }

        propInHand = visual;
        heldProp = Item.Archive403File;
        Close();
    }

    private void StowProp()
    {
        if (propInHand == null) return;

        if (PlayerHandHold.Instance != null)
            PlayerHandHold.Instance.EndItemHold(this);
        propInHand.SetActive(false);
        Destroy(propInHand);
        propInHand = null;
    }

    private void DropSelected(ApartmentSceneTraveller player)
    {
        if (!CanDropSelected()) return;

        var scene = SceneManager.GetActiveScene();
        if (!TryFindFloor(player, out var position, out float yaw))
        {
            controls.text = "Không có chỗ đặt đồ. Đứng gần khoảng sàn trống rồi thử lại.";
            return;
        }

        var drop = new Chapter2ItemDrop { scenePath = scene.path, position = position, yaw = yaw };
        if (!Spawn(selected, drop, scene))
        {
            controls.text = "Chưa thể bỏ vật phẩm này.";
            return;
        }

        drops[(int)selected] = drop;
        if (selected == Item.Flashlight && flashlight != null)
            flashlight.Stow();
        if (propInHand != null && heldProp == selected)
            StowProp();
        Close();
    }

    private static bool TryFindFloor(ApartmentSceneTraveller player, out Vector3 position, out float yaw)
    {
        position = default;
        yaw = 0f;
        var controller = player.GetComponent<CharacterController>();
        if (controller == null || player.PlayerCamera == null)
            return false;

        var forward = Vector3.ProjectOnPlane(player.PlayerCamera.transform.forward, Vector3.up);
        if (forward.sqrMagnitude < .01f)
            forward = Vector3.ProjectOnPlane(player.transform.forward, Vector3.up);
        forward.Normalize();
        var feet = controller.bounds.center;
        feet.y = controller.bounds.min.y;
        const float distance = .68f;
        var chest = feet + Vector3.up * .32f;
        foreach (var obstacle in Physics.SphereCastAll(chest, .13f, forward, distance,
                     Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            if (!obstacle.transform.IsChildOf(player.transform))
                return false;

        var probe = feet + forward * distance + Vector3.up * .28f;
        float nearest = float.PositiveInfinity;
        float normalUp = 0f;
        foreach (var hit in Physics.RaycastAll(probe, Vector3.down, .63f,
                     Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            if (hit.transform.IsChildOf(player.transform) || hit.distance >= nearest)
                continue;
            nearest = hit.distance;
            position = hit.point;
            normalUp = hit.normal.y;
            yaw = Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg + 30f;
        }
        return normalUp >= .65f;
    }

    private void Select(Item item)
    {
        selected = item;
        bool carried = IsCarrying(item);

        string name = ItemName(item);
        itemTitle.text = carried ? char.ToUpperInvariant(name[0]) + name.Substring(1) : "TÚI TRỐNG";
        itemDescription.text = !carried ? "Nhặt vật phẩm bằng phím E." : item switch
        {
            Item.Room403Key => "Chú Lộc đưa cho Lâm để mở phòng 403 ở tầng bốn.",
            Item.Flashlight => "Soi những khu vực tối, như cầu thang và tầng hầm.",
            Item.OriginalPlan => "Mang đến sơ đồ gần cầu thang tầng 4 để đối chiếu.",
            Item.Archive403File => "Hộ chiếu 1989 và thư tiếng Việt. Lâm sẽ lấy ra khi đối chất với chú Lộc.",
            _ => "Dùng để mở các căn hộ khóa bằng chìa bảo trì."
        };

        int index = carriedItems.IndexOf(item);
        preview?.SetFocus(index);
        bool showModel = preview != null && preview.HasModel(index);
        itemTitle.gameObject.SetActive(!showModel);
        itemDescription.gameObject.SetActive(!showModel);
        controls.text = !carried ? "" : CanDropSelected()
            ? "E  Lấy ra tay         X  Bỏ xuống"
            : item == Item.OriginalPlan ? "E  Cầm bản vẽ         G  Cất khi đang cầm"
            : item == Item.Archive403File ? "E  Cầm hồ sơ         G  Cất lại"
            : "E  Giơ chìa khóa";
    }

    private void CreatePanel()
    {
        var canvas = new GameObject("Inventory UI", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        canvas.transform.SetParent(transform, false);
        canvas.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.GetComponent<Canvas>().sortingOrder = 85;
        var scaler = canvas.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1280f, 720f);
        scaler.matchWidthOrHeight = .5f;

        panel = canvas;
        var backdrop = Box("Scrim", canvas.transform, new Color(0f, 0f, 0f, .36f));
        backdrop.rectTransform.anchorMin = Vector2.zero;
        backdrop.rectTransform.anchorMax = Vector2.one;
        backdrop.rectTransform.offsetMin = backdrop.rectTransform.offsetMax = Vector2.zero;

        var frame = new GameObject("Bag Layout", typeof(RectTransform)).GetComponent<RectTransform>();
        frame.SetParent(canvas.transform, false);
        frame.sizeDelta = new Vector2(1080f, 550f);

        itemTitle = Label(frame, "", 190f, 25f, 700f, 52f, 38f,
            new Color32(237, 220, 181, 255));
        itemTitle.alignment = TextAlignmentOptions.Center;

        itemDescription = Label(frame, "", 190f, 78f, 700f, 58f, 24f,
            Color.white);
        itemDescription.alignment = TextAlignmentOptions.Center;

        var prefab = Resources.Load<GameObject>("Chapter2Inventory/InventoryPreviewRig");
        var previewRig = prefab != null ? prefab.GetComponent<InventoryPreview3D>() : null;
        if (previewRig != null && previewRig.IsConfigured)
        {
            preview = Instantiate(previewRig, transform);
            preview.transform.localPosition = Vector3.up * 1500f;
            preview.gameObject.SetActive(false);

            var modelView = new GameObject("Model 3D",
                typeof(RectTransform), typeof(RawImage));
            modelView.transform.SetParent(frame, false);

            previewView = modelView.GetComponent<RawImage>();
            previewView.texture = preview.Texture;
            previewView.raycastTarget = false;
            Place(previewView.rectTransform, 65f, 132f, 950f, 285f);
            selectionMarker = Box("Selected item", modelView.transform, new Color32(221, 183, 108, 240)).rectTransform;
            selectionMarker.anchorMin = selectionMarker.anchorMax = new Vector2(.5f, .13f);
            selectionMarker.sizeDelta = new Vector2(40f, 2f);
            selectionMarker.anchoredPosition = Vector2.zero;
        }

        controls = Label(frame, "", 140f, 462f, 800f, 30f, 24f, Color.white);
        controls.alignment = TextAlignmentOptions.Center;

        var guide = Label(frame, "Kéo trái / phải để lướt     Nhấp vào món đồ để xem     Tab / Esc Đóng",
            140f, 504f, 800f, 25f, 19f, new Color32(224, 209, 178, 255));
        guide.alignment = TextAlignmentOptions.Center;
    }

    private static Image Box(string objectName, Transform parent, Color color)
    {
        var go = new GameObject(objectName, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        var image = go.GetComponent<Image>();
        image.raycastTarget = false;
        image.color = color;
        return image;
    }

    private TextMeshProUGUI Label(Transform parent, string value, float x, float y, float w, float h, float size, Color color)
    {
        var go = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent, false);
        var label = go.GetComponent<TextMeshProUGUI>();
        if (assets != null && assets.font != null) label.font = assets.font;
        label.text = value;
        label.fontSize = size;
        label.color = color;
        label.outlineColor = new Color32(12, 10, 8, 245);
        label.outlineWidth = .12f;
        label.alignment = TextAlignmentOptions.MidlineLeft;
        label.raycastTarget = false;
        Place(label.rectTransform, x, y, w, h);
        return label;
    }

    private static void Place(RectTransform rect, float x, float y, float width, float height)
    {
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = new Vector2(x, -y);
        rect.sizeDelta = new Vector2(width, height);
    }
}
