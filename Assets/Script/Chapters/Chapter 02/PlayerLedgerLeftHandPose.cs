using UnityEngine;

// Applied after the normal Animator pose; leaves the right flashlight hand alone.
[DefaultExecutionOrder(450)]
public class PlayerLedgerLeftHandPose : MonoBehaviour
{
    private Transform target;
    private Transform upper;
    private Transform lower;
    private Transform wrist;
    private float weight;
    private Quaternion upperBase;
    private Quaternion lowerBase;
    private Quaternion wristBase;
    private bool applied;
    private Quaternion wristBasis = Quaternion.identity;
    private bool hasWristBasis;
    private Vector3 wristToContact;

    public void SetTarget(Transform grip) => SetTarget(grip, false);

    public void SetTarget(Transform grip, bool allowMissingMiddleFinger) =>
        SetTarget(grip, allowMissingMiddleFinger, false);

    public void SetTarget(Transform grip, bool allowMissingMiddleFinger, bool fingerContact)
    {
        RestorePose();
        target = grip;
        weight = 0;
        wristToContact = Vector3.zero;
        if (grip == null) return;
        var animator = GetComponentInChildren<Animator>();
        if (animator == null || !animator.isHuman) return;
        upper = animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
        lower = animator.GetBoneTransform(HumanBodyBones.LeftLowerArm);
        wrist = animator.GetBoneTransform(HumanBodyBones.LeftHand);
        var middle = animator.GetBoneTransform(HumanBodyBones.LeftMiddleProximal);
        var index = animator.GetBoneTransform(HumanBodyBones.LeftIndexProximal);
        var little = animator.GetBoneTransform(HumanBodyBones.LeftLittleProximal);
        hasWristBasis = wrist != null && index != null && little != null &&
            (middle != null || allowMissingMiddleFinger);
        if (hasWristBasis)
        {
            Vector3 fingerBase = middle != null ? middle.position : (index.position + little.position) * .5f;
            Vector3 fingers = wrist.InverseTransformDirection(fingerBase - wrist.position).normalized;
            Vector3 palm = wrist.InverseTransformDirection(Vector3.Cross(
                little.position - wrist.position, index.position - wrist.position)).normalized;
            wristBasis = Quaternion.LookRotation(fingers, palm);
            if (fingerContact)
            {
                var indexTip = animator.GetBoneTransform(HumanBodyBones.LeftIndexDistal);
                Vector3 contact = indexTip != null ? Vector3.Lerp(index.position, indexTip.position, .7f) : index.position;
                wristToContact = wrist.InverseTransformDirection(contact - wrist.position);
            }
        }
    }

    internal void ClearTarget(Transform grip)
    {
        if (target == grip) SetTarget(null);
    }

    // Restore before Animator evaluation, including frames where animation is culled.
    private void Update() { if (!PauseMenuController.InputBlocked) RestorePose(); }
    private void OnDisable() { RestorePose(); target = null; }
    private void RestorePose()
    {
        if (!applied) return;
        if (upper != null) upper.localRotation = upperBase;
        if (lower != null) lower.localRotation = lowerBase;
        if (wrist != null) wrist.localRotation = wristBase;
        applied = false;
    }

    private void LateUpdate()
    {
        if (target == null || upper == null || lower == null || wrist == null) return;
        if (PauseMenuController.InputBlocked) return;
        upperBase = upper.localRotation;
        lowerBase = lower.localRotation;
        wristBase = wrist.localRotation;
        applied = true;
        weight = Mathf.MoveTowards(weight, 1f, Time.deltaTime * 3f);
        var upperRotation = upper.rotation;
        var lowerRotation = lower.rotation;
        Vector3 shoulder = upper.position;
        Quaternion desiredWrist = hasWristBasis
            ? Quaternion.LookRotation(-target.forward, target.up) * Quaternion.Inverse(wristBasis)
            : wrist.rotation;
        Vector3 delta = target.position - desiredWrist * wristToContact - shoulder;
        float lengthA = Vector3.Distance(shoulder, lower.position);
        float lengthB = Vector3.Distance(lower.position, wrist.position);
        if (delta.sqrMagnitude < 0.000001f || lengthA + lengthB < 0.001f) return;
        float distance = Mathf.Clamp(delta.magnitude, Mathf.Abs(lengthA - lengthB) + 0.001f,
            Mathf.Max(0.002f, lengthA + lengthB - 0.001f));
        Vector3 axis = delta.normalized;
        Vector3 pole = -transform.right - transform.up * 0.7f;
        Vector3 bend = Vector3.ProjectOnPlane(pole, axis).normalized;
        if (bend.sqrMagnitude < 0.001f) bend = Vector3.ProjectOnPlane(transform.forward, axis).normalized;
        float along = (lengthA * lengthA - lengthB * lengthB + distance * distance) / (2f * distance);
        float height = Mathf.Sqrt(Mathf.Max(0, lengthA * lengthA - along * along));
        Vector3 elbow = shoulder + axis * along + bend * height;
        upper.rotation = Quaternion.FromToRotation(lower.position - shoulder, elbow - shoulder) * upper.rotation;
        lower.rotation = Quaternion.FromToRotation(wrist.position - lower.position,
            shoulder + axis * distance - lower.position) * lower.rotation;
        Quaternion solvedUpper = upper.rotation;
        Quaternion solvedLower = lower.rotation;
        upper.rotation = Quaternion.Slerp(upperRotation, solvedUpper, weight);
        lower.rotation = Quaternion.Slerp(lowerRotation, solvedLower, weight);
        if (hasWristBasis)
            wrist.rotation = Quaternion.Slerp(wrist.rotation, desiredWrist, weight);
    }
}
