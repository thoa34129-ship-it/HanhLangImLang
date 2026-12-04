using System.Collections;
using UnityEngine;

[DefaultExecutionOrder(600)]
public class CarArrivalSequence : MonoBehaviour
{
    public Transform seatView;
    public Transform doorHinge;
    public Transform exitView;
    public Transform exitPoint;

    public float openAngle = -65f;
    public float doorDuration = 0.55f;
    public float exitDuration = 1.2f;

    public AudioSource doorAudio;
    public AudioClip openClip;
    public AudioClip closeClip;

    public bool HoldsPlayer { get; private set; }

    private Transform player;
    private Transform cameraTransform;

    private PlayerMovement movement;
    private FirstPersonCamera look;
    private CharacterController controller;

    private bool movementWasEnabled;
    private bool lookWasEnabled;
    private bool controllerWasEnabled;

    private Renderer[] bodyRenderers;
    private bool[] rendererStates;

    private Vector3 cameraLocalPosition;
    private Quaternion cameraLocalRotation;
    private Quaternion closedRotation;

    private bool readyToExit;
    private bool exiting;

    private float acceptInputAt;
    private float yaw;
    private float pitch;

    public bool BeginSeated(GameObject playerObject)
    {
        if (HoldsPlayer) return true;

        Camera camera =
            playerObject.GetComponentInChildren<Camera>(true);

        movement = playerObject.GetComponent<PlayerMovement>();
        look = playerObject.GetComponentInChildren<FirstPersonCamera>(true);
        controller = playerObject.GetComponent<CharacterController>();

        if (seatView == null || doorHinge == null ||
            exitView == null || exitPoint == null ||
            camera == null || movement == null ||
            look == null || controller == null)
        {
            Debug.LogError(
                "CarArrivalSequence: chưa gán đủ các điểm hoặc Player.",
                this);
            return false;
        }

        player = playerObject.transform;
        cameraTransform = camera.transform;

        cameraLocalPosition = cameraTransform.localPosition;
        cameraLocalRotation = cameraTransform.localRotation;
        closedRotation = doorHinge.localRotation;

        movementWasEnabled = movement.enabled;
        lookWasEnabled = look.enabled;
        controllerWasEnabled = controller.enabled;

        // Ẩn thân người đang đứng trong lúc dùng góc nhìn ngồi.
        bodyRenderers =
            playerObject.GetComponentsInChildren<Renderer>(true);

        rendererStates = new bool[bodyRenderers.Length];

        for (int i = 0; i < bodyRenderers.Length; i++)
        {
            rendererStates[i] = bodyRenderers[i].enabled;
            bodyRenderers[i].enabled = false;
        }

        movement.enabled = false;
        look.dialogueTarget = null;
        look.enabled = false;
        controller.enabled = false;

        HoldsPlayer = true;
        readyToExit = false;
        exiting = false;
        yaw = pitch = 0f;

        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;

        cameraTransform.SetPositionAndRotation(
            seatView.position, seatView.rotation);

        if (Chapter1Objectives.Instance != null)
            Chapter1Objectives.Instance.SetGuidance("");

        return true;
    }

    public void AllowExit()
    {
        if (!HoldsPlayer || exiting) return;

        readyToExit = true;

        // Tránh E kết thúc thoại đồng thời làm mở cửa.
        acceptInputAt = Time.unscaledTime + 0.3f;

        if (Chapter1Objectives.Instance != null)
            Chapter1Objectives.Instance.SetGuidance(
                "Mở cửa xe để xuống.");
    }

    private void Update()
    {
        if (PauseMenuController.InputBlocked)
            return;
        if (!HoldsPlayer || exiting) return;

        

        if (Input.GetMouseButtonDown(0))
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        if (!readyToExit || Time.timeScale <= 0f ||
            Cursor.lockState != CursorLockMode.Locked)
            return;

        float dt = Mathf.Min(Time.deltaTime, 0.05f);

        yaw = Mathf.Clamp(
            yaw + Input.GetAxis("Mouse X") * 100f * dt,
            -75f, 110f);

        pitch = Mathf.Clamp(
            pitch - Input.GetAxis("Mouse Y") * 100f * dt,
            -40f, 55f);

        if (Time.unscaledTime >= acceptInputAt &&
            Input.GetKeyDown(KeyCode.E))
        {
            PlayerInteractor.ConsumeThisFrame();

            readyToExit = false;
            exiting = true;

            if (InteractionPromptUI.Instance != null)
                InteractionPromptUI.Instance.Hide();

            StartCoroutine(ExitCar());
        }
    }

    private void LateUpdate()
    {
        if (!HoldsPlayer) return;

        if (!exiting && cameraTransform != null && seatView != null)
        {
            cameraTransform.SetPositionAndRotation(
                seatView.position,
                seatView.rotation *
                Quaternion.Euler(pitch, yaw, 0f));
        }

        if (readyToExit &&
            Time.unscaledTime >= acceptInputAt &&
            Time.timeScale > 0f &&
            Cursor.lockState == CursorLockMode.Locked &&
            InteractionPromptUI.Instance != null)
        {
            InteractionPromptUI.Instance.Show(
                "Mở cửa và xuống xe", KeyCode.E);
        }
    }

    private IEnumerator ExitCar()
    {
        PlaySound(openClip);

        yield return RotateDoor(
            closedRotation *
            Quaternion.Euler(0f, openAngle, 0f));

        Vector3 startPosition = cameraTransform.position;
        Quaternion startRotation = cameraTransform.rotation;

        // Đặt thân người ra ngoài khi Collider vẫn đang tắt.
        player.SetPositionAndRotation(
            exitPoint.position, exitPoint.rotation);

        RestoreCameraPose();

        Vector3 endPosition = cameraTransform.position;
        Quaternion endRotation = cameraTransform.rotation;

        cameraTransform.SetPositionAndRotation(
            startPosition, startRotation);

        yield return MoveCamera(
            exitView.position,
            exitView.rotation,
            exitDuration * 0.5f);

        yield return MoveCamera(
            endPosition,
            endRotation,
            exitDuration * 0.5f);

        RestoreCameraPose();

        yield return RotateDoor(closedRotation);
        PlaySound(closeClip);

        ReleasePlayer();

        if (Chapter1Objectives.Instance != null)
            Chapter1Objectives.Instance.SetGuidance(
                "Lấy hành lý ở phía sau xe.");
    }

    private IEnumerator RotateDoor(Quaternion target)
    {
        Quaternion start = doorHinge.localRotation;
        float duration = Mathf.Max(0.05f, doorDuration);

        for (float elapsed = 0f;
             elapsed < duration;
             elapsed += Time.deltaTime)
        {
            float t = Mathf.SmoothStep(
                0f, 1f, elapsed / duration);

            doorHinge.localRotation =
                Quaternion.Slerp(start, target, t);

            yield return null;
        }

        doorHinge.localRotation = target;
    }

    private IEnumerator MoveCamera(
        Vector3 targetPosition,
        Quaternion targetRotation,
        float duration)
    {
        Vector3 startPosition = cameraTransform.position;
        Quaternion startRotation = cameraTransform.rotation;

        duration = Mathf.Max(0.05f, duration);

        for (float elapsed = 0f;
             elapsed < duration;
             elapsed += Time.deltaTime)
        {
            float t = Mathf.SmoothStep(
                0f, 1f, elapsed / duration);

            cameraTransform.SetPositionAndRotation(
                Vector3.Lerp(startPosition, targetPosition, t),
                Quaternion.Slerp(startRotation, targetRotation, t));

            yield return null;
        }

        cameraTransform.SetPositionAndRotation(
            targetPosition, targetRotation);
    }

    private void RestoreCameraPose()
    {
        if (cameraTransform == null) return;

        cameraTransform.localPosition = cameraLocalPosition;
        cameraTransform.localRotation = cameraLocalRotation;

        if (look != null)
            look.ResetViewForStory();
    }

    private void PlaySound(AudioClip clip)
    {
        if (doorAudio != null && clip != null)
            doorAudio.PlayOneShot(clip);
    }

    private void ReleasePlayer()
    {
        RestoreCameraPose();

        if (bodyRenderers != null)
        {
            for (int i = 0; i < bodyRenderers.Length; i++)
            {
                if (bodyRenderers[i] != null)
                    bodyRenderers[i].enabled = rendererStates[i];
            }
        }

        var traveller = ApartmentSceneTraveller.Instance;

        if (traveller == null || !traveller.IsTravelling)
        {
            Physics.SyncTransforms();

            if (controller != null)
                controller.enabled = controllerWasEnabled;

            if (look != null)
                look.enabled = lookWasEnabled;

            if (movement != null)
                movement.enabled = movementWasEnabled;
        }

        HoldsPlayer = false;
        readyToExit = false;

        if (InteractionPromptUI.Instance != null)
            InteractionPromptUI.Instance.Hide();
    }

    private void OnDisable()
    {
        if (!HoldsPlayer) return;

        StopAllCoroutines();

        if (doorHinge != null)
            doorHinge.localRotation = closedRotation;

        ReleasePlayer();
    }
}