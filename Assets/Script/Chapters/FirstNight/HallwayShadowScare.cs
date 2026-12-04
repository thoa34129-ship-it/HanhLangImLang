using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[DefaultExecutionOrder(50)]
[DisallowMultipleComponent]
public class HallwayShadowScare : MonoBehaviour
{
    [Header("Tham chiếu đang có")]
    public HallwayShadowReveal reveal;
    public GameObject shadowRoot;
    public Animator shadowAnimator;
    public Light[] hallLights;
    public CanvasGroup blackout;

    [Header("Nhịp cảnh")]
    [Min(0f)] public float stareTime = 1f;
    [Min(0.1f)] public float playerAdvanceDistance = 1.5f;
    [Range(0.15f, 0.6f)] public float blackoutDuration = 0.25f;

    [Header("Âm thanh riêng cho cảnh")]
    public AudioSource cueSource;
    public AudioSource behindSource;

    public AudioClip electricClip;
    public AudioClip scareClip;
    public AudioClip behindStepClip;

    [Range(0f, 1f)] public float electricVolume = 0.3f;
    [Range(0f, 1f)] public float scareVolume = 0.35f;
    [Range(0f, 1f)] public float behindVolume = 0.6f;

    [Header("Giảm tiếng nền trong cảnh — có thể để trống")]
    public AudioSource[] ambienceSources;
    [Range(0f, 1f)] public float ambienceMultiplier = 0.25f;

    public bool IsRunning { get; private set; }

    private bool completed;
    private bool warned;
    private Coroutine sequence;

    private PlayerMovement movement;
    private FirstPersonCamera look;
    private Transform previousLookTarget;
    private bool movementWasEnabled;
    private bool controlsLocked;

    private bool lightingCaptured;
    private bool[] lampEnabled;
    private float[] lampIntensity;

    private readonly Dictionary<Animator, bool> lampAnimators =
        new Dictionary<Animator, bool>();

    private readonly Dictionary<AudioSource, float> ambienceVolumes =
        new Dictionary<AudioSource, float>();

    private void Awake()
    {
        if (reveal == null)
            reveal = GetComponent<HallwayShadowReveal>();

        ClearBlackout();
    }

    private bool NightReady()
    {
        var progress = Chapter1Objectives.Instance;
        var player = ApartmentSceneTraveller.Instance;

        return progress != null &&
               progress.FirstNightStage == 3 &&
               player != null &&
               !player.IsTravelling &&
               !Chapter1Continue.IsLoading;
    }

    private void Update()
    {
        if (PauseMenuController.InputBlocked)
            return;
        if (completed || IsRunning ||
            Time.timeScale <= 0f || !NightReady() ||
            reveal == null || !reveal.HasNoticed ||
            shadowRoot == null ||
            !shadowRoot.activeInHierarchy)
            return;

        var dialogue = OpeningGuidance.Instance;

        if (dialogue == null ||
            NPCDialogue.AnyDialogueActive ||
            dialogue.BlocksWorldInteraction)
            return;

        if (!ValidateSetup() || !LockControls())
            return;

        IsRunning = true;
        sequence = StartCoroutine(PlaySequence());
    }

    private bool ValidateSetup()
    {
        bool valid =
            shadowAnimator != null &&
            reveal.shadowLookPoint != null &&
            blackout != null &&
            hallLights != null &&
            hallLights.Length > 0;

        if (valid)
        {
            foreach (Light lamp in hallLights)
            {
                if (lamp == null)
                    valid = false;
            }

            valid = valid &&
                shadowAnimator.HasState(
                    0, Animator.StringToHash("Base Layer.Idle"));
        }

        if (!valid && !warned)
        {
            warned = true;

            Debug.LogWarning(
                "HallwayShadowScare: kiểm tra Animator/Idle, " +
                "Shadow Look Point, Blackout và Hall Lights.",
                this);
        }

        return valid;
    }

    private bool LockControls()
    {
        var player = ApartmentSceneTraveller.Instance;

        movement = player.GetComponent<PlayerMovement>();
        look = player.GetComponentInChildren<FirstPersonCamera>();

        if (movement == null || look == null ||
            !movement.enabled || !look.enabled)
            return false;

        movementWasEnabled = movement.enabled;
        previousLookTarget = look.dialogueTarget;
        controlsLocked = true;

        movement.enabled = false;

        // Giữ camera nhìn người phụ nữ, không nhận xoay chuột.
        look.dialogueTarget = reveal.shadowLookPoint;

        Animator playerAnimator =
            player.GetComponentInChildren<Animator>();

        if (playerAnimator != null)
            playerAnimator.SetFloat("Speed", 0f);

        if (InteractionPromptUI.Instance != null)
            InteractionPromptUI.Instance.Hide();

        return true;
    }

    private void RestoreControls()
    {
        if (!controlsLocked)
            return;

        controlsLocked = false;

        if (look != null)
            look.dialogueTarget = previousLookTarget;

        var player = ApartmentSceneTraveller.Instance;

        if (player != null &&
            !player.IsTravelling &&
            movement != null)
        {
            movement.enabled = movementWasEnabled;
        }
    }

    private void Say(string content, float duration)
    {
        if (OpeningGuidance.Instance != null)
        {
            OpeningGuidance.Instance.TryShowThought(
                content, duration, true);
        }
    }

    private void PlayCue(AudioClip clip, float volume)
    {
        if (cueSource != null && clip != null)
            cueSource.PlayOneShot(clip, volume);
    }

    private void PlayBehindStep()
    {
        var player = ApartmentSceneTraveller.Instance;

        if (behindSource == null ||
            behindStepClip == null ||
            player == null ||
            player.PlayerCamera == null)
            return;

        Transform cameraTransform =
            player.PlayerCamera.transform;

        Vector3 forward = cameraTransform.forward;
        forward.y = 0f;

        if (forward.sqrMagnitude < 0.001f)
            forward = player.transform.forward;

        forward.Normalize();

        // Đặt nguồn âm ở sau vị trí nhìn hiện tại.
        // Không gắn nguồn này làm con của Camera.
        behindSource.transform.position =
            cameraTransform.position -
            forward * 1.2f -
            Vector3.up * 0.8f;

        behindSource.PlayOneShot(
            behindStepClip, behindVolume);
    }

    private void DuckAmbience()
    {
        ambienceVolumes.Clear();

        if (ambienceSources == null)
            return;

        foreach (AudioSource source in ambienceSources)
        {
            if (source == null ||
                source == cueSource ||
                source == behindSource ||
                ambienceVolumes.ContainsKey(source))
                continue;

            ambienceVolumes.Add(source, source.volume);
            source.volume *= ambienceMultiplier;
        }
    }

    private void CaptureLighting()
    {
        lampEnabled = new bool[hallLights.Length];
        lampIntensity = new float[hallLights.Length];
        lampAnimators.Clear();

        for (int i = 0; i < hallLights.Length; i++)
        {
            Light lamp = hallLights[i];

            lampEnabled[i] = lamp.enabled;
            lampIntensity[i] = lamp.intensity;

            Animator animator = lamp.GetComponent<Animator>();

            if (animator != null &&
                !lampAnimators.ContainsKey(animator))
            {
                lampAnimators.Add(animator, animator.enabled);
                animator.enabled = false;
            }
        }

        lightingCaptured = true;
    }

    private void SetHallLights(bool on)
    {
        for (int i = 0; i < hallLights.Length; i++)
        {
            if (hallLights[i] == null)
                continue;

            hallLights[i].enabled = on && lampEnabled[i];
            hallLights[i].intensity = lampIntensity[i];
        }
    }

    private void ClearBlackout()
    {
        if (blackout == null)
            return;

        blackout.alpha = 0f;
        blackout.interactable = false;
        blackout.blocksRaycasts = false;
    }

    private void RestoreEnvironment()
    {
        ClearBlackout();

        if (lightingCaptured)
        {
            for (int i = 0; i < hallLights.Length; i++)
            {
                if (hallLights[i] == null)
                    continue;

                hallLights[i].enabled = lampEnabled[i];
                hallLights[i].intensity = lampIntensity[i];
            }

            foreach (var pair in lampAnimators)
            {
                if (pair.Key != null)
                    pair.Key.enabled = pair.Value;
            }

            lampAnimators.Clear();
            lightingCaptured = false;
        }

        foreach (var pair in ambienceVolumes)
        {
            if (pair.Key != null)
                pair.Key.volume = pair.Value;
        }

        ambienceVolumes.Clear();
    }

    private IEnumerator PlaySequence()
    {
        bool done = false;

        try
        {
            shadowAnimator.applyRootMotion = false;
            shadowAnimator.Play("Base Layer.Idle", 0, 0f);

            DuckAmbience();

            // Bỏ câu nhận xét cũ để nhường chỗ cho cảnh này.
            OpeningGuidance.Instance.HideCue();
            Chapter1Objectives.Instance.SetGuidance("");

            yield return new WaitForSeconds(stareTime);

            if (!NightReady())
                yield break;

            Say("Chị ơi…?", 1.3f);
            yield return new WaitForSeconds(1.3f);

            // Cô ấy không trả lời.
            yield return new WaitForSeconds(0.7f);

            if (!NightReady())
                yield break;

            var player = ApartmentSceneTraveller.Instance;
            Vector3 start = player.transform.position;

            Vector3 direction =
                shadowRoot.transform.position - start;

            direction.y = 0f;

            if (direction.sqrMagnitude < 0.01f)
                yield break;

            direction.Normalize();

            RestoreControls();

            Chapter1Objectives.Instance.SetGuidance(
                "Tiến lại gần người phụ nữ.");

            // Người chơi phải tự bước về phía cô ấy.
            while (true)
            {
                if (!NightReady())
                    yield break;

                Vector3 offset =
                    player.transform.position - start;

                offset.y = 0f;

                if (Time.timeScale > 0f &&
                    Vector3.Dot(offset, direction) >=
                    playerAdvanceDistance)
                    break;

                yield return null;
            }

            Chapter1Objectives.Instance.SetGuidance("");
            CaptureLighting();

            // Lần chớp thứ nhất: người phụ nữ vẫn còn.
            PlayCue(electricClip, electricVolume);
            SetHallLights(false);
            blackout.alpha = 1f;

            yield return new WaitForSeconds(0.08f);

            SetHallLights(true);
            blackout.alpha = 0f;

            yield return new WaitForSeconds(0.12f);

            if (!NightReady())
                yield break;

            // Lần tắt thứ hai: ẩn người phụ nữ trong bóng tối.
            PlayCue(electricClip, electricVolume);
            SetHallLights(false);
            blackout.alpha = 1f;

            yield return null;

            shadowRoot.SetActive(false);

            yield return new WaitForSeconds(blackoutDuration);

            if (!NightReady())
                yield break;

            // Sáng lại: cuối hành lang đã trống.
            SetHallLights(true);
            blackout.alpha = 0f;

            PlayCue(scareClip, scareVolume);
            Say("Ơ… đâu rồi?!", 1f);

            yield return new WaitForSeconds(0.3f);

            if (!NightReady())
                yield break;

            // Người chơi vẫn được quay đầu và di chuyển.
            PlayBehindStep();

            yield return new WaitForSeconds(0.7f);

            Say("Ai đấy?!", 1.2f);
            yield return new WaitForSeconds(1.8f);

            if (!NightReady())
                yield break;

            Say("Không… về phòng đã. Đóng cửa lại.", 2.5f);
            yield return new WaitForSeconds(2.5f);

            if (!NightReady())
                yield break;

            done = true;
        }
        finally
        {
            RestoreControls();
            RestoreEnvironment();

            IsRunning = false;
            sequence = null;

            if (!done && shadowRoot != null && NightReady())
                shadowRoot.SetActive(true);
        }

        if (!done)
            yield break;

        completed = true;

        // Giữ liên kết với nhiệm vụ và checkpoint Chapter 1.
        Chapter1Objectives.Instance.CompleteHallwayEncounter();

        Debug.Log(
            "Đã hoàn thành cảnh bóng người; trở về phòng 403.",
            this);
    }

    private void OnDisable()
    {
        if (sequence != null)
            StopCoroutine(sequence);

        sequence = null;

        RestoreControls();
        RestoreEnvironment();

        if (cueSource != null)
            cueSource.Stop();

        if (behindSource != null)
            behindSource.Stop();

        IsRunning = false;
    }
}