using UnityEngine;

[RequireComponent(typeof(Animator), typeof(AudioSource))]
public class FootstepAudio : MonoBehaviour
{
    public AudioClip[] footstepClips;

    [Range(0f, 1f)] public float walkVolume = 0.4f;
    [Range(0f, 1f)] public float runVolume = 0.6f;

    private Animator animator;
    private AudioSource audioSource;
    private CharacterController controller;
    private float lastStepTime = -10f;

    void Awake()
    {
        animator = GetComponent<Animator>();
        audioSource = GetComponent<AudioSource>();
        controller = GetComponentInParent<CharacterController>();

        audioSource.playOnAwake = false;
        audioSource.loop = false;
        audioSource.spatialBlend = 0f;
    }
    void Update()
    {
        if (PauseMenuController.InputBlocked)
            return;
        bool moving =
            Mathf.Abs(Input.GetAxisRaw("Horizontal")) > 0.01f ||
            Mathf.Abs(Input.GetAxisRaw("Vertical")) > 0.01f;

        if (!moving && audioSource != null && audioSource.isPlaying)
        {
            audioSource.Stop();
        }
    }

    public void OnFootstep(AnimationEvent animationEvent)

    {
        if (!isActiveAndEnabled ||
            footstepClips == null || footstepClips.Length == 0)
            return;

        // Không phát khi đang rơi hoặc không đứng trên mặt đất.
        if (controller == null || !controller.isGrounded)
            return;

        // Thả phím di chuyển thì ngừng phát bước chân.
        bool moving =
            Mathf.Abs(Input.GetAxisRaw("Horizontal")) > 0.01f ||
            Mathf.Abs(Input.GetAxisRaw("Vertical")) > 0.01f;

        if (!moving)
            return;

        // Tránh phát chồng tiếng khi Blend Tree trộn hai clip.
        if (animationEvent.animatorClipInfo.weight < 0.5f ||
            Time.time - lastStepTime < 0.12f)
            return;

        AudioClip clip =
            footstepClips[Random.Range(0, footstepClips.Length)];

        if (clip == null)
            return;

        lastStepTime = Time.time;
        audioSource.pitch = Random.Range(0.95f, 1.05f);

        float volume = animator.GetFloat("Speed") > 0.75f
            ? runVolume
            : walkVolume;

        audioSource.PlayOneShot(clip, volume);
    }
}