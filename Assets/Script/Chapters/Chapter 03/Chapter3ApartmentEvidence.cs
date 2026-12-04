using System.Collections;
using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(BoxCollider))]
public sealed class Chapter3ApartmentEvidence : MonoBehaviour, IWorldInteraction
{
    public enum Evidence { AnyaLetter, MikhailTape }

    public Evidence evidence;
    [TextArea(4, 9)] public string content;
    public AudioSource source;
    public AudioClip sound;
    public AudioClip recording;

    [Header("Máy cassette căn 408")]
    public Chapter3CassetteLoading cassetteLoading;

    [Header("Thư Anya – giấy và vật liệu chữ Nga")]
    public MeshFilter letterSheet;
    public Material letterMaterial;

    private BoxCollider hitbox;
    private OpeningGuidance guidance;
    private PlayerMovement movement;
    private FirstPersonCamera look;
    private bool running;
    private bool ownsCue;
    private int advanceFrame = -1;
    private Mesh mappedLetterMesh;
    private Camera readingCamera;
    private Vector3 letterDeskPosition;
    private Quaternion letterDeskRotation;
    private PlayerLedgerLeftHandPose leftHand;
    private Transform grip;
    private Light readingLight;
    private bool holdingLetter;
    private bool letterAwayFromDesk;

    public int InteractionPriority => 150;
    private Collider CurrentHitbox => evidence == Evidence.MikhailTape && cassetteLoading != null && cassetteLoading.MustPickUp
        ? cassetteLoading.tapePickupHitbox : hitbox;

    public Vector3 InteractionPosition => CurrentHitbox != null ? CurrentHitbox.bounds.center : transform.position;

    private void Awake()
    {
        hitbox = GetComponent<BoxCollider>();
        if (evidence != Evidence.AnyaLetter || letterSheet == null || letterMaterial == null ||
            letterSheet.sharedMesh == null || !letterSheet.sharedMesh.isReadable)
            return;

        mappedLetterMesh = Instantiate(letterSheet.sharedMesh);
        mappedLetterMesh.name = "Anya Letter UV";
        var vertices = mappedLetterMesh.vertices;
        var bounds = mappedLetterMesh.bounds;
        var uv = new Vector2[vertices.Length];
        for (int i = 0; i < vertices.Length; i++)
            uv[i] = new Vector2(Mathf.InverseLerp(bounds.min.x, bounds.max.x, vertices[i].x),
                Mathf.InverseLerp(bounds.min.z, bounds.max.z, vertices[i].z));
        mappedLetterMesh.uv = uv;
        letterSheet.sharedMesh = mappedLetterMesh;
        letterSheet.GetComponent<MeshRenderer>().sharedMaterial = letterMaterial;

        foreach (Transform part in letterSheet.transform.parent)
            if (part.name.StartsWith("405_Ink_", System.StringComparison.Ordinal))
                part.gameObject.SetActive(false);
    }
    private void OnEnable() => WorldInteractionRegistry.Register(this);

    private void Update()
    {
        if (running && ownsCue && !PauseMenuController.InputBlocked &&
            (Input.GetKeyDown(KeyCode.E) || Input.GetKeyDown(KeyCode.Space)))
            RequestAdvance();
    }

    private void RequestAdvance() => advanceFrame = Time.frameCount;

    private bool TakeAdvance()
    {
        bool requested = advanceFrame >= 0 && advanceFrame >= Time.frameCount - 1;
        advanceFrame = -1;
        return requested;
    }
    private void OnDisable()
    {
        WorldInteractionRegistry.Unregister(this);
        StopAllCoroutines();
        if (cassetteLoading != null) cassetteLoading.ReturnUnseatedTape();
        ReleaseControls();
    }

    private void OnDestroy()
    {
        if (mappedLetterMesh != null) Destroy(mappedLetterMesh);
    }

    private void LateUpdate()
    {
        if (holdingLetter && readingCamera != null && letterSheet != null)
            SetLetterPose(1f);
    }

    public string GetInteractionText()
    {
        if (evidence == Evidence.AnyaLetter) return "Cầm lá thư chưa gửi";
        if (cassetteLoading == null || cassetteLoading.Inserted) return "Phát băng cassette";
        return cassetteLoading.MustPickUp ? "Nhặt băng cassette" : "Lắp băng vào máy";
    }

    public bool CanInteract()
    {
        var progress = Chapter2Progress.Instance;
        var player = ApartmentSceneTraveller.Instance;
        if (running || progress == null || !progress.HasMaintenanceKeys ||
            string.IsNullOrWhiteSpace(content) || PauseMenuController.InputBlocked || NPCDialogue.AnyDialogueActive)
            return false;

        if (evidence == Evidence.AnyaLetter)
            return mappedLetterMesh != null && LookingAt(player, hitbox, 2f);

        return progress.CanEnterApartment408 &&
            (cassetteLoading == null || (cassetteLoading.IsConfigured && source != null && recording != null)) &&
            LookingAt(player, CurrentHitbox, 2f);
    }

    internal static bool LookingAt(ApartmentSceneTraveller player, Collider target, float distance)
    {
        if (player == null || player.IsTravelling || Time.unscaledTime < player.NextInteractionTime ||
            player.PlayerCamera == null || target == null || !target.enabled) return false;
        Transform view = player.PlayerCamera.transform;
        if (target.bounds.SqrDistance(view.position) > distance * distance) return false;
        var ray = new Ray(view.position, view.forward);
        if (!target.Raycast(ray, out RaycastHit hit, distance)) return false;
        return !Physics.Raycast(ray, out RaycastHit obstruction, hit.distance - .005f,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) || obstruction.collider == target;
    }

    public void Interact()
    {
        if (!CanInteract() || OpeningGuidance.Instance == null) return;
        var player = ApartmentSceneTraveller.Instance;
        if (evidence == Evidence.MikhailTape && cassetteLoading != null && cassetteLoading.MustPickUp)
        {
            cassetteLoading.PickUp(player);
            return;
        }
        movement = player.GetComponent<PlayerMovement>();
        look = player.GetComponentInChildren<FirstPersonCamera>(true);
        if (movement == null || !movement.enabled || look == null || !look.enabled) return;
        readingCamera = player.PlayerCamera;
        StartCoroutine(PlayEvidence());
    }

    private IEnumerator PlayEvidence()
    {
        running = true;
        guidance = OpeningGuidance.Instance;
        movement.enabled = false;
        look.enabled = false;

        GameSettings.Route(source, GameSettings.Channel.Effects);
        bool readingLetter = evidence == Evidence.AnyaLetter;
        if (!readingLetter && cassetteLoading != null)
        {
            yield return cassetteLoading.LoadAndStart(source, sound);
            if (guidance != null) guidance.HideCue();
        }
        else if (source != null && sound != null)
            source.PlayOneShot(sound, .65f);
        if (source != null && recording != null)
        {
            if (cassetteLoading == null)
                yield return new WaitForSecondsRealtime(.24f);
            source.PlayOneShot(recording, .9f);
        }

        if (readingLetter)
        {
            PrepareLetter();
            yield return MoveLetter(true);
            holdingLetter = true;
            float delay = .45f;
            while (delay > 0f)
            {
                if (!PauseMenuController.InputBlocked) delay -= Time.deltaTime;
                yield return null;
            }
        }

        bool opened = false;
        yield return Chapter2EvidenceReadingCue.Show(guidance, content, own =>
        {
            ownsCue = own;
            opened |= own;
        }, readingLetter ? "THƯ CỦA ANYA · BẢN DỊCH" : "BĂNG GHI ÂM", TakeAdvance);

        if (readingLetter)
        {
            holdingLetter = false;
            yield return MoveLetter(false);
        }

        var progress = Chapter2Progress.Instance;
        if (opened && progress != null)
        {
            if (evidence == Evidence.AnyaLetter)
                progress.FinishAnyaLetter();
            else
                progress.FinishMikhailTape();
        }

        ReleaseControls();
        PlayerInteractor.ConsumeThisFrame();
    }

    private void PrepareLetter()
    {
        var sheet = letterSheet.transform;
        letterDeskPosition = sheet.localPosition;
        letterDeskRotation = sheet.localRotation;
        letterAwayFromDesk = true;

        var bounds = mappedLetterMesh.bounds;
        grip = new GameObject("Anya Letter Left Grip").transform;
        grip.SetParent(sheet, false);
        grip.localPosition = new Vector3(bounds.min.x + .024f, bounds.center.y - .024f, bounds.min.z + .048f);
        grip.localRotation = Quaternion.LookRotation(Vector3.left, Vector3.up);

        var player = ApartmentSceneTraveller.Instance;
        leftHand = player.GetComponent<PlayerLedgerLeftHandPose>();
        if (leftHand == null) leftHand = player.gameObject.AddComponent<PlayerLedgerLeftHandPose>();
        leftHand.SetTarget(grip);

        readingLight = new GameObject("Anya Letter Reading Light").AddComponent<Light>();
        readingLight.transform.SetParent(readingCamera.transform, false);
        readingLight.transform.localPosition = new Vector3(-.14f, .08f, .22f);
        readingLight.type = LightType.Point;
        readingLight.range = .52f;
        readingLight.intensity = 0f;
        readingLight.shadows = LightShadows.None;
    }

    private IEnumerator MoveLetter(bool lift)
    {
        float elapsed = 0f;
        const float duration = .36f;
        while (elapsed < duration)
        {
            if (!PauseMenuController.InputBlocked)
            {
                elapsed += Time.deltaTime;
                float progress = Mathf.SmoothStep(0f, 1f, elapsed / duration);
                SetLetterPose(lift ? progress : 1f - progress);
            }
            yield return null;
        }
        SetLetterPose(lift ? 1f : 0f);
    }

    private void SetLetterPose(float amount)
    {
        var sheet = letterSheet.transform;
        var parent = sheet.parent;
        var view = readingCamera.transform;
        var rotation = Quaternion.LookRotation(view.up, -view.forward);
        var center = view.position + view.forward * .47f + view.up * .025f - view.right * .035f;
        var held = center - rotation * Vector3.Scale(mappedLetterMesh.bounds.center, sheet.lossyScale);
        sheet.SetPositionAndRotation(Vector3.Lerp(parent.TransformPoint(letterDeskPosition), held, amount),
            Quaternion.Slerp(parent.rotation * letterDeskRotation, rotation, amount));
        if (readingLight != null) readingLight.intensity = .8f * amount;
    }

    private void ReleaseControls()
    {
        if (!running) return;
        if (ownsCue && guidance != null) guidance.HideCue();
        if (letterAwayFromDesk && letterSheet != null)
            letterSheet.transform.SetLocalPositionAndRotation(letterDeskPosition, letterDeskRotation);
        holdingLetter = letterAwayFromDesk = false;
        if (leftHand != null) leftHand.SetTarget(null);
        if (grip != null) Destroy(grip.gameObject);
        if (readingLight != null) Destroy(readingLight.gameObject);
        readingCamera = null;
        if (source != null)
        {
            source.Stop();
            GameSettings.Route(source, GameSettings.Channel.Effects);
        }
        if (movement != null) movement.enabled = true;
        if (look != null) look.enabled = true;
        guidance = null;
        advanceFrame = -1;
        ownsCue = running = false;
    }
}
