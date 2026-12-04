using System.Collections;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class Chapter3CassetteLoading : MonoBehaviour
{
    public Transform tapeVisual;
    public BoxCollider tapePickupHitbox;
    public Transform tapeSlot;
    public GameObject installedTape;

    [Header("Nắp máy (tùy chọn)")]
    public Transform lidVisual;
    public Transform lidHinge;
    public float lidCloseAngle = -27f;

    [Header("Khởi động máy")]
    public AudioClip startupSound;
    [Min(0f)] public float pauseBeforeMotor = .55f;

    [Header("Vị trí khi cầm băng")]
    public Vector3 carryPosition = new Vector3(-.14f, -.16f, .42f);
    public Vector3 carryEuler = new Vector3(10f, 0f, -7f);

    private Transform cameraView;
    private Transform grip;
    private PlayerLedgerLeftHandPose hand;
    private Vector3 deskPosition;
    private Quaternion deskRotation;
    private Vector3 deskCenter;
    private Vector3 tapeCenter;
    private float pickupTime;
    private bool seating;

    internal bool MustPickUp => !HasTape && !Inserted;
    internal bool HasTape { get; private set; }
    internal bool Inserted { get; private set; }
    internal bool IsConfigured => tapeVisual != null && tapePickupHitbox != null && tapeSlot != null &&
        !tapePickupHitbox.transform.IsChildOf(tapeVisual) && !tapeSlot.IsChildOf(tapeVisual) &&
        (installedTape == null || (installedTape != tapeVisual.gameObject &&
            !installedTape.transform.IsChildOf(tapeVisual) && !tapeVisual.IsChildOf(installedTape.transform)));

    private void Awake()
    {
        if (!IsConfigured) return;
        deskPosition = tapeVisual.localPosition;
        deskRotation = tapeVisual.localRotation;
        var renderers = tapeVisual.GetComponentsInChildren<Renderer>();
        if (renderers.Length != 0)
        {
            Bounds bounds = renderers[0].bounds;
            foreach (var renderer in renderers) bounds.Encapsulate(renderer.bounds);
            tapeCenter = tapeVisual.InverseTransformPoint(bounds.center);
        }
        Vector3 center = tapeVisual.TransformPoint(tapeCenter);
        deskCenter = tapeVisual.parent != null ? tapeVisual.parent.InverseTransformPoint(center) : center;
        if (installedTape != null) installedTape.SetActive(false);
    }

    private void LateUpdate()
    {
        if (!HasTape || seating || cameraView == null || PauseMenuController.InputBlocked || tapeVisual == null)
            return;

        pickupTime += Time.deltaTime;
        float portion = Mathf.SmoothStep(0f, 1f, pickupTime / .27f);
        Vector3 from = tapeVisual.parent != null ? tapeVisual.parent.TransformPoint(deskCenter) : deskCenter;
        Quaternion fromRotation = tapeVisual.parent != null ? tapeVisual.parent.rotation * deskRotation : deskRotation;
        Vector3 held = cameraView.position + cameraView.right * carryPosition.x +
            cameraView.up * carryPosition.y + cameraView.forward * carryPosition.z;
        Quaternion face = Quaternion.LookRotation(cameraView.up, -cameraView.forward) * Quaternion.Euler(carryEuler);
        PositionTape(Vector3.Lerp(from, held, portion), Quaternion.Slerp(fromRotation, face, portion));
    }

    internal void PickUp(ApartmentSceneTraveller player)
    {
        if (!IsConfigured || !MustPickUp || player == null || player.PlayerCamera == null) return;

        HasTape = true;
        pickupTime = 0f;
        cameraView = player.PlayerCamera.transform;
        tapePickupHitbox.enabled = false;

        grip = new GameObject("Cassette Left Hand Grip").transform;
        grip.SetParent(tapeVisual, false);
        // The target is the wrist; the fingers extend from outside the cassette onto its edge.
        grip.position = tapeVisual.TransformPoint(tapeCenter) - tapeVisual.right * .182f -
            tapeVisual.up * .012f - tapeVisual.forward * .008f;
        grip.rotation = Quaternion.LookRotation(-tapeVisual.right, tapeVisual.up);
        hand = player.GetComponent<PlayerLedgerLeftHandPose>();
        if (hand == null) hand = player.gameObject.AddComponent<PlayerLedgerLeftHandPose>();
        hand.SetTarget(grip, allowMissingMiddleFinger: true);
    }

    internal IEnumerator LoadAndStart(AudioSource speaker, AudioClip fallbackSound)
    {
        if (!Inserted)
        {
            seating = true;
            Vector3 startPosition = tapeVisual.TransformPoint(tapeCenter);
            Quaternion startRotation = tapeVisual.rotation;
            Vector3 aboveSlot = tapeSlot.position + tapeSlot.up * .10f;
            yield return MoveTape(startPosition, startRotation, aboveSlot, tapeSlot.rotation, .36f);
            yield return MoveTape(aboveSlot, tapeSlot.rotation, tapeSlot.position, tapeSlot.rotation, .24f);
            if (installedTape != null)
            {
                installedTape.SetActive(true);
                tapeVisual.gameObject.SetActive(false);
            }
            HasTape = false;
            Inserted = true;
            seating = false;
            ClearHand();

            if (lidVisual != null && lidHinge != null)
                yield return CloseLid();
        }

        yield return WaitWhilePlaying(pauseBeforeMotor);
        AudioClip motor = startupSound != null ? startupSound : fallbackSound;
        if (speaker != null && motor != null)
        {
            speaker.PlayOneShot(motor, .72f);
            yield return WaitWhilePlaying(startupSound != null ? motor.length : Mathf.Min(1.8f, motor.length));
        }
    }

    private IEnumerator MoveTape(Vector3 from, Quaternion fromRotation, Vector3 to, Quaternion rotation, float seconds)
    {
        float elapsed = 0f;
        while (elapsed < seconds)
        {
            if (!PauseMenuController.InputBlocked)
            {
                elapsed += Time.deltaTime;
                float progress = Mathf.SmoothStep(0f, 1f, elapsed / seconds);
                PositionTape(Vector3.Lerp(from, to, progress),
                    Quaternion.Slerp(fromRotation, rotation, progress));
            }
            yield return null;
        }
        PositionTape(to, rotation);
    }

    private void PositionTape(Vector3 center, Quaternion rotation)
    {
        Vector3 offset = rotation * Vector3.Scale(tapeCenter, tapeVisual.lossyScale);
        tapeVisual.SetPositionAndRotation(center - offset, rotation);
    }

    private IEnumerator CloseLid()
    {
        Vector3 pivot = lidHinge.position;
        Vector3 axis = lidHinge.forward;
        Vector3 offset = lidVisual.position - pivot;
        Quaternion open = lidVisual.rotation;
        float elapsed = 0f;
        const float duration = .25f;
        while (elapsed < duration)
        {
            if (!PauseMenuController.InputBlocked)
            {
                elapsed += Time.deltaTime;
                float progress = Mathf.SmoothStep(0f, 1f, elapsed / duration);
                Quaternion turn = Quaternion.AngleAxis(lidCloseAngle * progress, axis);
                lidVisual.SetPositionAndRotation(pivot + turn * offset, turn * open);
            }
            yield return null;
        }
    }

    private static IEnumerator WaitWhilePlaying(float seconds)
    {
        while (seconds > 0f)
        {
            if (!PauseMenuController.InputBlocked) seconds -= Time.deltaTime;
            yield return null;
        }
    }

    internal void ReturnUnseatedTape()
    {
        if (!HasTape) return;
        HasTape = seating = false;
        ClearHand();
        if (tapeVisual != null)
            tapeVisual.SetLocalPositionAndRotation(deskPosition, deskRotation);
        if (tapePickupHitbox != null) tapePickupHitbox.enabled = true;
    }

    private void OnDisable() => ReturnUnseatedTape();

    private void ClearHand()
    {
        if (hand != null) hand.SetTarget(null);
        if (grip != null) Destroy(grip.gameObject);
        hand = null;
        grip = null;
        cameraView = null;
    }
}
