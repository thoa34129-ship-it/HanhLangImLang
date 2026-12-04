using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// Quản lý 2 khung UI nhận vật phẩm:
///   Khung 1: Toast Banner (góc trên) - tự tắt sau vài giây
///   Khung 2: Inspect Modal (giữa màn hình) - người chơi bấm E để đóng
/// </summary>
public class ItemPickupUI : MonoBehaviour
{
    public static ItemPickupUI Instance { get; private set; }

    [Header("=== KHUNG 1: TOAST BANNER ===")]
    public GameObject toastPanel;
    public RawImage toastIcon;          // Raw Image để nhận Render Texture
    public TextMeshProUGUI toastTitle;
    public TextMeshProUGUI toastDesc;
    public float toastDuration = 4.0f;
    public float toastFadeDuration = 0.3f;

    [Header("=== KHUNG 2: INSPECT MODAL ===")]
    public GameObject inspectPanel;
    public RawImage inspectIcon;        // Raw Image để nhận Render Texture
    public TextMeshProUGUI inspectTitle;
    public TextMeshProUGUI inspectDesc;
    public KeyCode closeInspectKey = KeyCode.E;

    [Header("Âm thanh")]
    public AudioClip toastSound;
    public AudioClip inspectSound;

    private CanvasGroup toastCanvasGroup;
    private CanvasGroup inspectCanvasGroup;
    private Coroutine toastCoroutine;
    private bool isInspectOpen = false;

    private PlayerMovement playerMovement;
    private FirstPersonCamera playerLook;

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;

        AutoFindReferences();
    }

    void Start()
    {
        AutoFindReferences();

        if (toastPanel != null)
        {
            toastCanvasGroup = toastPanel.GetComponent<CanvasGroup>();
            if (toastCanvasGroup == null) toastCanvasGroup = toastPanel.AddComponent<CanvasGroup>();
            toastPanel.SetActive(false);
        }

        if (inspectPanel != null)
        {
            inspectCanvasGroup = inspectPanel.GetComponent<CanvasGroup>();
            if (inspectCanvasGroup == null) inspectCanvasGroup = inspectPanel.AddComponent<CanvasGroup>();
            inspectPanel.SetActive(false);
        }

        var playerObj = GameObject.Find("Player");
        if (playerObj != null)
        {
            playerMovement = playerObj.GetComponent<PlayerMovement>();
            playerLook = playerObj.GetComponentInChildren<FirstPersonCamera>();
        }
    }

    /// <summary>
    /// Tự động tìm các thành phần con nếu người dùng chưa kịp kéo thả trong Inspector
    /// </summary>
    public void AutoFindReferences()
    {
        if (toastPanel == null)
        {
            var t = transform.Find("Panel_Toast");
            if (t != null) toastPanel = t.gameObject;
        }

        if (toastPanel != null)
        {
            if (toastIcon == null)
            {
                var iconObj = toastPanel.transform.Find("Img_Icon");
                if (iconObj != null) toastIcon = iconObj.GetComponent<RawImage>();
                if (toastIcon == null) toastIcon = toastPanel.GetComponentInChildren<RawImage>(true);
            }

            if (toastTitle == null)
            {
                var tmps = toastPanel.GetComponentsInChildren<TextMeshProUGUI>(true);
                if (tmps.Length > 0) toastTitle = tmps[0];
                if (tmps.Length > 1) toastDesc = tmps[1];
            }
        }

        if (inspectPanel == null)
        {
            var ins = transform.Find("Panel_Inspect");
            if (ins != null) inspectPanel = ins.gameObject;
        }

        if (inspectPanel != null)
        {
            if (inspectIcon == null) inspectIcon = inspectPanel.GetComponentInChildren<RawImage>(true);
            if (inspectTitle == null)
            {
                var tmps = inspectPanel.GetComponentsInChildren<TextMeshProUGUI>(true);
                if (tmps.Length > 0) inspectTitle = tmps[0];
                if (tmps.Length > 1) inspectDesc = tmps[1];
            }
        }
    }

    void Update()
    {
        if (PauseMenuController.InputBlocked)
            return;
        if (isInspectOpen && (Input.GetKeyDown(closeInspectKey) || Input.GetKeyDown(KeyCode.Escape)))
            CloseInspect();
    }

    // ─────────────────────────────────────────────────────────
    // KHUNG 1: TOAST
    // ─────────────────────────────────────────────────────────
    public void ShowToast(string title, string desc = "", Texture texture = null)
    {
        AutoFindReferences();

        if (toastPanel == null)
        {
            Debug.LogWarning("[ItemPickupUI] toastPanel vẫn là null!");
            return;
        }

        if (toastCoroutine != null) StopCoroutine(toastCoroutine);
        toastCoroutine = StartCoroutine(RunToast(title, desc, texture));
        PlaySound(toastSound);
    }

    IEnumerator RunToast(string title, string desc, Texture texture)
    {
        if (toastTitle != null) toastTitle.text = title;
        if (toastDesc != null)
        {
            toastDesc.text = desc;
            toastDesc.gameObject.SetActive(!string.IsNullOrEmpty(desc));
        }
        if (toastIcon != null)
        {
            if (texture != null)
                toastIcon.texture = texture;
            toastIcon.gameObject.SetActive(true);
        }

        if (toastCanvasGroup == null && toastPanel != null)
        {
            toastCanvasGroup = toastPanel.GetComponent<CanvasGroup>();
            if (toastCanvasGroup == null) toastCanvasGroup = toastPanel.AddComponent<CanvasGroup>();
        }

        toastPanel.SetActive(true);

        if (toastCanvasGroup != null)
        {
            toastCanvasGroup.alpha = 0f;
            float elapsed = 0f;
            while (elapsed < toastFadeDuration)
            {
                elapsed += Time.deltaTime;
                toastCanvasGroup.alpha = Mathf.Clamp01(elapsed / toastFadeDuration);
                yield return null;
            }
            toastCanvasGroup.alpha = 1f;
        }

        yield return new WaitForSeconds(toastDuration);

        if (toastCanvasGroup != null)
        {
            float elapsed = 0f;
            while (elapsed < toastFadeDuration)
            {
                elapsed += Time.deltaTime;
                toastCanvasGroup.alpha = Mathf.Clamp01(1f - (elapsed / toastFadeDuration));
                yield return null;
            }
            toastCanvasGroup.alpha = 0f;
        }

        toastPanel.SetActive(false);
    }

    // ─────────────────────────────────────────────────────────
    // KHUNG 2: INSPECT MODAL
    // ─────────────────────────────────────────────────────────
    public void ShowInspect(string title, string desc = "", Texture texture = null)
    {
        AutoFindReferences();

        if (inspectPanel == null)
        {
            // Nếu chưa tạo inspectPanel, tự chuyển sang dùng toastPanel
            ShowToast(title, desc, texture);
            return;
        }

        if (isInspectOpen) return;

        if (inspectTitle != null) inspectTitle.text = title;
        if (inspectDesc != null) inspectDesc.text = desc;
        if (inspectIcon != null)
        {
            if (texture != null)
                inspectIcon.texture = texture;
            inspectIcon.gameObject.SetActive(true);
        }

        isInspectOpen = true;
        inspectPanel.SetActive(true);
        LockPlayer(true);
        PlaySound(inspectSound);

        if (inspectCanvasGroup != null)
            StartCoroutine(FadeCanvasGroup(inspectCanvasGroup, 0f, 1f, toastFadeDuration));
    }

    public void CloseInspect()
    {
        if (!isInspectOpen) return;
        StartCoroutine(CloseInspectRoutine());
    }

    IEnumerator CloseInspectRoutine()
    {
        if (inspectCanvasGroup != null)
            yield return StartCoroutine(FadeCanvasGroup(inspectCanvasGroup, 1f, 0f, toastFadeDuration));

        if (inspectPanel != null) inspectPanel.SetActive(false);
        isInspectOpen = false;
        LockPlayer(false);
    }

    public void PickupItem(string itemName, string shortDesc = "", Texture icon = null)
        => ShowToast(itemName, shortDesc, icon);

    public void ExamineItem(string itemName, string fullDesc = "", Texture icon = null)
        => ShowInspect(itemName, fullDesc, icon);

    IEnumerator FadeCanvasGroup(CanvasGroup cg, float from, float to, float duration)
    {
        if (cg == null) yield break;
        float elapsed = 0f;
        cg.alpha = from;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            cg.alpha = Mathf.Lerp(from, to, elapsed / duration);
            yield return null;
        }
        cg.alpha = to;
    }

    void LockPlayer(bool locked)
    {
        if (playerMovement != null) playerMovement.enabled = !locked;
        Cursor.lockState = locked ? CursorLockMode.None : CursorLockMode.Locked;
        Cursor.visible = locked;
    }

    void PlaySound(AudioClip clip)
    {
        if (clip == null) return;
        var cam = Camera.main;
        GameSettings.PlayEffectAt(clip, cam != null ? cam.transform.position : Vector3.zero);
    }
}