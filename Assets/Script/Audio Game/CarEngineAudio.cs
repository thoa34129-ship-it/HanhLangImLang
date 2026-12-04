using UnityEngine;

[DisallowMultipleComponent]
public class CarEngineAudio : MonoBehaviour
{
    [Header("Tham chiếu")]
    public CarWaypointDriver driver;
    public AudioSource engineSource;
    public AudioClip engineLoop;

    [Header("Âm lượng")]
    [Range(0f, 1f)]
    public float idleVolume = 0.2f;

    [Range(0f, 1f)]
    public float drivingVolume = 0.65f;

    [Header("Cao độ tiếng máy")]
    [Range(0.5f, 2f)]
    public float idlePitch = 0.9f;

    [Range(0.5f, 2f)]
    public float drivingPitch = 1.4f;

    [Header("Độ tăng ga")]
    [Min(0.1f)]
    public float speedForFullSound = 12f;

    [Min(0.1f)]
    public float responseSpeed = 1.5f;

    private float engineAmount;
    private bool ready;

    private void Start()
    {
        if (driver == null)
            driver = GetComponent<CarWaypointDriver>();

        if (driver == null ||
            engineSource == null ||
            engineLoop == null)
        {
            Debug.LogWarning(
                "CarEngineAudio: thiếu Driver, Engine Source " +
                "hoặc Engine Loop.",
                this);

            enabled = false;
            return;
        }

        engineAmount = 0f;

        engineSource.playOnAwake = false;
        engineSource.loop = true;
        engineSource.clip = engineLoop;

        engineSource.volume = idleVolume;
        engineSource.pitch = idlePitch;

        engineSource.Play();
        ready = true;
    }

    private void Update()
    {
        if (!ready || driver == null || engineSource == null)
            return;

        float target = Mathf.Clamp01(
            Mathf.Abs(driver.CurrentSpeed) /
            Mathf.Max(0.1f, speedForFullSound));

        // Thay đổi nhẹ nhàng, không nhảy âm lượng đột ngột.
        engineAmount = Mathf.MoveTowards(
            engineAmount,
            target,
            responseSpeed * Time.deltaTime);

        engineSource.volume = Mathf.Lerp(
            idleVolume,
            drivingVolume,
            engineAmount);

        engineSource.pitch = Mathf.Lerp(
            idlePitch,
            drivingPitch,
            engineAmount);
    }

    private void OnDisable()
    {
        if (engineSource != null)
            engineSource.Stop();
    }
}