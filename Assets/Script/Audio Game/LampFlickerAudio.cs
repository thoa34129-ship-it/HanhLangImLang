using UnityEngine;

/// <summary>
/// Phát tiếng chớp nháy của đèn neon.
/// Được kích hoạt trực tiếp từ AnimationEvent (PlayFlickerSound) tại các keyframe đèn chớp sáng.
/// </summary>
[RequireComponent(typeof(AudioSource))]
public class LampFlickerAudio : MonoBehaviour
{
    [Tooltip("File âm thanh tiếng chớp điện/tách đèn (dùng clip ngắn dứt khoát)")]
    public AudioClip flickerClip;

    [Tooltip("Biến thiên âm lượng nhẹ để tự nhiên")]
    [Range(0f, 0.3f)]
    public float volumeVariation = 0.1f;

    [Tooltip("Biến thiên cao độ nhẹ để mỗi tiếng chớp hơi khác nhau")]
    [Range(0f, 0.2f)]
    public float pitchVariation = 0.08f;

    private AudioSource audioSource;

    private void Awake()
    {
        audioSource = GetComponent<AudioSource>();
        audioSource.playOnAwake = false;
        audioSource.loop = false;
        audioSource.clip = null;
    }

    /// <summary>
    /// Được gọi từ AnimationEvent trên clip HallLightFlicker tại thời điểm đèn chớp sáng.
    /// </summary>
    public void PlayFlickerSound()
    {
        if (flickerClip == null || audioSource == null) return;

        float originalPitch = audioSource.pitch;
        audioSource.pitch = 1f + Random.Range(-pitchVariation, pitchVariation);
        float volume = Mathf.Clamp01(1f + Random.Range(-volumeVariation, volumeVariation));

        audioSource.PlayOneShot(flickerClip, volume);
        audioSource.pitch = originalPitch;
    }
}