using System.Collections;
using UnityEngine;

[RequireComponent(typeof(Animator))]
public class NPCNewspaper : MonoBehaviour
{
    public Transform paperRig;
    public Transform readPose;
    public Transform deskPose;
    public Transform leftGrip;
    public Transform rightGrip;

    public float moveDuration = 0.7f;
    public float resumeDelay = 0.6f;

    [Range(0f, 1f)]
    public float handRotationWeight = 0f;

    private Animator animator;
    private Transform playerCamera;
    private Coroutine motion;

    private float handWeight = 1f;
    private bool talking;
    private bool ready;

    private void Start()
    {
        animator = GetComponent<Animator>();

        ready = animator.isHuman &&
                paperRig != null &&
                readPose != null &&
                deskPose != null &&
                leftGrip != null &&
                rightGrip != null;

        if (!ready)
        {
            Debug.LogError(
                "NPCNewspaper: kiểm tra Humanoid và các điểm giữ báo.",
                this);

            enabled = false;
            return;
        }

        paperRig.SetPositionAndRotation(
            readPose.position, readPose.rotation);
    }

    public void LowerPaper()
    {
        if (!ready || !isActiveAndEnabled)
            return;

        var player = ApartmentSceneTraveller.Instance;

        Camera camera = player != null
            ? player.PlayerCamera
            : Camera.main;

        playerCamera = camera != null
            ? camera.transform
            : null;

        talking = true;
        StartMotion(deskPose, false, 0f);
    }

    public void ResumeReading()
    {
        if (!ready || !isActiveAndEnabled)
            return;

        talking = false;
        StartMotion(readPose, true, resumeDelay);
    }

    private void StartMotion(
        Transform destination, bool reading, float delay)
    {
        if (motion != null)
            StopCoroutine(motion);

        motion = StartCoroutine(
            MovePaper(destination, reading, delay));
    }

    private IEnumerator MovePaper(
        Transform destination, bool reading, float delay)
    {
        if (delay > 0f)
            yield return PauseClock.WaitRealtime(delay);

        Vector3 startPosition = paperRig.position;
        Quaternion startRotation = paperRig.rotation;
        float startWeight = handWeight;
        float duration = Mathf.Max(0.05f, moveDuration);

        for (float elapsed = 0f;
             elapsed < duration;
             elapsed += PauseClock.DeltaTime)
        {
            float t = Mathf.SmoothStep(
                0f, 1f, elapsed / duration);

            paperRig.SetPositionAndRotation(
                Vector3.Lerp(
                    startPosition, destination.position, t),
                Quaternion.Slerp(
                    startRotation, destination.rotation, t));

            float blend = reading
                ? t
                : Mathf.InverseLerp(0.7f, 1f, t);

            handWeight = Mathf.Lerp(
                startWeight, reading ? 1f : 0f, blend);

            yield return null;
        }

        paperRig.SetPositionAndRotation(
            destination.position, destination.rotation);

        handWeight = reading ? 1f : 0f;
        motion = null;
    }

    private void OnAnimatorIK(int layerIndex)
    {
        if (!ready || layerIndex != 0)
            return;

        ApplyHand(AvatarIKGoal.LeftHand, leftGrip);
        ApplyHand(AvatarIKGoal.RightHand, rightGrip);

        Transform target =
            talking && playerCamera != null
                ? playerCamera
                : paperRig;

        animator.SetLookAtWeight(
            0.65f, 0f, 0.7f, 0f, 0.5f);

        animator.SetLookAtPosition(target.position);
    }

    private void ApplyHand(
        AvatarIKGoal hand, Transform grip)
    {
        animator.SetIKPositionWeight(hand, handWeight);

        animator.SetIKRotationWeight(
            hand, handWeight * handRotationWeight);

        animator.SetIKPosition(hand, grip.position);
        animator.SetIKRotation(hand, grip.rotation);
    }

    private void OnDisable()
    {
        StopAllCoroutines();
        motion = null;
    }
}