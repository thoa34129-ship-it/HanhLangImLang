using System;
using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class Chapter5EndingCinematic : MonoBehaviour
{
    internal enum Sequence { EscapeStreet, Empty403, Police, Loc, Dawn, Epilogue }
    internal enum Result { Playing, Ended, Skipped }

    [Serializable]
    private sealed class Track
    {
        public Sequence sequence;
        public GameObject scenery;
        public Shot[] shots;
    }

    [Serializable]
    private sealed class Shot
    {
        public Transform start;
        public Transform end;
        public float seconds = 3f;
        public float fieldOfView = 48f;
        [TextArea] public string caption;
        public AudioClip cue;
        public float cueDelay;
        public Transform prop;
        public Vector3 propOffset;
        public Vector3 propTurn;
        public bool propReturns;
        public bool playerReaches;
        public Transform carriedProp;
        public Transform reachArm;
        public Transform reachElbow;
        public GameObject hideDuringShot;
        public Transform actorStart;
        public Transform actorEnd;
        public GameObject guest;
        public AnimationClip guestWalk;
        public float guestWalkSpeed = 1f;
        public Transform guestGrip;
        public Transform guestPalm;
        public Transform[] rollingWheels;
        public float wheelRadius = .14f;
        public float pace;
        public float fill;
    }

    [SerializeField] private Track[] tracks;
    [SerializeField] private AudioClip footsteps;
    [SerializeField] private AudioClip knock;
    [SerializeField] private GameObject hideDuringTrack;

    private readonly struct RenderState
    {
        internal readonly Renderer Renderer;
        internal readonly bool Enabled;
        internal readonly int Layer;

        internal RenderState(Renderer renderer)
        {
            Renderer = renderer;
            Enabled = renderer.enabled;
            Layer = renderer.gameObject.layer;
        }
    }

    private readonly List<RenderState> renderStates = new List<RenderState>();
    private ApartmentSceneTraveller player;
    private PlayerMovement movement;
    private FirstPersonCamera look;
    private CharacterController controller;
    private Animator actor;
    private Camera playerView;
    private Camera cameraView;
    private AudioListener[] sceneListeners;
    private Transform reachArm;
    private Transform reachElbow;
    private Transform carryHand;
    private bool trackObjectWasActive;
    private AudioSource audioSource;
    private Light fillLight;
    private Pose playerPose;
    private Pose propPose;
    private bool movementEnabled, lookEnabled, controllerEnabled, rootMotion, playerViewEnabled;
    private bool propActive;
    private bool guestWasActive;
    private bool hiddenWasActive;
    private Quaternion armRest;
    private Quaternion elbowRest;
    private Light sceneSun;
    private float sunIntensity;
    private float oldClockHour;
    private DayNightCycle sceneClock;
    private Track track;
    private bool sceneryWasActive;
    private int index;
    private float elapsed;
    private float totalTime;
    private float fade;
    private float nextStep;
    private int knocks;
    private bool playedCue;
    private GUIStyle captionStyle;
    private GUIStyle skipStyle;

    internal bool IsRunning => cameraView != null;

    internal bool Begin(ApartmentSceneTraveller traveller, Sequence sequence)
    {
        if (IsRunning || traveller == null || traveller.PlayerCamera == null || tracks == null)
            return false;

        track = Array.Find(tracks, entry => entry.sequence == sequence);
        if (track?.shots == null || track.shots.Length == 0 ||
            Array.Exists(track.shots, shot => shot.start == null || shot.end == null || shot.seconds <= 0f))
            return false;

        player = traveller;
        playerView = player.PlayerCamera;
        playerPose = new Pose(player.transform.position, player.transform.rotation);
        movement = player.GetComponent<PlayerMovement>();
        look = player.GetComponentInChildren<FirstPersonCamera>(true);
        controller = player.GetComponent<CharacterController>();
        actor = player.GetComponentInChildren<Animator>(true);
        sceneListeners = Array.FindAll(FindObjectsOfType<AudioListener>(), item => item.isActiveAndEnabled);
        playerViewEnabled = playerView.enabled;
        movementEnabled = movement != null && movement.enabled;
        lookEnabled = look != null && look.enabled;
        controllerEnabled = controller != null && controller.enabled;
        rootMotion = actor != null && actor.applyRootMotion;

        if (movement != null) movement.enabled = false;
        if (look != null) look.enabled = false;
        if (controller != null) controller.enabled = false;
        if (actor != null) actor.applyRootMotion = false;
        foreach (var listener in sceneListeners) listener.enabled = false;
        if (hideDuringTrack != null)
        {
            trackObjectWasActive = hideDuringTrack.activeSelf;
            hideDuringTrack.SetActive(false);
        }
        playerView.enabled = false;
        player.GetComponentInChildren<Chapter2Flashlight>(true)?.Stow();
        Chapter1Objectives.Instance?.SetEvidenceOverlay(this, true);
        InteractionPromptUI.Instance?.Hide();

        renderStates.Clear();
        foreach (var renderer in player.GetComponentsInChildren<Renderer>(true))
            renderStates.Add(new RenderState(renderer));

        var root = new GameObject("Ending camera");
        root.transform.SetParent(transform, false);
        cameraView = root.AddComponent<Camera>();
        cameraView.CopyFrom(playerView);
        cameraView.enabled = true;
        cameraView.cullingMask |= 1 << 8;
        cameraView.nearClipPlane = .045f;
        root.AddComponent<GameBrightness>();
        if (sceneListeners.Length > 0) root.AddComponent<AudioListener>();

        audioSource = root.AddComponent<AudioSource>();
        audioSource.playOnAwake = false;
        GameSettings.Route(audioSource, GameSettings.Channel.Effects);

        fillLight = root.AddComponent<Light>();
        fillLight.type = LightType.Spot;
        fillLight.spotAngle = 88f;
        fillLight.color = new Color(.86f, .87f, 1f);
        fillLight.range = 5f;
        fillLight.shadows = LightShadows.None;

        if (sequence == Sequence.Empty403)
        {
            sceneClock = FindObjectOfType<DayNightCycle>(true);
            if (sceneClock != null) { oldClockHour = sceneClock.hour; sceneClock.hour = 8f; }
            sceneSun = RenderSettings.sun;
            if (sceneSun != null) { sunIntensity = sceneSun.intensity; sceneSun.intensity = Mathf.Max(.45f, sunIntensity); }
        }

        if (sequence == Sequence.Epilogue)
        {
            sceneClock = FindObjectOfType<DayNightCycle>(true);
            if (sceneClock != null) { oldClockHour = sceneClock.hour; sceneClock.hour = 17.85f; }
        }

        if (track.scenery != null)
        {
            sceneryWasActive = track.scenery.activeSelf;
            track.scenery.SetActive(true);
        }

        index = 0;
        totalTime = 0f;
        StartShot();
        return true;
    }

    private Shot Current => track.shots[index];

    private void StartShot()
    {
        elapsed = 0f;
        fade = 1f;
        playedCue = false;
        nextStep = .24f;
        knocks = 0;

        var shot = Current;
        cameraView.fieldOfView = shot.fieldOfView;
        fillLight.enabled = shot.fill > 0f;
        fillLight.intensity = shot.fill;

        if (shot.prop != null)
        {
            propPose = new Pose(shot.prop.position, shot.prop.rotation);
            propActive = shot.prop.gameObject.activeSelf;
            shot.prop.gameObject.SetActive(true);
        }

        if (shot.hideDuringShot != null)
        {
            hiddenWasActive = shot.hideDuringShot.activeSelf;
            shot.hideDuringShot.SetActive(false);
        }
        reachArm = shot.playerReaches ? PlayerBone("arm_r") : shot.reachArm;
        reachElbow = shot.playerReaches ? PlayerBone("forearm_r") : shot.reachElbow;
        carryHand = shot.carriedProp != null ? PlayerBone("hand_l") : null;
        if (carryHand != null) shot.carriedProp.gameObject.SetActive(true);
        if (reachArm != null) armRest = reachArm.localRotation;
        if (reachElbow != null) elbowRest = reachElbow.localRotation;

        if (shot.guest != null)
        {
            guestWasActive = shot.guest.activeSelf;
            shot.guest.SetActive(true);
        }

        bool showActor = shot.actorStart != null && shot.guest == null;
        foreach (var state in renderStates)
        {
            if (state.Renderer == null) continue;
            bool body = state.Renderer is SkinnedMeshRenderer && state.Renderer.name == "CharacterMesh";
            bool head = state.Renderer.name == "Student_Head_ThirdPerson" || state.Renderer.name == "Student_Glasses_Frame";
            state.Renderer.enabled = showActor && (body || head);
            if (body || head) state.Renderer.gameObject.layer = 0;
        }

        if (actor != null) actor.SetFloat("Speed", showActor ? shot.pace : 0f);
        PoseShot(shot, 0f);
    }

    private Transform PlayerBone(string boneName)
    {
        if (actor == null) return null;
        return Array.Find(actor.GetComponentsInChildren<Transform>(true), bone =>
            bone.name == boneName);
    }

    private void PoseShot(Shot shot, float fraction)
    {
        float eased = Mathf.SmoothStep(0f, 1f, fraction);
        cameraView.transform.SetPositionAndRotation(
            Vector3.Lerp(shot.start.position, shot.end.position, eased),
            Quaternion.Slerp(shot.start.rotation, shot.end.rotation, eased));
        if (track.sequence == Sequence.EscapeStreet && index == 0)
        {
            float stride = elapsed * 18f;
            cameraView.transform.position += Vector3.up * (.24f * Mathf.Sin(stride)) +
                cameraView.transform.right * (.16f * Mathf.Sin(stride * .5f));
            cameraView.transform.Rotate(0f, 0f, 1.1f * Mathf.Sin(stride * .5f));
        }

        if (shot.actorStart != null && player != null)
        {
            var end = shot.actorEnd != null ? shot.actorEnd : shot.actorStart;
            Transform movingActor = shot.guest != null ? shot.guest.transform : player.transform;
            if (shot.guest != null && shot.guestWalk != null && shot.guestWalk.length > 0f)
                shot.guestWalk.SampleAnimation(shot.guest, (elapsed * shot.guestWalkSpeed) % shot.guestWalk.length);
            movingActor.SetPositionAndRotation(
                Vector3.Lerp(shot.actorStart.position, end.position, fraction),
                Quaternion.Slerp(shot.actorStart.rotation, end.rotation, eased));
        }

        if (carryHand != null)
            shot.carriedProp.SetPositionAndRotation(carryHand.position - player.transform.right * .04f + Vector3.down * .075f,
                player.transform.rotation * Quaternion.Euler(12f, 90f, -12f));

        if (shot.prop != null)
        {
            float motion = shot.propReturns
                ? Mathf.SmoothStep(0f, 1f, Mathf.Min(elapsed / .9f, (shot.seconds - elapsed) / .8f))
                : eased;
            if (shot.guest != null) motion = fraction;
            shot.prop.SetPositionAndRotation(propPose.position + shot.propOffset * motion,
                Quaternion.Euler(shot.propTurn * motion) * propPose.rotation);
            RollWheels(shot, shot.propOffset.magnitude * motion);
            if (reachArm != null && reachElbow != null)
            {
                if (shot.guestGrip != null && shot.guestPalm != null)
                {
                    PoseGuestGrip(shot.guestPalm, shot.guestGrip.position);
                    return;
                }

                reachArm.localRotation = armRest;
                reachElbow.localRotation = elbowRest;
                Transform wrist = reachElbow.childCount > 0 ? reachElbow.GetChild(0) : null;
                if (wrist != null)
                {
                    Vector3 goal = shot.playerReaches ? shot.prop.position + new Vector3(.07f, .045f, .035f) :
                        shot.prop.position + new Vector3(-.025f, -.045f, -.055f);
                    AimLimb(reachArm, wrist.position, goal, .9f);
                    AimLimb(reachElbow, wrist.position, goal, 1f);
                    if (track.sequence == Sequence.Loc)
                        shot.prop.position = wrist.position + new Vector3(.055f, .06f, .055f);
                    else if (track.sequence == Sequence.Police && motion > 0f)
                    {
                        Vector3 palm = wrist.position + (wrist.position - reachElbow.position).normalized * .045f;
                        shot.prop.position = Vector3.Lerp(shot.prop.position, palm, motion);
                        Quaternion raised = Quaternion.FromToRotation(shot.prop.right, new Vector3(.15f, .94f, -.30f));
                        shot.prop.rotation = Quaternion.Slerp(shot.prop.rotation, raised * shot.prop.rotation, motion);
                    }
                }
            }
        }
    }

    private static void RollWheels(Shot shot, float distance)
    {
        if (shot.rollingWheels == null || shot.wheelRadius <= 0f) return;
        var turn = Quaternion.AngleAxis(-distance / shot.wheelRadius * Mathf.Rad2Deg, Vector3.forward);
        foreach (var wheel in shot.rollingWheels)
            if (wheel != null) wheel.localRotation = turn;
    }

    private void PoseGuestGrip(Transform palm, Vector3 handle)
    {
        Vector3 shoulder = reachArm.position;
        Vector3 elbow = reachElbow.position;
        float upper = Vector3.Distance(shoulder, elbow);
        float lower = Vector3.Distance(elbow, palm.position);
        Vector3 direction = (handle - shoulder).normalized;
        float distance = Mathf.Clamp(Vector3.Distance(handle, shoulder), Mathf.Abs(upper - lower) + .001f,
            upper + lower - .001f);
        float along = (upper * upper - lower * lower + distance * distance) / (2f * distance);
        float bend = Mathf.Sqrt(Mathf.Max(0f, upper * upper - along * along));
        Vector3 elbowSide = Vector3.ProjectOnPlane(elbow - shoulder, direction).normalized;
        Vector3 elbowTarget = shoulder + direction * along + elbowSide * bend;

        AimLimb(reachArm, elbow, elbowTarget, 1f);
        AimLimb(reachElbow, palm.position, shoulder + direction * distance, 1f);
    }

    private static void AimLimb(Transform joint, Vector3 wrist, Vector3 target, float blend)
    {
        Quaternion turn = Quaternion.FromToRotation(wrist - joint.position, target - joint.position);
        joint.rotation = Quaternion.Slerp(joint.rotation, turn * joint.rotation, blend);
    }

    internal Result Tick()
    {
        float dt = PauseClock.DeltaTime;
        elapsed += dt;
        totalTime += dt;
        if (totalTime >= .4f && (Input.GetKeyDown(KeyCode.E) || Input.GetKeyDown(KeyCode.Space)))
        {
            PlayerInteractor.ConsumeThisFrame();
            return Result.Skipped;
        }

        var shot = Current;
        PoseShot(shot, Mathf.Clamp01(elapsed / shot.seconds));
        const float fadeSeconds = .38f;
        fade = Mathf.Max(1f - Mathf.Clamp01(elapsed / fadeSeconds),
            Mathf.InverseLerp(shot.seconds - fadeSeconds, shot.seconds, elapsed));

        if (!playedCue && elapsed >= shot.cueDelay)
        {
            playedCue = true;
            if (shot.cue != null) audioSource.PlayOneShot(shot.cue, .54f);
        }

        if (shot.pace > 0f && footsteps != null && elapsed >= nextStep && elapsed < shot.seconds - .24f)
        {
            audioSource.PlayOneShot(footsteps, shot.pace >= .85f ? .49f : .26f);
            float interval = shot.pace >= .85f ? .36f : .64f;
            if (shot.guestWalk != null && shot.guestWalkSpeed > 0f)
                interval = shot.guestWalk.length / (2f * shot.guestWalkSpeed);
            nextStep += interval;
        }

        if (track.sequence == Sequence.Epilogue && index == track.shots.Length - 1 &&
            knock != null && knocks == 0 && elapsed >= shot.seconds - .84f)
        {
            audioSource.PlayOneShot(knock, .61f);
            knocks++;
        }

        if (elapsed < shot.seconds) return Result.Playing;
        if (index == track.shots.Length - 1) return Result.Ended;
        RestoreProp();
        index++;
        StartShot();
        return Result.Playing;
    }

    private void RestoreProp()
    {
        if (Current.guest != null) Current.guest.SetActive(guestWasActive);
        if (Current.hideDuringShot != null) Current.hideDuringShot.SetActive(hiddenWasActive);
        if (reachArm != null) reachArm.localRotation = armRest;
        if (reachElbow != null) reachElbow.localRotation = elbowRest;
        if (carryHand != null && Current.carriedProp != null) Current.carriedProp.gameObject.SetActive(false);
        reachArm = reachElbow = carryHand = null;
        if (Current.prop == null) return;
        RollWheels(Current, 0f);
        Current.prop.SetPositionAndRotation(propPose.position, propPose.rotation);
        Current.prop.gameObject.SetActive(propActive);
    }

    internal void Finish()
    {
        if (!IsRunning) return;
        RestoreProp();
        if (track.scenery != null) track.scenery.SetActive(sceneryWasActive);
        cameraView.enabled = false;
        audioSource.Stop();
        var listener = cameraView.GetComponent<AudioListener>();
        if (listener != null) listener.enabled = false;
        Destroy(cameraView.gameObject);
        cameraView = null;
        if (player != null) player.transform.SetPositionAndRotation(playerPose.position, playerPose.rotation);
        foreach (var state in renderStates)
        {
            if (state.Renderer == null) continue;
            state.Renderer.enabled = state.Enabled;
            state.Renderer.gameObject.layer = state.Layer;
        }
        renderStates.Clear();
        if (sceneClock != null) sceneClock.hour = oldClockHour;
        if (sceneSun != null) sceneSun.intensity = sunIntensity;
        sceneClock = null;
        sceneSun = null;
        if (actor != null)
        {
            actor.SetFloat("Speed", 0f);
            actor.applyRootMotion = rootMotion;
        }
        foreach (var previous in sceneListeners)
            if (previous != null) previous.enabled = true;
        if (hideDuringTrack != null) hideDuringTrack.SetActive(trackObjectWasActive);
        if (playerView != null) playerView.enabled = playerViewEnabled;
        if (controller != null) controller.enabled = controllerEnabled;
        if (movement != null) movement.enabled = movementEnabled;
        if (look != null) look.enabled = lookEnabled;
        Chapter1Objectives.Instance?.SetEvidenceOverlay(this, false);
    }

    private void OnDisable() => Finish();

    private void OnGUI()
    {
        if (!IsRunning || PauseMenuController.InputBlocked) return;

        float width = Screen.width;
        float height = Screen.height;
        float bar = height * .13f;
        var previousColor = GUI.color;
        int previousDepth = GUI.depth;
        GUI.depth = -50;
        GUI.color = Color.black;
        GUI.DrawTexture(new Rect(0, 0, width, height * .09f), Texture2D.whiteTexture);
        GUI.DrawTexture(new Rect(0, height - bar, width, bar), Texture2D.whiteTexture);
        GUI.color = Color.white;

        captionStyle ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, wordWrap = true };
        captionStyle.fontSize = Mathf.Max(14, Mathf.RoundToInt(height * (GameSettings.LargeSubtitles ? .032f : .026f)));
        captionStyle.normal.textColor = new Color(.96f, .94f, .89f);
        GUI.Label(new Rect(width * .09f, height - bar, width * .82f, bar * .71f), Current.caption, captionStyle);

        if (totalTime >= .4f)
        {
            skipStyle ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleRight };
            skipStyle.fontSize = Mathf.Max(12, Mathf.RoundToInt(height * .016f));
            skipStyle.normal.textColor = new Color(.72f, .70f, .66f);
            GUI.Label(new Rect(width * .57f, height - bar * .28f, width * .39f, bar * .23f), "[E / Space] Bỏ qua", skipStyle);
        }
        GUI.color = new Color(0f, 0f, 0f, fade);
        GUI.DrawTexture(new Rect(0, 0, width, height), Texture2D.whiteTexture);
        GUI.color = previousColor;
        GUI.depth = previousDepth;
    }
}
