using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

[DefaultExecutionOrder(-1000)]
[DisallowMultipleComponent]
[RequireComponent(typeof(CharacterController), typeof(PlayerMovement))]
public class ApartmentSceneTraveller : MonoBehaviour
{
    public static ApartmentSceneTraveller Instance { get; private set; }
    public bool IsTravelling { get; private set; }
    public float NextInteractionTime { get; private set; }
    public Camera PlayerCamera { get; private set; }
    public Vector3 BodyCenter => controller != null ? controller.bounds.center : transform.position;

    [Header("Original Town player settings")]
    public Vector3 townPlayerScale = Vector3.one;
    public float townWalkSpeed = 16f;
    public float townRunSpeed = 32f;
    public float townStepOffset = 1.5f;
    public float townSkinWidth = 0.15f;
    public bool outdoorNightDimming = true;

    CharacterController controller;
    PlayerMovement movement;
    FirstPersonCamera look;
    Animator animator;
    DayNightCycle clock;
    string pendingSpawn;
    bool scenePrepared;
    bool movementWasEnabled;
    bool controllerWasEnabled;
    bool lookWasEnabled;
    bool clockWasEnabled;
    GUIStyle loadingStyle;
    bool movingWithinScene;
    float roomFade;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { Instance = null; }

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            gameObject.SetActive(false);
            Destroy(gameObject);
            return;
        }
        Instance = this;
        Chapter2Inventory.EnsureExists();
        controller = GetComponent<CharacterController>();
        movement = GetComponent<PlayerMovement>();
        look = GetComponentInChildren<FirstPersonCamera>(true);
        animator = GetComponentInChildren<Animator>(true);
        PlayerCamera = GetComponentInChildren<Camera>(true);
        if (PlayerCamera != null && !PlayerCamera.CompareTag("MainCamera"))
        {
            PlayerCamera.tag = "MainCamera";
        }
        movementWasEnabled = movement != null && movement.enabled;
        controllerWasEnabled = controller != null && controller.enabled;
        lookWasEnabled = look != null && look.enabled;
        DontDestroyOnLoad(gameObject);
        SceneManager.sceneLoaded += OnSceneLoaded;
        IsTravelling = true;
        SetControls(false);
    }

    void Start()
    {
        if (!scenePrepared) PrepareScene(SceneManager.GetActiveScene());
    }

    void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode == LoadSceneMode.Single || !scenePrepared)
            PrepareScene(scene);
    }

    void PrepareScene(Scene scene)
    {
        ApartmentSceneSpawn chosen = null;
        ApartmentSceneSpawn fallback = null;
        Light sun = null;
        DayNightCycle sceneClock = null;
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            foreach (var spawn in root.GetComponentsInChildren<ApartmentSceneSpawn>(true))
            {
                if (spawn.defaultOnStart) fallback = spawn;
                if (!string.IsNullOrEmpty(pendingSpawn) && spawn.spawnId == pendingSpawn)
                    chosen = spawn;
            }
            foreach (var candidate in root.GetComponentsInChildren<Light>(true))
                if (candidate.type == LightType.Directional && candidate.enabled && sun == null)
                    sun = candidate;
            foreach (var candidate in root.GetComponentsInChildren<DayNightCycle>(true))
            {
                if (clock == null && sceneClock == null) sceneClock = candidate;
                else if (candidate != clock)
                {
                    candidate.enabled = false;
                    Destroy(candidate);
                }
            }
        }
        if (chosen == null) chosen = fallback;
        if (!string.IsNullOrEmpty(pendingSpawn) && chosen == null)
            Debug.LogError("Scene travel spawn not found: " + pendingSpawn, this);

        SetControls(false);
        float multiplier = chosen != null ? chosen.playerScaleRelativeToTown : 1f;
        transform.localScale = townPlayerScale * multiplier;
        movement.walkSpeed = townWalkSpeed * multiplier;
        movement.runSpeed = townRunSpeed * multiplier;
        if (controller != null)
        {
            if (multiplier < 0.5f)
            {
                // Khi vào khu chung cư (tỉ lệ người thật 1:1), dùng stepOffset và skinWidth chuẩn để không bị kẹt trần nhà / khung cửa
                controller.stepOffset = 0.3f;
                controller.skinWidth = 0.03f;
            }
            else
            {
                controller.stepOffset = townStepOffset;
                controller.skinWidth = townSkinWidth;
            }
        }
        if (PlayerCamera != null && !PlayerCamera.CompareTag("MainCamera"))
        {
            PlayerCamera.tag = "MainCamera";
        }
        if (chosen != null)
            transform.SetPositionAndRotation(chosen.transform.position, chosen.transform.rotation);
        if (animator != null) animator.SetFloat("Speed", 0f);
        foreach (var source in GetComponentsInChildren<AudioSource>(true)) source.Stop();

        if (clock == null && sceneClock != null)
        {
            clock = sceneClock;
            clockWasEnabled = clock.enabled;
            DontDestroyOnLoad(clock.gameObject);
        }
        if (clock != null)
        {
            bool isIndoor = chosen != null && chosen.indoorLighting;
            clock.enabled = false;
            clock.sun = sun;
            clock.dimCityAtNight = !isIndoor && outdoorNightDimming;

            // Chỉ bật DayNightCycle khi ở ngoài trời; ở trong nhà tắt để giữ nguyên 100% ánh sáng của chung cư
            clock.enabled = !isIndoor && clockWasEnabled;
        }
        // A portal's explicit spawn must win over any checkpoint still pending.
        var checkpoint = string.IsNullOrEmpty(pendingSpawn)
            ? Chapter1Continue.ForScene(scene.path)
            : null;

        if (checkpoint != null)
        {
            transform.SetPositionAndRotation(
                checkpoint.playerPosition,
                Quaternion.Euler(checkpoint.playerEuler));

            if (clock != null)
            {
                clock.useComputerClock = false;
                clock.runClock = false;
                clock.hour = Mathf.Repeat(checkpoint.hour, 24f);
            }
        }
        Physics.SyncTransforms();
        SetControls(true);
        if (controller != null && controller.enabled)
            controller.Move(Vector3.down * 0.1f);
        pendingSpawn = null;
        scenePrepared = true;
        IsTravelling = false;
        NextInteractionTime = Time.unscaledTime + 1f;
    }

    public bool TravelTo(string scenePath, string spawnId)
    {
        if (IsTravelling || string.IsNullOrEmpty(scenePath)) return false;
        if (!Application.CanStreamedLevelBeLoaded(scenePath))
        {
            Debug.LogError("Add destination scene to Build Settings: " + scenePath, this);
            return false;
        }
        StartCoroutine(LoadDestination(scenePath, spawnId));
        return true;
    }

    public bool MoveWithinScene(Transform destination, string arrivalThought = null)
    {
        if (IsTravelling || destination == null ||
            destination.gameObject.scene != SceneManager.GetActiveScene()) return false;
        StartCoroutine(MoveToRoom(destination, arrivalThought));
        return true;
    }

    private IEnumerator MoveToRoom(Transform destination, string arrivalThought)
    {
        IsTravelling = movingWithinScene = true;
        SetControls(false);
        yield return FadeRoom(1f);

        if (destination != null)
        {
            transform.SetPositionAndRotation(destination.position, destination.rotation);
            if (look != null) look.ResetViewForStory();
            if (animator != null) animator.SetFloat("Speed", 0f);
            Physics.SyncTransforms();
        }

        yield return FadeRoom(0f);
        SetControls(true);
        if (controller != null && controller.enabled) controller.Move(Vector3.down * .06f);
        NextInteractionTime = Time.unscaledTime + .25f;
        IsTravelling = movingWithinScene = false;

        if (destination != null && !string.IsNullOrWhiteSpace(arrivalThought) && OpeningGuidance.Instance != null)
            OpeningGuidance.Instance.TryShowThought(arrivalThought, 5f, true);
    }

    private IEnumerator FadeRoom(float target)
    {
        while (!Mathf.Approximately(roomFade, target))
        {
            roomFade = Mathf.MoveTowards(roomFade, target, Time.unscaledDeltaTime * 4f);
            yield return null;
        }
    }

    IEnumerator LoadDestination(string scenePath, string spawnId)
    {
        IsTravelling = true;
        pendingSpawn = spawnId;
        SetControls(false);
        foreach (var source in GetComponentsInChildren<AudioSource>(true)) source.Stop();
        if (clock != null) clock.enabled = false;
        yield return null;
        AsyncOperation operation = null;
        try { operation = SceneManager.LoadSceneAsync(scenePath, LoadSceneMode.Single); }
        catch (System.Exception exception)
        {
            Debug.LogException(exception, this);
            pendingSpawn = null;
            SetControls(true);
            if (clock != null) clock.enabled = clockWasEnabled;
            IsTravelling = false;
        }
        if (operation == null) yield break;
        while (!operation.isDone) yield return null;
        // sceneLoaded normally prepares the player before this coroutine resumes.
        if (IsTravelling) PrepareScene(SceneManager.GetActiveScene());
    }

    void SetControls(bool active)
    {
        if (movement != null) movement.enabled = active && movementWasEnabled;
        if (look != null) look.enabled = active && lookWasEnabled;
        if (controller != null) controller.enabled = active && controllerWasEnabled;
    }

    void OnGUI()
    {
        if (!IsTravelling) return;
        Color previous = GUI.color;
        GUI.color = new Color(0f, 0f, 0f, movingWithinScene ? roomFade : 1f);
        GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
        GUI.color = previous;
        if (movingWithinScene) return;
        if (loadingStyle == null)
        {
            loadingStyle = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = 22
            };
            loadingStyle.normal.textColor = Color.white;
        }
        GUI.Label(new Rect(0, Screen.height * 0.5f - 30, Screen.width, 60),
                  "Dang chuyen khu vuc...", loadingStyle);
    }

    void OnDestroy()
    {
        if (Instance != this) return;
        SceneManager.sceneLoaded -= OnSceneLoaded;
        Instance = null;
    }
}
