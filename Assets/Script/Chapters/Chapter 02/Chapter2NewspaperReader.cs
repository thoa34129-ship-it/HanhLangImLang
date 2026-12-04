using System.Collections;
using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(BoxCollider))]
public class Chapter2NewspaperReader : MonoBehaviour, IWorldInteraction
{
    [Header("Drawer and newspaper")]
    public Chapter2FilingDrawer drawer;
    public GameObject newspaperModel;
    public AnimationClip unfold;
    public AnimationClip fold;
    [Min(0.1f)] public float interactDistance = 2f;

    [Header("Held pose")]
    public Vector3 readingPosition = new Vector3(0f, 0.02f, 0.55f);
    public Vector3 readingEuler = new Vector3(343.411f, 176.412f, 0.965f);
    public Vector3 modelReadingCenter = new Vector3(-0.17334f, -0.34647f, 1.20222f);
    [Min(0.01f)] public float readingScale = 0.15f;
    [Min(0.05f)] public float liftDuration = 0.45f;
    [Range(0f, 1f)] public float readingLightIntensity = 0.45f;

    [Header("Vietnamese text")]
    [TextArea(3, 7)]
    public string article = "Báo Velarsk, 17/11/1999. " +
        "Cảnh sát nhận được trình báo mất tích về Mikhail S., cư dân căn hộ 408. " +
        "Hiện chưa rõ ông ở đâu.";
    [TextArea(2, 5)]
    public string afterRead = "Hồ sơ ghi ông ấy chuyển đi. Vậy vì sao lại có người báo " +
        "ông ấy mất tích? Thử xem hồ sơ của Anya trong sổ.";

    private BoxCollider hitbox;
    private Transform view;
    private PlayerMovement movement;
    private FirstPersonCamera look;
    private OpeningGuidance guidance;
    private GameObject held;
    private Light readingLight;
    private bool ownsCue;
    private bool reading;
    private bool holdingAtCamera;

    public int InteractionPriority => 175;
    public Vector3 InteractionPosition => hitbox != null ? hitbox.bounds.center : transform.position;
    public string GetInteractionText() => "Đọc mẩu báo cũ";

    private void Awake()
    {
        hitbox = GetComponent<BoxCollider>();
        hitbox.isTrigger = true;
    }

    private void OnEnable() => WorldInteractionRegistry.Register(this);

    private void OnDisable()
    {
        WorldInteractionRegistry.Unregister(this);
        StopAllCoroutines();
        FinishReading();
    }

    public bool CanInteract()
    {
        var player = ApartmentSceneTraveller.Instance;
        var progress = Chapter2Progress.Instance;
        if (reading || player == null || player.IsTravelling || player.PlayerCamera == null ||
            progress == null || !progress.HasReadResidentRecord406 ||
            drawer == null || !drawer.IsOpen || newspaperModel == null ||
            !newspaperModel.transform.IsChildOf(transform) || newspaperModel == gameObject ||
            !newspaperModel.activeInHierarchy || unfold == null || fold == null ||
            hitbox == null || !hitbox.enabled || NPCDialogue.AnyDialogueActive ||
            PauseMenuController.InputBlocked || Time.timeScale <= 0f)
            return false;

        var camera = player.PlayerCamera.transform;
        var ray = new Ray(camera.position, camera.forward);
        if (!hitbox.Raycast(ray, out RaycastHit target, interactDistance)) return false;

        foreach (var blocker in Physics.RaycastAll(ray, target.distance + 0.001f,
                     Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            var obstacle = blocker.collider.transform;
            if (obstacle.IsChildOf(player.transform) || obstacle.IsChildOf(transform)) continue;
            if (blocker.distance + 0.005f < target.distance) return false;
        }
        return true;
    }

    public void Interact()
    {
        if (!CanInteract()) return;
        var player = ApartmentSceneTraveller.Instance;
        guidance = OpeningGuidance.Instance;
        movement = player.GetComponent<PlayerMovement>();
        look = player.GetComponentInChildren<FirstPersonCamera>(true);
        if (guidance == null || !guidance.isActiveAndEnabled ||
            movement == null || !movement.enabled || look == null || !look.enabled)
            return;

        view = player.PlayerCamera.transform;
        reading = true;
        movement.enabled = false;
        look.enabled = false;
        PlayerInteractor.ConsumeThisFrame();
        StartCoroutine(ReadNewspaper());
    }

    private IEnumerator ReadNewspaper()
    {
        Transform home = newspaperModel.transform;
        var homePose = new Pose(home.position, home.rotation);
        Vector3 homeScale = home.lossyScale;
        held = Instantiate(newspaperModel, homePose.position, homePose.rotation);
        held.transform.localScale = homeScale;
        foreach (var animator in held.GetComponentsInChildren<Animator>(true)) animator.enabled = false;
        foreach (var animation in held.GetComponentsInChildren<Animation>(true)) animation.enabled = false;
        foreach (var collider in held.GetComponentsInChildren<Collider>(true)) collider.enabled = false;
        foreach (var part in held.GetComponentsInChildren<Transform>(true)) part.gameObject.layer = 2;
        newspaperModel.SetActive(false);
        unfold.SampleAnimation(held, 0f);
        CreateReadingLight();

        yield return MoveHeld(GetReadingPose(), Vector3.one * readingScale);
        holdingAtCamera = true;
        yield return PlayOnce(unfold);

        bool shown = false;
        yield return Chapter2EvidenceReadingCue.Show(guidance, article,
            owned => { ownsCue = owned; shown |= owned; }, "MẨU BÁO CŨ");
        bool readArticle = shown && guidance != null && guidance.isActiveAndEnabled;

        yield return PlayOnce(fold);
        holdingAtCamera = false;
        yield return MoveHeld(homePose, homeScale);
        RestoreWorldModel();

        var progress = Chapter2Progress.Instance;
        if (readArticle && progress != null &&
            progress.Step == Chapter2Progress.StoryStep.FindSergeiEvidence)
        {
            yield return Chapter2EvidenceReadingCue.Show(guidance, afterRead,
                owned => ownsCue = owned);
            if (guidance != null && guidance.isActiveAndEnabled)
                progress.MarkMikhailNewspaperRead();
        }
        FinishReading();
    }

    private Pose GetReadingPose()
    {
        Quaternion rotation = view.rotation * Quaternion.Euler(readingEuler);
        Vector3 center = view.position + view.right * readingPosition.x +
            view.up * readingPosition.y + view.forward * readingPosition.z;
        return new Pose(center - rotation * (modelReadingCenter * readingScale), rotation);
    }

    private IEnumerator MoveHeld(Pose destination, Vector3 scale)
    {
        Transform model = held.transform;
        Vector3 position = model.position;
        Quaternion rotation = model.rotation;
        Vector3 startScale = model.localScale;
        float duration = Mathf.Max(0.05f, liftDuration);
        float elapsed = 0f;
        while (elapsed < duration)
        {
            if (!PauseMenuController.InputBlocked)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / duration));
                model.SetPositionAndRotation(Vector3.Lerp(position, destination.position, t),
                    Quaternion.Slerp(rotation, destination.rotation, t));
                model.localScale = Vector3.Lerp(startScale, scale, t);
            }
            yield return null;
        }
        model.SetPositionAndRotation(destination.position, destination.rotation);
        model.localScale = scale;
    }

    private IEnumerator PlayOnce(AnimationClip clip)
    {
        // The imported clips have Loop Time enabled. Sample just inside the end to retain the last pose.
        float end = Mathf.Max(0f, clip.length - 0.001f);
        float time = 0f;
        clip.SampleAnimation(held, time);
        while (time < end)
        {
            yield return null;
            if (PauseMenuController.InputBlocked) continue;
            time = Mathf.Min(end, time + Time.deltaTime);
            clip.SampleAnimation(held, time);
        }
    }

    private void CreateReadingLight()
    {
        if (readingLightIntensity <= 0f) return;
        readingLight = new GameObject("Newspaper_ReadingLight").AddComponent<Light>();
        readingLight.transform.SetParent(held.transform, false);
        readingLight.type = LightType.Point;
        readingLight.intensity = readingLightIntensity;
        readingLight.range = 0.7f;
        readingLight.color = new Color(1f, 0.94f, 0.83f);
        readingLight.cullingMask = 1 << 2;
        readingLight.shadows = LightShadows.None;
    }

    private void LateUpdate()
    {
        if (!reading || held == null || view == null) return;
        if (holdingAtCamera)
        {
            Pose pose = GetReadingPose();
            held.transform.SetPositionAndRotation(pose.position, pose.rotation);
        }
        if (readingLight != null)
            readingLight.transform.position = view.position + view.forward * 0.36f + view.up * 0.11f;
    }

    private void RestoreWorldModel()
    {
        if (held != null) Destroy(held);
        held = null;
        readingLight = null;
        if (newspaperModel != null) newspaperModel.SetActive(true);
    }

    private void FinishReading()
    {
        if (!reading) return;
        if (ownsCue && guidance != null) guidance.HideCue();
        ownsCue = false;
        holdingAtCamera = false;
        RestoreWorldModel();
        if (movement != null) movement.enabled = true;
        if (look != null) look.enabled = true;
        reading = false;
        PlayerInteractor.ConsumeThisFrame();
    }
}
