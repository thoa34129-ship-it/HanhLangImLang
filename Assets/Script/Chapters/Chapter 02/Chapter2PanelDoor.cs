using System.Collections;
using TMPro;
using UnityEngine;

[RequireComponent(typeof(BoxCollider))]
public class Chapter2PanelDoor : MonoBehaviour, IWorldInteraction
{
    [Header("Bản lề và tư thế mở")]
    [SerializeField] private Transform hinge;
    [SerializeField] private Vector3 openLocalPosition;
    [SerializeField] private Vector3 openLocalEuler;

    [Header("Tương tác")]
    [SerializeField, Min(0.1f)]
    private float interactDistance = 2f;

    [SerializeField, Min(0.05f)]
    private float moveDuration = 0.6f;

    [SerializeField] private bool testWithoutFlashlight;

    [Header("Âm thanh cửa tủ")]
    [SerializeField] private AudioSource doorAudio;
    [SerializeField] private AudioClip openClip;
    [SerializeField] private AudioClip closeClip;
    [SerializeField] private AudioClip scareClip;

    [Header("Chuyển chương")]
    [SerializeField] private CanvasGroup chapterTransition;
    [SerializeField] private TMP_Text chapterTransitionTitle;

    private AudioSource scareAudio;
    private float scareElapsed;
    private float doorMoveDuration;
    private bool scarePlayed;
    private bool scareThoughtShown;
    private float scareThoughtEndsAt;
    private Vector3 cabinetCenter;

    private BoxCollider hitbox;

    private Vector3 closedPosition;
    private Quaternion closedRotation;
    private Quaternion openRotation;

    private Vector3 moveFromPosition;
    private Quaternion moveFromRotation;
    private float moveElapsed;

    private bool wantsOpen;
    private bool turning;

    public bool IsOpen => wantsOpen && !turning;
    public bool IsMoving => turning;

    public int InteractionPriority => 150;

    public Vector3 InteractionPosition =>
        hitbox != null
            ? hitbox.bounds.center
            : transform.position;

    private void Awake()
    {
        hitbox = GetComponent<BoxCollider>();

        if (hinge == null)
        {
            Debug.LogError(
                "Chapter2PanelDoor: Chưa gắn Door_Hinge.",
                this);

            enabled = false;
            return;
        }

        // Cửa ở tư thế đóng khi bắt đầu Play.
        closedPosition = hinge.localPosition;
        closedRotation = hinge.localRotation;
        cabinetCenter = hitbox.bounds.center;

        openRotation = Quaternion.Euler(openLocalEuler);

        if (doorAudio != null)
        {
            doorAudio.playOnAwake = false;
            doorAudio.loop = false;
        }
    }

    private void OnEnable()
    {
        WorldInteractionRegistry.Register(this);
    }

    private void OnDisable()
    {
        WorldInteractionRegistry.Unregister(this);
        StopAllCoroutines();
        if (chapterTransition != null)
            chapterTransition.alpha = 0f;
    }

    private void Update()
    {
        if (PauseMenuController.InputBlocked)
            return;

        UpdatePanelScare();

        if (scarePlayed && IsOpen && !scareThoughtShown && CanSeeScaredPanel())
            TryShowScareThought();

        if (!turning)
            return;

        moveElapsed += Time.deltaTime;
        float progress = Mathf.Clamp01(moveElapsed / doorMoveDuration);
        float t = Mathf.SmoothStep(0f, 1f, progress);
        Vector3 targetPosition = wantsOpen
            ? openLocalPosition
            : closedPosition;

        Quaternion targetRotation = wantsOpen
            ? openRotation
            : closedRotation;

        hinge.localPosition = Vector3.Lerp(
            moveFromPosition, targetPosition, t);

        hinge.localRotation = Quaternion.Slerp(
            moveFromRotation, targetRotation, t);

        if (progress >= 1f)
        {
            hinge.localPosition = targetPosition;
            hinge.localRotation = targetRotation;

            turning = false;

            // Tiếng va chạm phát khi cửa đóng xong.
            if (!wantsOpen)
            {
                var story = Chapter2Progress.Instance;
                bool closingForScare = story != null &&
                    story.Step == Chapter2Progress.StoryStep.ClosePanelAfterScare;

                if (!closingForScare || scarePlayed)
                    PlayDoorSound(closeClip);

                if (closingForScare && story.FinishPanelScare())
                    StartCoroutine(ShowChapterTitleAfterScare());
            }
        }
    }

    public bool CanInteract()
    {
        if (hinge == null || hitbox == null || turning)
            return false;

        var progress = Chapter2Progress.Instance;
        if (progress != null &&
    progress.Step == Chapter2Progress.StoryStep.ClosePanelAfterScare &&
    !scarePlayed)
        {
            return false;
        }

        bool hasFlashlight =
            progress != null && progress.HasFlashlight;

        bool editorTest =
            Application.isEditor && testWithoutFlashlight;

        if (!hasFlashlight && !editorTest)
            return false;

        var player = ApartmentSceneTraveller.Instance;

        Camera view = player != null
            ? player.PlayerCamera
            : Camera.main;

        return view != null &&
               Physics.Raycast(
                   view.transform.position,
                   view.transform.forward,
                   out RaycastHit hit,
                   interactDistance,
                   Physics.DefaultRaycastLayers,
                   QueryTriggerInteraction.Collide) &&
               hit.collider == hitbox;
    }

    public string GetInteractionText()
    {
        return wantsOpen ? "Đóng cửa tủ điện" : "Mở tủ tầng 4";
    }

    public void Interact()
    {
        if (!CanInteract())
            return;

        if (scarePlayed && IsOpen)
            TryShowScareThought();

        BeginDoorMove(!wantsOpen, moveDuration);

        if (wantsOpen)
            PlayDoorSound(openClip);
    }

    private void BeginDoorMove(bool open, float duration)
    {
        moveFromPosition = hinge.localPosition;
        moveFromRotation = hinge.localRotation;
        moveElapsed = 0f;
        doorMoveDuration = Mathf.Max(0.05f, duration);
        wantsOpen = open;
        turning = true;
    }

    private void UpdatePanelScare()
    {
        var story = Chapter2Progress.Instance;
        if (story == null ||
            story.Step != Chapter2Progress.StoryStep.ClosePanelAfterScare)
        {
            scareElapsed = 0f;
            scarePlayed = false;
            scareThoughtShown = false;
            return;
        }

        if (scarePlayed || turning)
            return;

        scareElapsed += Time.deltaTime;

        if (scareElapsed < 0.65f)
            return;

        // Nếu Lâm để cửa mở lúc sửa điện, cửa văng về khung trước.
        if (wantsOpen)
        {
            BeginDoorMove(false, 0.25f);
            return;
        }

        scarePlayed = true;
        PlayScareSound();
        BeginDoorMove(true, 0.18f);
        story.MarkPanelScareHeard();
    }

    private bool CanSeeScaredPanel()
    {
        var player = ApartmentSceneTraveller.Instance;
        if (player == null || player.IsTravelling || player.PlayerCamera == null ||
            Chapter1Continue.IsLoading || Time.unscaledTime < player.NextInteractionTime)
            return false;

        Transform view = player.PlayerCamera.transform;
        return CanSeePoint(view, player.transform, cabinetCenter) ||
               CanSeePoint(view, player.transform, hitbox.bounds.center);
    }

    private bool CanSeePoint(Transform view, Transform player, Vector3 point)
    {
        Vector3 offset = point - view.position;
        float distance = offset.magnitude;
        if (distance <= 0.01f || distance > 8f)
            return false;

        Vector3 direction = offset / distance;
        if (Vector3.Dot(view.forward, direction) < 0.97f)
            return false;

        foreach (var hit in Physics.RaycastAll(view.position, direction, distance,
                     Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            Transform obstacle = hit.collider.transform;
            if (!obstacle.IsChildOf(player) && !obstacle.IsChildOf(hinge))
                return false;
        }

        return true;
    }

    private void TryShowScareThought()
    {
        if (scareThoughtShown)
            return;

        var guidance = OpeningGuidance.Instance;
        const float duration = 5f;
        if (guidance == null ||
            !guidance.TryShowThought("Tiếng rầm vừa rồi phát ra từ tủ điện à? Lúc sửa điện, cửa vẫn bình thường mà… Sao giờ lại bật mạnh thế?", duration))
            return;

        scareThoughtShown = true;
        scareThoughtEndsAt = Time.unscaledTime + duration;
    }

    private IEnumerator ShowChapterTitleAfterScare()
    {
        float remaining = scareThoughtEndsAt - Time.unscaledTime;
        if (remaining > 0f)
            yield return PauseClock.WaitRealtime(remaining);

        const string nextChapter = "Những căn hộ trống và bản thiết kế cũ";
        if (chapterTransition == null || chapterTransitionTitle == null)
        {
            var guidance = OpeningGuidance.Instance;
            if (guidance != null && guidance.TryShowThought(nextChapter, 4f, true))
                guidance.speakerText.text = "CHƯƠNG 3";
            yield break;
        }

        chapterTransitionTitle.text = "Hoàn thành Chương 2";
        chapterTransition.alpha = 1f;
        yield return PauseClock.WaitRealtime(2.5f);

        chapterTransitionTitle.text = $"Chương 3\n<size=72%>{nextChapter}</size>";
        yield return PauseClock.WaitRealtime(2f);
        chapterTransition.alpha = 0f;
        chapterTransitionTitle.text = "";
    }

    private void PlayScareSound()
    {
        var clip = scareClip != null ? scareClip : closeClip;
        if (doorAudio == null || clip == null)
            return;

        if (scareAudio == null)
        {
            scareAudio = doorAudio.gameObject.AddComponent<AudioSource>();
            scareAudio.playOnAwake = false;
            scareAudio.spatialBlend = 1f;
            scareAudio.rolloffMode = AudioRolloffMode.Logarithmic;
            scareAudio.maxDistance = Mathf.Max(5f, doorAudio.maxDistance);
            scareAudio.minDistance = 5f;
            scareAudio.dopplerLevel = 0f;
            scareAudio.volume = 0.8f;
        }

        scareAudio.outputAudioMixerGroup = doorAudio.outputAudioMixerGroup;
        scareAudio.PlayOneShot(clip);
    }

    private void PlayDoorSound(AudioClip clip)
    {
        if (doorAudio != null && clip != null)
            doorAudio.PlayOneShot(clip);
    }
}