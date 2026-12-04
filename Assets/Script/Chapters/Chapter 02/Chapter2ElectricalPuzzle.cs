using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.Rendering;

[DefaultExecutionOrder(900)]
public class Chapter2ElectricalPuzzle : MonoBehaviour, IWorldInteraction
{
    [Serializable]
    public class Breaker
    {
        public string label;
        public Transform lever;
        public BoxCollider hitbox;

        public Vector3 onEuler = new Vector3(-32f, 0f, 0f);
        public Vector3 offEuler = new Vector3(32f, 0f, 0f);

        [NonSerialized] public bool on;
    }

    [Header("Cửa tủ")]
    public Chapter2PanelDoor panelDoor;

    [Header("Bốn cần gạt")]
    public Breaker main = new Breaker { label = "Tổng" };
    public Breaker branchA = new Breaker { label = "A" };
    public Breaker branchB = new Breaker { label = "B" };
    public Breaker branchC = new Breaker { label = "C" };

    [Header("Nhãn và hướng dẫn")]
    public BoxCollider diagramHitbox;

    [TextArea(4, 10)]
    public string diagramText =
        "Tổng: cấp nguồn cho tầng 4.\n" +
        "A: phòng 401–404. B: phòng 405–408. C: phòng 409–412.\n\n" +
        "Khi Tổng tự ngắt: tắt các nhánh, bật Tổng, rồi thử từng nhánh. " +
        "Giữ nhánh gây ngắt ở OFF và báo quản lý.";

    [Header("Vào chế độ kiểm tra")]
    public BoxCollider inspectHitbox;
    public Transform inspectView;
    public Transform standPoint;

    public float inspectFov = 55f;
    public float cameraBlendDuration = 0.4f;
    public float interactDistance = 2f;

    [Header("UI do bạn thiết kế")]
    public CanvasGroup inspectionUI;
    public TMP_Text focusText;
    public TMP_Text guideText;
    public RectTransform hoverFrame;

    [Range(0f, 0.05f)]
    public float selectionPadding = 0.012f;

    [Header("Ánh sáng khi sửa tủ")]
    public Light inspectionLight;
    public Transform lightAim;

    [Header("Chuyển động và âm thanh")]
    public float turnSpeed = 240f;
    public float stableDuration = 2f;

    public AudioClip switchClip;
    public AudioClip tripClip;
    public AudioClip restoredClip;

    public bool testWithoutStory;
    public UnityEvent onSolved = new UnityEvent();

    public bool Solved { get; private set; }
    public bool IsInspecting { get; private set; }

    public int InteractionPriority => 180;

    public Vector3 InteractionPosition =>
        inspectHitbox != null
            ? inspectHitbox.bounds.center
            : transform.position;

    private Breaker[] breakers;
    private AudioSource audioSource;

    private bool configured;
    private bool tripping;
    private bool showGuide;

    private float stableTime;
    private float blendTime;
    private int selected = -1;

    private Camera view;
    private PlayerMovement movement;
    private FirstPersonCamera look;
    private PlayerInteractor interactor;
    private Chapter2Flashlight flashlight;
    private CharacterController controller;

    private bool controllerWasOn;
    private bool movementWasOn;
    private bool lookWasOn;
    private bool interactorWasOn;

    private Vector3 oldBodyPosition;
    private Quaternion oldBodyRotation;

    private Vector3 oldCameraLocalPosition;
    private Quaternion oldCameraLocalRotation;
    private Vector3 fromPosition;
    private Quaternion fromRotation;

    private float oldFov;
    private CursorLockMode oldCursorLock;
    private bool oldCursorVisible;

    private Light originalBeam;
    private int oldBeamMask;

    private Renderer[] playerRenderers;
    private ShadowCastingMode[] oldShadows;
    private bool[] oldRendererEnabled;

    private bool EditorTest =>
        Application.isEditor && testWithoutStory;

    private void Awake()
    {
        breakers = new[] { main, branchA, branchB, branchC };

        configured =
            panelDoor != null &&
            inspectHitbox != null &&
            inspectView != null &&
            standPoint != null &&
            inspectionLight != null &&
            lightAim != null &&
            inspectionUI != null &&
            focusText != null &&
            guideText != null;

        foreach (var b in breakers)
        {
            if (b == null || b.lever == null || b.hitbox == null)
                configured = false;
            else
                b.hitbox.isTrigger = true;
        }

        if (inspectHitbox != null)
        {
            inspectHitbox.isTrigger = true;
            inspectHitbox.enabled = false;
        }

        if (diagramHitbox != null)
            diagramHitbox.isTrigger = true;

        SetUI(false);

        if (inspectionLight != null)
            inspectionLight.enabled = false;

        audioSource = GetComponent<AudioSource>();

        if (audioSource == null)
            audioSource = gameObject.AddComponent<AudioSource>();
            GameSettings.Route(audioSource, GameSettings.Channel.Effects);

        audioSource.playOnAwake = false;
        audioSource.spatialBlend = 1f;
        audioSource.minDistance = 1f;
        audioSource.maxDistance = 8f;
        audioSource.volume = 0.7f;

        if (!configured)
        {
            Debug.LogError(
                "Tủ điện: thiếu cửa, cần gạt, Hitbox, Inspect View hoặc UI.",
                this);

            enabled = false;
        }
    }

    private void OnEnable()
    {
        if (configured)
            WorldInteractionRegistry.Register(this);
    }

    private void Start()
    {
        var p = Chapter2Progress.Instance;

        Solved =
            !EditorTest &&
            p != null &&
            p.HasRestoredFloorPower;

        main.on = Solved;
        branchA.on = branchB.on = true;
        branchC.on = !Solved;

        foreach (var b in breakers)
        {
            b.lever.localRotation = Quaternion.Euler(
                b.on ? b.onEuler : b.offEuler);
        }
    }

    private Camera FindView()
    {
        var p = ApartmentSceneTraveller.Instance;
        return p != null ? p.PlayerCamera : Camera.main;
    }

    private bool StoryAllows()
    {
        var p = Chapter2Progress.Instance;

        return EditorTest ||
            (p != null &&
             p.HasFlashlight &&
             p.Step == Chapter2Progress.StoryStep.GoToBasement);
    }

    public bool CanInteract()
    {
        if (!configured ||
            IsInspecting ||
            Solved ||
            tripping ||
            PauseMenuController.InputBlocked ||
            !StoryAllows() ||
            !panelDoor.IsOpen)
        {
            return false;
        }

        var cam = FindView();

        if (cam == null)
            return false;

        var point = inspectHitbox.ClosestPoint(
            cam.transform.position);

        if (Vector3.Distance(
                cam.transform.position, point) > interactDistance)
        {
            return false;
        }

        return Physics.Raycast(
            cam.transform.position,
            cam.transform.forward,
            out RaycastHit hit,
            interactDistance,
            Physics.DefaultRaycastLayers,
            QueryTriggerInteraction.Collide) &&
            hit.collider == inspectHitbox;
    }

    public string GetInteractionText()
    {
        return "Kiểm tra tủ điện tầng 4";
    }

    public void Interact()
    {
        if (!CanInteract())
            return;

        view = FindView();
        var player = ApartmentSceneTraveller.Instance;

        if (player == null || view == null)
            return;

        flashlight =
            player.GetComponentInChildren<Chapter2Flashlight>(true);

        bool lit =
            flashlight != null &&
            flashlight.IsEquipped &&
            flashlight.beam != null &&
            flashlight.beam.enabled;

        if (!EditorTest && !lit)
        {
            Say(
                "Mình cần cầm và bật đèn pin [F] để nhìn rõ tủ điện.",
                3f);

            return;
        }

        movement = player.GetComponent<PlayerMovement>();
        look = player.GetComponentInChildren<FirstPersonCamera>(true);
        interactor = player.GetComponentInChildren<PlayerInteractor>(true);

        movementWasOn = movement != null && movement.enabled;
        lookWasOn = look != null && look.enabled;
        interactorWasOn = interactor != null && interactor.enabled;

        oldCameraLocalPosition = view.transform.localPosition;
        oldCameraLocalRotation = view.transform.localRotation;
        oldFov = view.fieldOfView;

        fromPosition = view.transform.position;
        fromRotation = view.transform.rotation;

        oldCursorLock = Cursor.lockState;
        oldCursorVisible = Cursor.visible;

        oldBodyPosition = player.transform.position;
        oldBodyRotation = player.transform.rotation;

        controller = player.GetComponent<CharacterController>();
        controllerWasOn = controller != null && controller.enabled;

        if (movement != null) movement.enabled = false;
        if (look != null) look.enabled = false;
        if (interactor != null) interactor.enabled = false;
        if (controller != null) controller.enabled = false;

        player.transform.SetPositionAndRotation(
            standPoint.position, standPoint.rotation);

        view.transform.SetPositionAndRotation(
            fromPosition, fromRotation);

        var animator = player.GetComponentInChildren<Animator>();

        if (animator != null)
            animator.SetFloat("Speed", 0f);

        originalBeam = flashlight != null ? flashlight.beam : null;

        if (originalBeam != null && inspectionLight != null)
        {
            oldBeamMask = originalBeam.cullingMask;
            originalBeam.cullingMask = 0;
        }

        playerRenderers = player.GetComponentsInChildren<Renderer>(true);
        oldShadows = new ShadowCastingMode[playerRenderers.Length];
        oldRendererEnabled = new bool[playerRenderers.Length];

        for (int i = 0; i < playerRenderers.Length; i++)
        {
            oldShadows[i] = playerRenderers[i].shadowCastingMode;
            oldRendererEnabled[i] = playerRenderers[i].enabled;

            // The fixed inspection camera sits close to the panel.
            // Hide body and held-item geometry only for this view;
            // ExitInspection restores each renderer's original state.
            playerRenderers[i].enabled = false;
        }

        IsInspecting = true;
        blendTime = 0f;
        selected = -1;
        showGuide = false;

        SetUI(true);

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        PlayerInteractor.ConsumeThisFrame();
    }

    private void Update()
    {
        if (!configured)
            return;

        inspectHitbox.enabled =
            panelDoor.IsOpen && !IsInspecting && !Solved;

        if (PauseMenuController.InputBlocked)
            return;

        foreach (var b in breakers)
        {
            b.lever.localRotation = Quaternion.RotateTowards(
                b.lever.localRotation,
                Quaternion.Euler(b.on ? b.onEuler : b.offEuler),
                turnSpeed * Time.deltaTime);
        }

        if (!Solved && !tripping)
        {
            if (main.on && branchC.on)
            {
                StartCoroutine(TripMain());
            }
            else
            {
                stableTime =
                    main.on && branchA.on && branchB.on && !branchC.on
                        ? stableTime + Time.deltaTime
                        : 0f;

                if (stableTime >= stableDuration)
                    CompletePuzzle();
            }
        }

        if (!IsInspecting)
            return;

        if (view == null || Input.GetKeyDown(KeyCode.Q))
        {
            ExitInspection();
            return;
        }

        if (Input.GetKeyDown(KeyCode.R))
            showGuide = !showGuide;

        selected = blendTime >= 1f ? PickBreaker() : -1;

        UpdateUI();

        if (selected >= 0 &&
            !tripping &&
            Input.GetMouseButtonDown(0))
        {
            var b = breakers[selected];

            b.on = !b.on;
            stableTime = 0f;

            PlayClip(switchClip);

            if (main.on && branchC.on)
                StartCoroutine(TripMain());
        }
    }

    private void LateUpdate()
    {
        if (!IsInspecting ||
            view == null ||
            PauseMenuController.InputBlocked)
        {
            return;
        }

        blendTime = Mathf.Clamp01(
            blendTime +
            Time.deltaTime / Mathf.Max(0.05f, cameraBlendDuration));

        float t = Mathf.SmoothStep(0f, 1f, blendTime);

        view.transform.SetPositionAndRotation(
            Vector3.Lerp(fromPosition, inspectView.position, t),
            Quaternion.Slerp(fromRotation, inspectView.rotation, t));

        view.fieldOfView = Mathf.Lerp(oldFov, inspectFov, t);

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        if (inspectionLight != null)
        {
            bool lit =
                EditorTest ||
                (flashlight != null &&
                 flashlight.IsEquipped &&
                 flashlight.beam != null &&
                 flashlight.beam.enabled);

            inspectionLight.enabled = lit;

            if (lit && lightAim != null)
            {
                Vector3 origin =
                    view.transform.position +
                    view.transform.right * 0.18f -
                    view.transform.up * 0.15f +
                    view.transform.forward * 0.15f;

                inspectionLight.transform.position = origin;

                Vector3 direction = lightAim.position - origin;

                if (direction.sqrMagnitude > 0.001f)
                {
                    inspectionLight.transform.rotation =
                        Quaternion.LookRotation(direction);
                }
            }
        }
    }

    private int PickBreaker()
    {
        Ray ray = view.ScreenPointToRay(Input.mousePosition);

        int choice = -1;
        float nearest = float.PositiveInfinity;

        for (int i = 0; i < breakers.Length; i++)
        {
            if (breakers[i].hitbox.Raycast(
                    ray, out RaycastHit hit, 4f) &&
                hit.distance < nearest)
            {
                choice = i;
                nearest = hit.distance;
            }
        }

        if (choice >= 0)
            return choice;

        float score = float.PositiveInfinity;
        float padding = Screen.height * selectionPadding;

        for (int i = 0; i < breakers.Length; i++)
        {
            Rect rect = ScreenRect(breakers[i].hitbox.bounds);

            Rect expanded = Rect.MinMaxRect(
                rect.xMin - padding,
                rect.yMin - padding,
                rect.xMax + padding,
                rect.yMax + padding);

            if (!expanded.Contains(Input.mousePosition))
                continue;

            float distance = Vector2.Distance(
                rect.center, Input.mousePosition);

            if (distance < score)
            {
                choice = i;
                score = distance;
            }
        }

        return choice;
    }

    private Rect ScreenRect(Bounds bounds)
    {
        Vector2 min = new Vector2(
            float.PositiveInfinity, float.PositiveInfinity);

        Vector2 max = new Vector2(
            float.NegativeInfinity, float.NegativeInfinity);

        for (int i = 0; i < 8; i++)
        {
            Vector3 corner = bounds.center + Vector3.Scale(
                bounds.extents,
                new Vector3(
                    (i & 1) == 0 ? -1 : 1,
                    (i & 2) == 0 ? -1 : 1,
                    (i & 4) == 0 ? -1 : 1));

            Vector3 screen = view.WorldToScreenPoint(corner);

            if (screen.z <= 0f)
                return new Rect();

            min = Vector2.Min(min, screen);
            max = Vector2.Max(max, screen);
        }

        return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
    }

    private void UpdateUI()
    {
        guideText.text = showGuide
            ? diagramText
            : "TỦ ĐIỆN TẦNG 4\n" +
              "A: 401–404 | B: 405–408 | C: 409–412\n" +
              "Chuột trái: gạt\n" +
              "R: đọc hướng dẫn | Q: rời tủ";

        if (tripping)
        {
            focusText.text = "Tổng đang nhảy…";
        }
        else if (selected < 0)
        {
            focusText.text = "Đưa chuột lên một cầu dao.";
        }
        else
        {
            var b = breakers[selected];
            bool powered = main.on && b.on;

            focusText.text =
                b.label + " — tay gạt " + (b.on ? "ON" : "OFF") +
                "\n" + (powered ? "CÓ NGUỒN" : "MẤT NGUỒN") +
                "\nChuột trái: " + (b.on ? "tắt" : "bật");
        }

        if (hoverFrame == null)
            return;

        hoverFrame.gameObject.SetActive(selected >= 0);

        if (selected < 0)
            return;

        Rect rect = ScreenRect(breakers[selected].hitbox.bounds);

        RectTransform parent =
            hoverFrame.parent as RectTransform;

        RectTransformUtility.ScreenPointToLocalPointInRectangle(
            parent, rect.center, null, out Vector2 local);

        hoverFrame.anchoredPosition = local;

        var canvas = hoverFrame.GetComponentInParent<Canvas>();
        float scale = canvas != null ? canvas.scaleFactor : 1f;

        hoverFrame.sizeDelta =
            (rect.size + Vector2.one * 8f) / scale;
    }

    private IEnumerator TripMain()
    {
        tripping = true;
        stableTime = 0f;

        yield return PauseClock.WaitRealtime(0.35f);

        main.on = false;
        PlayClip(tripClip);

        Say(
            "Tổng lại nhảy… Mình phải ngắt các nhánh rồi thử từng nhánh.",
            4f);

        tripping = false;
    }

    private void CompletePuzzle()
    {
        Solved = true;
        ExitInspection();
        PlayClip(restoredClip);

        var p = Chapter2Progress.Instance;

        if (!EditorTest &&
            p != null &&
            p.Step == Chapter2Progress.StoryStep.GoToBasement)
        {
            p.CompletePowerRepair();
        }

        Say(
            "A và B giữ được rồi. Cứ cấp nhánh C là tổng lại nhảy… " +
            "Nhánh này có cả phòng 412. Mình phải báo chú Lộc.",
            7f);

        onSolved.Invoke();

        Debug.Log(
            "[CH2] Đã cấp lại điện A/B và cô lập C.",
            this);
    }

    public void ExitInspection()
    {
        if (!IsInspecting)
            return;

        IsInspecting = false;
        SetUI(false);

        if (inspectionLight != null)
            inspectionLight.enabled = false;

        if (originalBeam != null && inspectionLight != null)
            originalBeam.cullingMask = oldBeamMask;

        if (playerRenderers != null)
        {
            for (int i = 0; i < playerRenderers.Length; i++)
            {
                if (playerRenderers[i] == null)
                    continue;

                playerRenderers[i].shadowCastingMode = oldShadows[i];
                playerRenderers[i].enabled = oldRendererEnabled[i];
            }
        }

        if (view != null)
        {
            view.transform.localPosition = oldCameraLocalPosition;
            view.transform.localRotation = oldCameraLocalRotation;
            view.fieldOfView = oldFov;
        }

        var player = ApartmentSceneTraveller.Instance;

        if (player != null && !player.IsTravelling)
        {
            player.transform.SetPositionAndRotation(
                oldBodyPosition, oldBodyRotation);

            if (controller != null)
                controller.enabled = controllerWasOn;

            if (movement != null)
                movement.enabled = movementWasOn;

            if (look != null)
                look.enabled = lookWasOn;

            if (interactor != null)
                interactor.enabled = interactorWasOn;
        }

        if (!PauseMenuController.IsPaused)
        {
            Cursor.lockState = oldCursorLock;
            Cursor.visible = oldCursorVisible;
        }

        PlayerInteractor.ConsumeThisFrame();
    }

    private void SetUI(bool visible)
    {
        if (inspectionUI != null)
        {
            inspectionUI.alpha = visible ? 1f : 0f;
            inspectionUI.interactable = false;
            inspectionUI.blocksRaycasts = false;
        }

        if (hoverFrame != null)
            hoverFrame.gameObject.SetActive(false);
    }

    private void Say(string content, float duration)
    {
        if (OpeningGuidance.Instance != null)
        {
            OpeningGuidance.Instance.TryShowThought(
                content, duration, true);
        }
    }

    private void PlayClip(AudioClip clip)
    {
        if (clip != null)
            audioSource.PlayOneShot(clip);
    }

    private void OnDisable()
    {
        ExitInspection();
        WorldInteractionRegistry.Unregister(this);

        if (inspectHitbox != null)
            inspectHitbox.enabled = false;

        StopAllCoroutines();

        tripping = false;
        stableTime = 0f;
    }
}