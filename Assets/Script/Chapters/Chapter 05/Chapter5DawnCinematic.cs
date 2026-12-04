using UnityEngine;

[DisallowMultipleComponent]
public sealed class Chapter5DawnCinematic : MonoBehaviour
{
    [SerializeField] private Transform entranceStart;
    [SerializeField] private Transform entranceEnd;
    [SerializeField] private Transform streetStart;
    [SerializeField] private Transform streetEnd;
    [SerializeField] private AudioClip doorClose;
    [SerializeField] private AudioClip footsteps;

    private const float EntranceDuration = 3.6f;
    private const float StreetDuration = 5.2f;
    private const float FadeDuration = .55f;

    private ApartmentSceneTraveller player;
    private Camera view;
    private Camera playerView;
    private PlayerMovement movement;
    private FirstPersonCamera look;
    private AudioSource effects;
    private AudioListener playerListener;
    private bool listening;
    private bool moving;
    private bool looking;
    private Renderer[] hiddenRenderers;
    private float elapsed;
    private float fade;
    private bool walkingSoundPlayed;
    private GUIStyle controls;

    internal bool IsRunning => view != null;

    internal bool Begin(ApartmentSceneTraveller traveller)
    {
        if (IsRunning || traveller == null || traveller.PlayerCamera == null ||
            entranceStart == null || entranceEnd == null || streetStart == null || streetEnd == null)
            return false;

        player = traveller;
        playerView = player.PlayerCamera;
        movement = player.GetComponent<PlayerMovement>();
        look = player.GetComponentInChildren<FirstPersonCamera>(true);
        moving = movement != null && movement.enabled;
        looking = look != null && look.enabled;
        if (movement != null) movement.enabled = false;
        if (look != null) look.enabled = false;
        player.GetComponentInChildren<Chapter2Flashlight>(true)?.Stow();
        Chapter1Objectives.Instance?.SetEvidenceOverlay(this, true);
        InteractionPromptUI.Instance?.Hide();

        var renderers = player.GetComponentsInChildren<Renderer>(true);
        hiddenRenderers = System.Array.FindAll(renderers, renderer => renderer.enabled);
        foreach (var renderer in hiddenRenderers) renderer.enabled = false;

        var cameraRoot = new GameObject("Chapter 5 · Dawn camera");
        cameraRoot.transform.SetParent(transform, false);
        view = cameraRoot.AddComponent<Camera>();
        view.CopyFrom(playerView);
        cameraRoot.AddComponent<GameBrightness>();
        view.fieldOfView = 46f;
        view.farClipPlane = Mathf.Max(300f, view.farClipPlane);
        view.nearClipPlane = .07f;
        playerView.enabled = false;
        playerListener = playerView.GetComponent<AudioListener>();
        listening = playerListener != null && playerListener.enabled;
        if (listening)
        {
            playerListener.enabled = false;
            cameraRoot.AddComponent<AudioListener>();
        }

        effects = cameraRoot.AddComponent<AudioSource>();
        GameSettings.Route(effects, GameSettings.Channel.Effects);
        effects.playOnAwake = false;
        if (doorClose != null) effects.PlayOneShot(doorClose, .45f);
        elapsed = 0f;
        fade = 1f;
        walkingSoundPlayed = false;
        SetShot(entranceStart, entranceEnd, 0f);
        return true;
    }

    internal bool Tick()
    {
        elapsed += PauseClock.DeltaTime;
        if (elapsed >= .5f && (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.E)))
        {
            PlayerInteractor.ConsumeThisFrame();
            return true;
        }

        if (!walkingSoundPlayed && elapsed >= .75f)
        {
            if (footsteps != null) effects.PlayOneShot(footsteps, .24f);
            walkingSoundPlayed = true;
        }

        if (elapsed < EntranceDuration)
        {
            SetShot(entranceStart, entranceEnd, elapsed / EntranceDuration);
            fade = Mathf.Max(1f - Mathf.Clamp01(elapsed / FadeDuration),
                Mathf.InverseLerp(EntranceDuration - FadeDuration, EntranceDuration, elapsed));
            return false;
        }

        float streetTime = elapsed - EntranceDuration;
        SetShot(streetStart, streetEnd, streetTime / StreetDuration);
        fade = Mathf.Max(1f - Mathf.Clamp01(streetTime / FadeDuration),
            Mathf.InverseLerp(StreetDuration - FadeDuration, StreetDuration, streetTime));
        return streetTime >= StreetDuration;
    }

    private void SetShot(Transform start, Transform end, float position)
    {
        float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(position));
        view.transform.SetPositionAndRotation(Vector3.Lerp(start.position, end.position, t),
            Quaternion.Slerp(start.rotation, end.rotation, t));
    }

    internal void Finish()
    {
        if (!IsRunning) return;
        view.enabled = false;
        var listener = view.GetComponent<AudioListener>();
        if (listener != null) listener.enabled = false;
        if (effects != null) effects.Stop();
        Destroy(view.gameObject);
        view = null;
        if (playerListener != null) playerListener.enabled = listening;
        if (playerView != null) playerView.enabled = true;
        foreach (var renderer in hiddenRenderers)
            if (renderer != null) renderer.enabled = true;
        if (movement != null) movement.enabled = moving;
        if (look != null) look.enabled = looking;
        Chapter1Objectives.Instance?.SetEvidenceOverlay(this, false);
    }

    private void OnDisable() => Finish();

    private void OnGUI()
    {
        if (!IsRunning || PauseMenuController.InputBlocked) return;

        float width = Screen.width;
        float height = Screen.height;
        int previousDepth = GUI.depth;
        Color previousColor = GUI.color;
        GUI.depth = -50;
        GUI.color = Color.black;
        float bar = height * .10f;
        GUI.DrawTexture(new Rect(0, 0, width, bar), Texture2D.whiteTexture);
        GUI.DrawTexture(new Rect(0, height - bar, width, bar), Texture2D.whiteTexture);
        if (elapsed >= .5f && fade < .8f)
        {
            controls ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleRight };
            controls.fontSize = Mathf.Max(14, Mathf.RoundToInt(height * .02f));
            controls.normal.textColor = Color.white;
            GUI.color = Color.white;
            GUI.Label(new Rect(width * .55f, height - bar, width * .42f, bar), "[E / Space] Bỏ qua", controls);
        }
        GUI.color = new Color(0f, 0f, 0f, fade);
        GUI.DrawTexture(new Rect(0, 0, width, height), Texture2D.whiteTexture);
        GUI.color = previousColor;
        GUI.depth = previousDepth;
    }
}
