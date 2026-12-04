using UnityEngine;

[DefaultExecutionOrder(300)]
[RequireComponent(typeof(BoxCollider))]
public class ApartmentHallAudio : MonoBehaviour
{
    [Header("Cửa chính 403")]
    public DoorInteractable entranceDoor;

    [Header("Audio Source của các đèn hành lang")]
    public AudioSource[] hallLights;

    [Header("Khi ở trong căn hộ và cửa đóng")]
    [Range(0f, 1f)]
    public float closedVolumeMultiplier = 0.2f;

    [Range(10f, 22000f)]
    public float closedCutoff = 1500f;

    [Min(0.1f)]
    public float transitionSpeed = 5f;

    private BoxCollider roomArea;
    private AudioLowPassFilter[] filters;
    private float[] originalVolumes;
    private float[] originalCutoffs;
    private bool initialized;

    private void Start()
    {
        roomArea = GetComponent<BoxCollider>();
        roomArea.isTrigger = true;

        if (entranceDoor == null ||
            hallLights == null ||
            hallLights.Length == 0)
        {
            Debug.LogError(
                "ApartmentHallAudio: chưa gắn cửa hoặc đèn hành lang.",
                this);
            enabled = false;
            return;
        }

        filters = new AudioLowPassFilter[hallLights.Length];
        originalVolumes = new float[hallLights.Length];
        originalCutoffs = new float[hallLights.Length];

        for (int i = 0; i < hallLights.Length; i++)
        {
            AudioSource source = hallLights[i];
            if (source == null) continue;

            originalVolumes[i] = source.volume;

            var filter = source.GetComponent<AudioLowPassFilter>();

            if (filter == null)
            {
                filter = source.gameObject
                    .AddComponent<AudioLowPassFilter>();

                filter.cutoffFrequency = 22000f;
            }

            filters[i] = filter;
            originalCutoffs[i] = filter.cutoffFrequency;
        }

        initialized = true;
        ApplySound(1f);
    }

    private void LateUpdate()
    {
        if (!initialized) return;

        float blend = 1f - Mathf.Exp(
            -transitionSpeed * Time.deltaTime);

        ApplySound(blend);
    }

    private bool IsPlayerInside()
    {
        var player = ApartmentSceneTraveller.Instance;

        if (player == null || roomArea == null)
            return false;

        Vector3 point = roomArea.transform.InverseTransformPoint(
            player.BodyCenter) - roomArea.center;

        Vector3 halfSize = roomArea.size * 0.5f;

        return Mathf.Abs(point.x) <= halfSize.x &&
               Mathf.Abs(point.y) <= halfSize.y &&
               Mathf.Abs(point.z) <= halfSize.z;
    }

    private void ApplySound(float blend)
    {
        bool muffled = entranceDoor != null &&
                       entranceDoor.IsFullyClosed &&
                       IsPlayerInside();

        for (int i = 0; i < hallLights.Length; i++)
        {
            AudioSource source = hallLights[i];
            if (source == null) continue;

            float targetVolume = originalVolumes[i] *
                (muffled ? closedVolumeMultiplier : 1f);

            source.volume = Mathf.Lerp(
                source.volume, targetVolume, blend);

            if (filters[i] != null)
            {
                float targetCutoff = muffled
                    ? closedCutoff
                    : originalCutoffs[i];

                filters[i].cutoffFrequency = Mathf.Lerp(
                    filters[i].cutoffFrequency,
                    targetCutoff,
                    blend);
            }
        }
    }

    private void OnDisable()
    {
        if (!initialized) return;

        for (int i = 0; i < hallLights.Length; i++)
        {
            if (hallLights[i] != null)
                hallLights[i].volume = originalVolumes[i];

            if (filters[i] != null)
                filters[i].cutoffFrequency = originalCutoffs[i];
        }
    }
}