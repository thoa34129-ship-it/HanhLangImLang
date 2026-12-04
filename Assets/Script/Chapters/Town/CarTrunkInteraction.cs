using System.Collections;
using UnityEngine;

public class CarTrunkInteraction : MonoBehaviour, IWorldInteraction
{
    public Transform carFrame;
    public Transform hinge;
    public Collider handleCollider;
    public SuitcasePickup suitcase;
    public CarWaypointDriver driver;

    public float interactDistance = 12f;
    public float openAngle = 65f;
    public float duration = 0.65f;

    public AudioSource audioSource;
    public AudioClip openClip;
    public AudioClip closeClip;

    public bool IsOpen { get; private set; }

    public bool CanTakeSuitcase =>
        ready && IsOpen && !busy && !completed;

    private Quaternion closedRotation;
    private bool ready;
    private bool busy;
    private bool completed;

    private void Start()
    {
        ready = carFrame != null &&
                hinge != null &&
                handleCollider != null &&
                suitcase != null &&
                driver != null;

        if (!ready)
        {
            Debug.LogError(
                "CarTrunkInteraction: chưa gán đủ các ô.", this);

            enabled = false;
            return;
        }

        closedRotation = hinge.localRotation;
    }

    public bool CanInteract()
    {
        var opening = OpeningGuidance.Instance;

        if (!ready || busy || IsOpen || completed ||
            opening == null || !opening.CanTakeLuggage)
            return false;

        var traveller = ApartmentSceneTraveller.Instance;

        Camera camera = traveller != null
            ? traveller.PlayerCamera
            : Camera.main;

        return CanReach(
            camera, handleCollider, interactDistance);
    }

    // Bỏ qua khối va chạm xe khi kiểm tra khoang cốp.
    // Vật cản bên ngoài xe vẫn chặn tương tác.
    public bool CanReach(
        Camera camera, Collider target, float distance)
    {
        if (!ready || camera == null ||
            target == null || !target.enabled)
            return false;

        Vector3 localEye = carFrame.InverseTransformPoint(
            camera.transform.position);

        // Người chơi phải đứng phía sau xe.
        if (localEye.z > -2.5f)
            return false;

        RaycastHit[] hits = Physics.RaycastAll(
            camera.transform.position,
            camera.transform.forward,
            distance,
            Physics.DefaultRaycastLayers,
            QueryTriggerInteraction.Collide);

        System.Array.Sort(
            hits, (a, b) => a.distance.CompareTo(b.distance));

        var traveller = ApartmentSceneTraveller.Instance;

        foreach (RaycastHit hit in hits)
        {
            if (hit.collider == target)
                return true;

            if (hit.transform.IsChildOf(driver.transform))
                continue;

            if (traveller != null &&
                hit.transform.IsChildOf(traveller.transform))
                continue;

            if (hit.collider.isTrigger)
                continue;

            return false;
        }

        return false;
    }

    public void Interact()
    {
        if (!CanInteract())
            return;

        busy = true;
        StartCoroutine(OpenTrunk());
    }

    private IEnumerator OpenTrunk()
    {
        Play(openClip);

        yield return RotateTo(
            closedRotation *
            Quaternion.Euler(openAngle, 0f, 0f));

        IsOpen = true;
        busy = false;
    }

    public void CloseAfterPickup()
    {
        if (!CanTakeSuitcase ||
            suitcase == null || !suitcase.IsCarried)
            return;

        completed = true;
        busy = true;

        StartCoroutine(CloseAndLeave());
    }

    private IEnumerator CloseAndLeave()
    {
        yield return new WaitForSeconds(0.3f);

        yield return RotateTo(closedRotation);
        Play(closeClip);

        IsOpen = false;
        busy = false;

        if (driver != null)
            driver.StartDriving();
    }

    private IEnumerator RotateTo(Quaternion target)
    {
        Quaternion start = hinge.localRotation;
        float seconds = Mathf.Max(0.05f, duration);

        for (float elapsed = 0f;
             elapsed < seconds;
             elapsed += Time.deltaTime)
        {
            float t = Mathf.SmoothStep(
                0f, 1f, elapsed / seconds);

            hinge.localRotation =
                Quaternion.Slerp(start, target, t);

            yield return null;
        }

        hinge.localRotation = target;
    }

    private void Play(AudioClip clip)
    {
        if (audioSource != null && clip != null)
            audioSource.PlayOneShot(clip);
    }

    public int InteractionPriority => 80;

    public Vector3 InteractionPosition =>
        handleCollider != null
            ? handleCollider.bounds.center
            : transform.position;

    public string GetInteractionText() => "Mở cốp xe";

    private void OnEnable()
    {
        WorldInteractionRegistry.Register(this);
    }

    private void OnDisable()
    {
        WorldInteractionRegistry.Unregister(this);
        StopAllCoroutines();
    }
}