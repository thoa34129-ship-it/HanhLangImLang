using UnityEngine;
using UnityEngine.SceneManagement;

[RequireComponent(typeof(AudioSource))]
[DisallowMultipleComponent]
public sealed class BuildingAmbience : MonoBehaviour
{
    private AudioSource source;
    private HallwayShadowScare hallwayScare;
    private ApartmentSceneTraveller player;
    private PlayerMovement movement;
    private float sceneVolume;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void StartAmbience()
    {
        var clip = Resources.Load<AudioClip>("Audio/Awestruck");
        if (clip == null) return;

        var root = new GameObject("Building Ambience");
        var ambience = root.AddComponent<BuildingAmbience>();
        ambience.source.clip = clip;
        ambience.source.Play();
    }

    private void Awake()
    {
        DontDestroyOnLoad(gameObject);
        source = GetComponent<AudioSource>();
        GameSettings.Route(source, GameSettings.Channel.Music);
        source.playOnAwake = false;
        source.loop = true;
        source.spatialBlend = 0f;
        source.priority = 192;
        source.volume = 0f;
        SceneManager.activeSceneChanged += OnActiveSceneChanged;
        OnActiveSceneChanged(default, SceneManager.GetActiveScene());
    }

    private void Start() => GameSettings.ApplySavedVolumes();

    private void OnDestroy() => SceneManager.activeSceneChanged -= OnActiveSceneChanged;

    private void OnActiveSceneChanged(Scene previous, Scene current)
    {
        sceneVolume = current.name switch
        {
            "MainMenu" => .17f,
            "Town" => .19f,
            "Lobby apartment" => .23f,
            "Apartment_GroundFloor" => .26f,
            _ => 0f
        };
        hallwayScare = current.name == "Lobby apartment" ? FindObjectOfType<HallwayShadowScare>() : null;
    }

    private void Update()
    {
        var traveller = ApartmentSceneTraveller.Instance;
        if (player != traveller)
        {
            player = traveller;
            movement = player != null ? player.GetComponent<PlayerMovement>() : null;
        }

        float target = sceneVolume;
        if (Chapter1Continue.IsLoading)
            target = 0f;
        else if (NPCDialogue.AnyDialogueActive ||
                 OpeningGuidance.Instance?.BlocksWorldInteraction == true ||
                 (movement != null && !movement.enabled))
            target *= .35f;

        if (hallwayScare != null && hallwayScare.IsRunning)
            target *= .30f;

        float response = target < source.volume ? 7f : 1.3f;
        source.volume = Mathf.Lerp(source.volume, target, 1f - Mathf.Exp(-response * Time.unscaledDeltaTime));
    }
}
