using System.Collections;
using UnityEngine;

public class LightSwitch : MonoBehaviour, IWorldInteraction
{
    public void SetOnFromStory(bool turnOn)
    {
        if (startupRoutine != null)
        {
            StopCoroutine(startupRoutine);
            startupRoutine = null;
        }

        IsStarting = false;
        isOn = turnOn;

        SetLights(turnOn);
        RememberState();
    }
    [Header("Danh sách đèn của công tắc này")]
    public Light[] targetLights;

    [Header("Trạng thái lần đầu")]
    public bool isOn = false;

    [Header("Nhớ trạng thái khi chuyển scene")]
    public bool rememberApartmentState = true;

    public string switchId = "living_room";

    [Header("Tương tác")]
    public string lightName = "đèn phòng khách";
    public float interactDistance = 2f;
    public KeyCode interactKey = KeyCode.E;

    [Header("Âm thanh tùy chọn")]
    public AudioClip switchSound;

    [Header("Chớp trước khi sáng — chỉ lần đầu")]
    public bool flickerOnFirstUse = false;

    [Range(1, 3)]
    public int flickerCount = 2;

    [Min(0.25f)]
    public float flickerOnTime = 0.25f;

    [Min(0.35f)]
    public float flickerOffTime = 0.35f;

    public bool IsStarting { get; private set; }
    public bool IsStableOn => isOn && !IsStarting;

    private bool hasStartedOnce;
    private Coroutine startupRoutine;

    private Transform playerCamera;
    private AudioSource audioSource;
    private Collider activeCollider;

    private void Start()
    {
        SetupCollider();
        FindPlayerCamera();

        if (switchSound != null)
        {
            audioSource = GetComponent<AudioSource>();

            if (audioSource == null)
                audioSource = gameObject.AddComponent<AudioSource>();
                GameSettings.Route(audioSource, GameSettings.Channel.Effects);

            audioSource.spatialBlend = 1f;
            audioSource.playOnAwake = false;
        }

        var progress = Chapter1Objectives.Instance;

        if (rememberApartmentState && progress != null)
        {
            if (progress.TryGetRoomLightState(
                switchId, out bool savedState))
            {
                isOn = savedState;
            }
            else
            {
                progress.RememberRoomLight(switchId, isOn);
            }
        }

        hasStartedOnce = isOn ||
            (rememberApartmentState &&
             progress != null &&
             progress.HasRoomBeenLit(switchId));

        SetLights(isOn);
    }

    private void SetupCollider()
    {
        Renderer rend = GetComponentInChildren<Renderer>();

        if (rend != null)
        {
            activeCollider = rend.GetComponent<Collider>();

            if (activeCollider == null)
                activeCollider =
                    rend.gameObject.AddComponent<BoxCollider>();
        }
        else
        {
            activeCollider = GetComponentInChildren<Collider>();

            if (activeCollider == null)
                activeCollider =
                    gameObject.AddComponent<BoxCollider>();
        }
    }

    private void FindPlayerCamera()
    {
        Camera cam = Camera.main;

        if (cam == null &&
            ApartmentSceneTraveller.Instance != null)
        {
            cam = ApartmentSceneTraveller.Instance.PlayerCamera;
        }

        if (cam != null)
            playerCamera = cam.transform;
    }

    public Vector3 GetSwitchCenter()
    {
        return activeCollider != null
            ? activeCollider.bounds.center
            : transform.position;
    }

    public bool CanInteract()
    {
        // Không cho bấm công tắc liên tục trong lúc đèn chớp.
        if (IsStarting)
            return false;

        if (PlayerHandHold.Instance != null &&
            PlayerHandHold.Instance.BlocksWorldInteraction)
            return false;

        if (playerCamera == null)
            FindPlayerCamera();

        if (playerCamera == null)
            return false;

        if (!Physics.Raycast(
            playerCamera.position,
            playerCamera.forward,
            out RaycastHit hit,
            interactDistance,
            Physics.DefaultRaycastLayers,
            QueryTriggerInteraction.Collide))
            return false;

        return hit.collider == activeCollider ||
               hit.transform == transform ||
               hit.transform.IsChildOf(transform);
    }

    public void Toggle()
    {
        if (IsStarting)
            return;

        if (audioSource != null && switchSound != null)
            audioSource.PlayOneShot(switchSound);

        if (isOn)
        {
            isOn = false;
            SetLights(false);
            RememberState();
            return;
        }

        isOn = true;

        if (flickerOnFirstUse)
        {
            IsStarting = true;
            startupRoutine = StartCoroutine(FirstStartup());
        }
        else
        {
            hasStartedOnce = true;
            SetLights(true);
            RememberState();
        }
    }

    private IEnumerator FirstStartup()
    {
        int count = Mathf.Clamp(flickerCount, 1, 3);

        for (int i = 0; i < count; i++)
        {
            SetLights(true);
            yield return new WaitForSeconds(
                Mathf.Max(0.25f, flickerOnTime));

            SetLights(false);
            yield return new WaitForSeconds(
                Mathf.Max(0.35f, flickerOffTime));
        }

        SetLights(true);

        hasStartedOnce = true;
        IsStarting = false;
        startupRoutine = null;

        // Chỉ lưu mốc bật đèn sau khi hết chớp.
        RememberState();
    }

    private void SetLights(bool enabledState)
    {
        if (targetLights == null)
            return;

        foreach (Light target in targetLights)
        {
            if (target != null)
                target.enabled = enabledState;
        }
    }

    private void RememberState()
    {
        if (rememberApartmentState &&
            Chapter1Objectives.Instance != null)
        {
            Chapter1Objectives.Instance.RememberRoomLight(
                switchId, isOn);
        }
    }

    private void OnEnable()
    {
        WorldInteractionRegistry.Register(this);
    }

    private void OnDisable()
    {
        WorldInteractionRegistry.Unregister(this);

        // Nếu chuyển scene/tắt đối tượng giữa lúc chớp,
        // không ghi nhận là đã bật đèn thành công.
        if (IsStarting)
        {
            if (startupRoutine != null)
                StopCoroutine(startupRoutine);

            startupRoutine = null;
            IsStarting = false;
            isOn = false;
            SetLights(false);
        }
    }

    public int InteractionPriority => 100;
    public Vector3 InteractionPosition => GetSwitchCenter();

    public string GetInteractionText()
    {
        if (Chapter2Progress.Instance?.FinalBlackout == true)
            return "Kiểm tra công tắc";
        return (isOn ? "Tắt " : "Bật ") + lightName;
    }

    public void Interact()
    {
        if (!CanInteract()) return;
        if (Chapter2Progress.Instance?.FinalBlackout == true)
        {
            OpeningGuidance.Instance?.TryShowThought("Mất điện cả tòa nhà rồi. Mình cần đèn pin.", 3f);
            return;
        }
        Toggle();
    }
}