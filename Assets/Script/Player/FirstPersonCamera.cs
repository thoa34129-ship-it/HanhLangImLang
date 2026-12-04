using UnityEngine;

[DefaultExecutionOrder(100)]
public class FirstPersonCamera : MonoBehaviour
{
    [Header("References")]
    public Transform playerBody;
    [SerializeField] private Transform eyeAnchor;

    [Header("Eye Position")]
    [SerializeField] private float fallbackEyeHeight = 1.7f;
    [SerializeField] private float heightAboveHead = 0.02f;
    [SerializeField] private float forwardFromHead = 0.1f;

    [Header("Look Down")]
    [Tooltip("Extra forward lean when looking down, in Player-local units.")]
    [SerializeField, Min(0f)] private float lookDownLeanDistance = 0.22f;
    [SerializeField] private float lookDownLeanStartsAt = 35f;
    [SerializeField] private float lookDownLeanFullAt = 80f;
    [SerializeField, Min(0f)] private float eyeCollisionPadding = 0.05f;

    [Header("Mouse Look")]
    public float sensitivity = 100f;
    public float minPitch = -80f;
    public float maxPitch = 80f;
    public bool lockLook = false;

    private float pitch;
    private Camera playerCamera;
    private Transform cameraTransform;
    private Transform headBone;
    private bool dialogueEyeLocked;
    private Vector3 dialogueEyeOffset;
    private readonly RaycastHit[] eyeObstructionHits = new RaycastHit[16];
    [Header("Camera hội thoại")]
    public Transform dialogueTarget;
    public float dialogueCameraSpeed = 180f;

    private void UpdateDialogueCamera()
    {
        if (playerBody == null || cameraTransform == null)
            return;

        Vector3 direction =
            dialogueTarget.position - cameraTransform.position;

        Vector3 horizontal = direction;
        horizontal.y = 0f;

        float step = dialogueCameraSpeed * Time.deltaTime;

        if (horizontal.sqrMagnitude > 0.001f)
        {
            Quaternion targetYaw =
                Quaternion.LookRotation(horizontal);

            playerBody.rotation = Quaternion.RotateTowards(
                playerBody.rotation,
                targetYaw,
                step);
        }

        float targetPitch = -Mathf.Atan2(
            direction.y,
            Mathf.Max(horizontal.magnitude, 0.001f)
        ) * Mathf.Rad2Deg;

        targetPitch = Mathf.Clamp(
            targetPitch, minPitch, maxPitch);

        pitch = Mathf.MoveTowards(pitch, targetPitch, step);

        transform.localRotation =
            Quaternion.Euler(pitch, 0f, 0f);
    }
    void Awake()
    {
        var camera = GetComponentInChildren<Camera>(true);
        if (camera != null && !camera.TryGetComponent<GameBrightness>(out _))
            camera.gameObject.AddComponent<GameBrightness>();
        if (playerBody == null)
            playerBody = transform.parent;

        playerCamera = GetComponentInChildren<Camera>();
        if (playerCamera != null)
            cameraTransform = playerCamera.transform;

        if (playerBody != null)
        {
            Animator animator = playerBody.GetComponentInChildren<Animator>();
            if (animator != null && animator.isHuman)
                headBone = animator.GetBoneTransform(HumanBodyBones.Head);
        }
    }

    void Start()
    {
        pitch = 0f;
        transform.localRotation = Quaternion.identity;
        UpdateEyePosition();

        if (cameraTransform != null)
        {
            cameraTransform.localPosition = Vector3.zero;
            cameraTransform.localRotation = Quaternion.identity;
        }

        if (playerCamera != null)
            playerCamera.nearClipPlane = Mathf.Max(playerCamera.nearClipPlane, 0.05f);

        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    void Update()
    {
        if (PauseMenuController.InputBlocked)
            return;
        if (dialogueTarget != null)
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;

            UpdateDialogueCamera();
            return;
        }
        HandleCursor();

        if (lockLook)
        {
            pitch = Mathf.MoveTowards(pitch, 0f, Time.deltaTime * 120f);
            transform.localRotation = Quaternion.Euler(pitch, 0f, 0f);
            return;
        }

        if (Cursor.lockState != CursorLockMode.Locked)
            return;

        float dt = Mathf.Min(Time.deltaTime, 0.05f);
        float mouseX = Mathf.Clamp(Input.GetAxis("Mouse X"), -20f, 20f) * sensitivity * GameSettings.MouseMultiplier * dt;
        float mouseY = Mathf.Clamp(Input.GetAxis("Mouse Y"), -20f, 20f) * sensitivity * GameSettings.MouseMultiplier * dt;

        pitch -= mouseY;
        pitch = Mathf.Clamp(pitch, minPitch, maxPitch);
        transform.localRotation = Quaternion.Euler(pitch, 0f, 0f);

        if (playerBody != null)
            playerBody.Rotate(Vector3.up * mouseX);
    }

    void LateUpdate()
    {
        UpdateEyePosition();
    }

    void UpdateEyePosition()
    {
        Vector3 eye;

        if (eyeAnchor != null && playerBody != null)
        {
            eye = playerBody.InverseTransformPoint(eyeAnchor.position);
        }
        else if (headBone != null && playerBody != null)
        {
            eye = playerBody.InverseTransformPoint(headBone.position);
        }
        else
        {
            eye = new Vector3(0f, fallbackEyeHeight, 0f);
        }

        bool talking = dialogueTarget != null || NPCDialogue.AnyDialogueActive;
        if (talking)
        {
            if (!dialogueEyeLocked)
            {
                dialogueEyeOffset = eye;
                dialogueEyeLocked = true;
            }
            // Freeze only the player's animated eye position during dialogue.
            eye = dialogueEyeOffset;
        }
        else
        {
            dialogueEyeLocked = false;
        }

        float leanFactor = Mathf.InverseLerp(
            lookDownLeanStartsAt,
            Mathf.Max(lookDownLeanStartsAt + 0.01f, lookDownLeanFullAt),
            pitch
        );
        float forwardOffset = forwardFromHead +
            Mathf.SmoothStep(0f, lookDownLeanDistance, leanFactor);

        Vector3 eyePosition = eye + Vector3.up * heightAboveHead;

        // Let the eyes lean past the chest when looking at the feet,
        // without pushing the camera through nearby walls.
        if (playerBody != null && forwardOffset > 0f)
        {
            Vector3 origin = playerBody.TransformPoint(eyePosition);
            Vector3 forward = playerBody.TransformVector(Vector3.forward);
            float forwardScale = forward.magnitude;

            if (forwardScale > 0.0001f)
            {
                float distance = forwardOffset * forwardScale;
                int hitCount = Physics.RaycastNonAlloc(
                    origin,
                    forward / forwardScale,
                    eyeObstructionHits,
                    distance + eyeCollisionPadding,
                    Physics.DefaultRaycastLayers,
                    QueryTriggerInteraction.Ignore
                );

                for (int i = 0; i < hitCount; i++)
                {
                    RaycastHit hit = eyeObstructionHits[i];
                    if (hit.collider != null &&
                        !hit.collider.transform.IsChildOf(playerBody))
                    {
                        distance = Mathf.Min(
                            distance,
                            Mathf.Max(0f, hit.distance - eyeCollisionPadding)
                        );
                    }
                }

                forwardOffset = distance / forwardScale;
            }
        }

        transform.localPosition = eyePosition + Vector3.forward * forwardOffset;
    }

    void HandleCursor()
    {
       

        if (Input.GetMouseButtonDown(0))
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }
    }
    internal void RestoreSavedPitch(float value)
    {
        pitch = Mathf.Clamp(value, minPitch, maxPitch);
        transform.localRotation = Quaternion.Euler(pitch, 0f, 0f);
        UpdateEyePosition();
    }

    public void ResetViewForStory()
    {
        pitch = 0f;
        dialogueEyeLocked = false;
        dialogueTarget = null;
        lockLook = false;

        transform.localRotation = Quaternion.identity;
        UpdateEyePosition();
    }
}
