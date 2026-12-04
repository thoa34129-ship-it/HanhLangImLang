using UnityEngine;

[DisallowMultipleComponent]
public sealed class Chapter4HatchCombination : MonoBehaviour
{
    [SerializeField, Range(0, 9999)] private int branchCode;
    [SerializeField] private GameObject padlock;
    [SerializeField] private GameObject hasp;
    [SerializeField] private Transform[] wheels;
    [SerializeField] private Transform inspectionPose;
    [SerializeField] private Light inspectionLight;
    [SerializeField] private AnimationClip shackleOpen;
    [SerializeField] private AnimationClip lockedRattle;
    [SerializeField] private AnimationClip haspOpen;
    [SerializeField] private AudioClip wheelClick;
    [SerializeField] private AudioClip unlockClick;
    [SerializeField] private AudioClip jammedClick;
    [SerializeField] private AudioSource audioSource;

    private const float WheelStep = 36f;
    private readonly int[] digits = new int[4];
    private readonly float[] angles = new float[4];
    private readonly float[] targets = new float[4];
    private readonly Quaternion[] wheelRest = new Quaternion[4];
    private Vector3 padlockRest;
    private int selected;
    private float releaseTime = -1f;
    private float rattleTime = -1f;
    private bool lockedMessage;
    [SerializeField] private Font interfaceFont;
    private Chapter4PuzzleUI ui;

    internal bool IsUnlocked { get; private set; }
    internal bool IsReady => inspectionPose != null && padlock != null && hasp != null &&
        wheels != null && wheels.Length == digits.Length && System.Array.TrueForAll(wheels, wheel => wheel != null);

    private void Awake()
    {
        if (!IsReady) return;

        padlockRest = padlock.transform.localPosition;
        for (int index = 0; index < digits.Length; index++)
        {
            wheelRest[index] = wheels[index].localRotation;
            angles[index] = targets[index] = digits[index] * WheelStep;
        }
        UpdateWheels(0f);
    }

    internal void Show(Camera camera, bool lit)
    {
        camera.transform.SetPositionAndRotation(inspectionPose.position, inspectionPose.rotation);
        camera.fieldOfView = 30f;
        camera.nearClipPlane = .018f;
        if (inspectionLight != null) inspectionLight.enabled = lit;
    }

    internal void StopReading()
    {
        if (inspectionLight != null) inspectionLight.enabled = false;
        lockedMessage = false;
    }

    internal void RestoreUnlocked()
    {
        IsUnlocked = true;
        if (haspOpen != null) haspOpen.SampleAnimation(hasp, haspOpen.length);
        padlock.SetActive(false);
    }

    internal void ReadInput()
    {
        if (releaseTime >= 0f) return;
        if (Input.GetKeyDown(KeyCode.A) || Input.GetKeyDown(KeyCode.LeftArrow)) SelectWheel(-1);
        if (Input.GetKeyDown(KeyCode.D) || Input.GetKeyDown(KeyCode.RightArrow)) SelectWheel(1);
        if (Input.GetKeyDown(KeyCode.W) || Input.GetKeyDown(KeyCode.UpArrow)) TurnWheel(1);
        if (Input.GetKeyDown(KeyCode.S) || Input.GetKeyDown(KeyCode.DownArrow)) TurnWheel(-1);
        if (Input.GetKeyDown(KeyCode.E)) TryRelease();
    }

    private void SelectWheel(int direction)
    {
        selected = (selected + direction + digits.Length) % digits.Length;
    }

    private void TurnWheel(int direction)
    {
        lockedMessage = false;
        digits[selected] = (digits[selected] + direction + 10) % 10;
        targets[selected] += WheelStep * direction;
        Play(wheelClick, .24f);
    }

    private void TryRelease()
    {
        int entered = 1000 * digits[0] + 100 * digits[1] + 10 * digits[2] + digits[3];
        if (entered != branchCode)
        {
            lockedMessage = true;
            rattleTime = 0f;
            Play(jammedClick, .43f);
            return;
        }

        rattleTime = -1f;
        lockedMessage = false;
        releaseTime = 0f;
        Play(unlockClick, .65f);
    }

    private void LateUpdate()
    {
        if (!IsReady || IsUnlocked || PauseMenuController.InputBlocked) return;

        float delta = PauseClock.DeltaTime;
        UpdateWheels(delta);

        if (releaseTime >= 0f)
        {
            releaseTime += delta;
            float shackleDuration = shackleOpen != null ? shackleOpen.length : .35f;
            float haspDuration = haspOpen != null ? haspOpen.length : .5f;
            if (shackleOpen != null)
                shackleOpen.SampleAnimation(padlock, Mathf.Min(releaseTime, shackleDuration));

            float unhang = Mathf.Clamp01((releaseTime - shackleDuration) / .18f);
            padlock.transform.localPosition = padlockRest + .082f * unhang * Vector3.down;
            float haspTime = Mathf.Max(0f, releaseTime - shackleDuration - .18f);
            if (haspOpen != null)
                haspOpen.SampleAnimation(hasp, Mathf.Min(haspTime, haspDuration));
            if (haspTime >= haspDuration) RestoreUnlocked();
            return;
        }

        if (rattleTime < 0f || lockedRattle == null) return;
        rattleTime += delta;
        lockedRattle.SampleAnimation(padlock, Mathf.Min(rattleTime, lockedRattle.length));
        if (rattleTime >= lockedRattle.length)
        {
            padlock.transform.localPosition = padlockRest;
            rattleTime = -1f;
        }
    }

    private void UpdateWheels(float delta)
    {
        for (int index = 0; index < digits.Length; index++)
        {
            angles[index] = Mathf.MoveTowards(angles[index], targets[index], 460f * delta);
            wheels[index].localRotation = wheelRest[index] * Quaternion.AngleAxis(angles[index], Vector3.right);
        }
    }

    private void Play(AudioClip clip, float volume)
    {
        if (audioSource != null && clip != null) audioSource.PlayOneShot(clip, volume);
    }

    internal void Draw(string branch, bool lit)
    {
        ui ??= new Chapter4PuzzleUI(interfaceFont);
        ui.Begin();
        var panel = new Rect((ui.Width - 720) * .5f, ui.Height - 184, 720, 163);
        ui.Backdrop(panel);
        ui.Text(new Rect(panel.x + 16, panel.y + 6, panel.width - 32, 31),
            "Nắp " + branch + "  ·  Đọc bốn số trên ống từ trên xuống", 20);

        const float slot = 56;
        float start = panel.center.x - slot * digits.Length * .5f;
        for (int index = 0; index < digits.Length; index++)
        {
            bool focused = index == selected;
            string number = digits[index].ToString();
            ui.Text(new Rect(start + index * slot, panel.y + 38, slot, 41),
                focused ? "[" + number + "]" : number, 30, bold: focused);
        }

        string status = lockedMessage ? "Sai mã. Kiểm tra lại thứ tự các số." :
            releaseTime >= 0f ? "Đã mở chốt." : !lit ? "[F] Bật đèn pin để nhìn rõ khóa." : "";
        ui.Text(new Rect(panel.x + 16, panel.y + 84, panel.width - 32, 30), status, 18);
        ui.Text(new Rect(panel.x + 16, panel.y + 121, panel.width - 32, 31),
            "[A / D] Chọn vòng    [W / S] Xoay số    [E] Thử chốt    [Q] Lùi ra", 18);
        ui.End();
    }
}
