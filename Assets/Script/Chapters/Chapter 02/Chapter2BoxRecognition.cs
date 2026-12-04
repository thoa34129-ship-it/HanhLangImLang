using System.Collections;
using UnityEngine;

// Put on GalinaBoxInteraction alongside Chapter2BoxPull.
// Only the existing room-412 label triggers this; no navigation marker is added.
[DefaultExecutionOrder(400)]
[DisallowMultipleComponent]
[RequireComponent(typeof(Chapter2BoxPull))]
public class Chapter2BoxRecognition : MonoBehaviour
{
    public static Chapter2BoxRecognition Active { get; private set; }

    [Header("Existing label on the carton")]
    public Transform labelTarget;
    [Min(0.5f)] public float recognitionDistance = 2f;
    [Min(0.1f)] public float lookHoldTime = 0.6f;
    [Range(3f, 30f)] public float lookAngle = 12f;
    [TextArea(2, 5)]
    public string recognitionText =
        "Đồ của phòng 412… Có khi còn thông tin về người phụ nữ đó.";

    public bool Recognized
    {
        get
        {
            if (recognized || (pull != null && pull.IsPulledOut))
                return true;

            var progress = Chapter2Progress.Instance;

            return progress != null &&
                (progress.GalinaBoxPulledOut ||
                 progress.Step == Chapter2Progress.StoryStep.AskLocAboutGalina ||
                 progress.Step == Chapter2Progress.StoryStep.ReturnToGalinaBox);
        }
    }

    private Chapter2BoxPull pull;
    private Chapter2EvidenceBox box;
    private Renderer labelRenderer;
    private TMPro.TMP_Text labelText;
    private PlayerMovement movement;
    private FirstPersonCamera look;
    private OpeningGuidance guidance;
    private bool movementWasEnabled, lookWasEnabled;
    private bool recognized, showing, ownsCue;
    private float lookingTime;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetSession() { Active = null; }

    private void Awake()
    {
        pull = GetComponent<Chapter2BoxPull>();
        box = GetComponent<Chapter2EvidenceBox>();
        if (labelTarget == null && pull != null) labelTarget = pull.labelRoot;
        if (labelTarget != null)
        {
            labelRenderer = labelTarget.GetComponentInChildren<Renderer>();
            labelText = labelTarget.GetComponentInChildren<TMPro.TMP_Text>();
        }
        else Debug.LogWarning("Box recognition: assign Label_Galina_412 to Label Target.", this);
    }

    private void Update()
    {
        if (showing) return;
        Camera view;
        ApartmentSceneTraveller player;
        if (Recognized || !CanObserve(out player, out view) || !LookingAtLabel(player, view))
        {
            lookingTime = 0f;
            return;
        }

        lookingTime += Time.deltaTime;
        if (lookingTime < Mathf.Max(0.1f, lookHoldTime)) return;
        lookingTime = 0f;
        StartCoroutine(RecognizeLabel());
    }

    private bool CanObserve(out ApartmentSceneTraveller player, out Camera view)
    {
        player = ApartmentSceneTraveller.Instance;
        view = player != null ? player.PlayerCamera : null;
        guidance = OpeningGuidance.Instance;
        if (Active != null || pull == null || pull.IsMoving || labelTarget == null ||
            PauseMenuController.InputBlocked || Time.timeScale <= 0f ||
            NPCDialogue.AnyDialogueActive || Chapter2LedgerReader.AnyReading ||
            Chapter2ResidentRecordReader.Active != null || Chapter1Continue.IsLoading ||
            player == null || player.IsTravelling || view == null || guidance == null ||
            guidance.BlocksWorldInteraction || Cursor.lockState != CursorLockMode.Locked)
            return false;

        var p = Chapter2Progress.Instance;
        bool storyReady = p != null && p.HasRestoredFloorPower && p.HasHeardBasementNoise &&
            p.Step == Chapter2Progress.StoryStep.InvestigateBasementNoise;
        bool editorTest = Application.isEditor && box != null && box.testWithoutStory;
        if (!storyReady && !editorTest) return false;
        movement = player.GetComponent<PlayerMovement>();
        look = player.GetComponentInChildren<FirstPersonCamera>(true);
        return movement != null && movement.enabled && look != null && look.enabled;
    }

    private bool LookingAtLabel(ApartmentSceneTraveller player, Camera view)
    {
        if (!labelTarget.gameObject.activeInHierarchy ||
            (labelRenderer != null && !labelRenderer.enabled)) return false;
        Vector3 target = labelRenderer != null ? labelRenderer.bounds.center : labelTarget.position;
        Vector3 delta = target - view.transform.position;
        float distance = delta.magnitude;
        if (distance < 0.01f || distance > recognitionDistance) return false;
        if (Vector3.Dot(view.transform.forward, delta / distance) <
            Mathf.Cos(lookAngle * Mathf.Deg2Rad)) return false;
        // The printed TMP face must be on the observer's side of the carton.
        if (labelText != null &&
            Vector3.Dot(-labelText.transform.forward, -delta / distance) <= 0f) return false;

        foreach (var hit in Physics.RaycastAll(view.transform.position, delta / distance,
            distance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            Transform t = hit.collider.transform;
            if (t.IsChildOf(player.transform) || t.IsChildOf(transform) ||
                t.IsChildOf(labelTarget)) continue;
            if (pull.boxBody != null && t.IsChildOf(pull.boxBody)) continue;
            return false;
        }
        return true;
    }

    private IEnumerator RecognizeLabel()
    {
        // Replace the earlier short "noise by the shelf" thought when we find the label.
        // CanObserve has already excluded NPC/intro conversations.
        if (string.IsNullOrWhiteSpace(recognitionText)) yield break;
        showing = true;
        Active = this;
        movementWasEnabled = movement.enabled;
        lookWasEnabled = look.enabled;
        movement.enabled = false;
        look.enabled = false;
        guidance.HideCue();
        PlayerInteractor.ConsumeThisFrame();
        bool shown = false;
        yield return Chapter2EvidenceReadingCue.Show(guidance, recognitionText,
            owned => { ownsCue = owned; if (owned) shown = true; });
        recognized = shown && guidance != null && guidance.isActiveAndEnabled;

        bool advanceStory = recognized &&
            !(Application.isEditor && box != null && box.testWithoutStory);

        ReleaseControls();

        if (advanceStory && Chapter2Progress.Instance != null)
            Chapter2Progress.Instance.BeginGalinaInquiry();
    }

    private void OnDisable()
    {
        lookingTime = 0f;
        if (!showing) return;
        StopAllCoroutines();
        ReleaseControls();
    }

    private void ReleaseControls()
    {
        if (ownsCue && guidance != null) guidance.HideCue();
        ownsCue = false;
        if (movement != null) movement.enabled = movementWasEnabled;
        if (look != null) look.enabled = lookWasEnabled;
        showing = false;
        if (Active == this) Active = null;
        PlayerInteractor.ConsumeThisFrame();
    }
}
