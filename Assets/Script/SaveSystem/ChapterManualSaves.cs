using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;

internal static class ChapterManualSaves
{
    internal const string UnavailableText = "Chỉ lưu được khi đang khám phá và đứng vững.";
    internal const int MaxNameLength = 48;
    private const int ChapterCount = 5;

    private static string SlotPath(int chapter) => Path.Combine(
        Path.GetDirectoryName(Chapter1Checkpoint.SavePath), "manual_saves", $"chapter_{chapter}.json");

    internal static bool CanSave()
    {
        if (!Application.isPlaying || !PauseMenuController.IsPaused || Chapter1Continue.IsReplay)
            return false;

        if (Chapter2Progress.IsActive)
            return Chapter2Checkpoint.Instance?.CanSaveManually() == true;
        return UnityEngine.Object.FindObjectOfType<Chapter1Checkpoint>()?.CanSaveManually() == true;
    }

    internal static bool CanCapturePlayer()
    {
        var player = ApartmentSceneTraveller.Instance;
        if (player == null || Chapter2Inventory.IsOpen) return false;
        var controller = player.GetComponent<CharacterController>();
        var view = player.GetComponentInChildren<FirstPersonCamera>(true);
        return controller != null && controller.enabled && HasFloor(player, controller) &&
            view != null && view.enabled && !view.lockLook && view.dialogueTarget == null &&
            Chapter2Checkpoint.SafePosition(player, player.transform.position, player.transform.eulerAngles.y);
    }

    private static bool HasFloor(ApartmentSceneTraveller player, CharacterController controller)
    {
        if (controller.isGrounded) return true;
        Bounds bounds = controller.bounds;
        Vector3 feet = new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
        var hits = Physics.RaycastAll(feet + Vector3.up * .06f, Vector3.down, .18f,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        foreach (var hit in hits)
            if (!hit.transform.IsChildOf(player.transform) && hit.normal.y > .5f) return true;
        return false;
    }

    internal static string ExistingName()
    {
        var story = Chapter2Progress.Instance;
        int chapter = story == null ? 1 : ChapterReplayHistory.ChapterOf(
            new Chapter1SaveData { version = 2, chapter2 = story.CaptureCheckpoint() });
        string path = SlotPath(chapter);
        return TryReadSlot(path, chapter, out var data) || TryReadSlot(path + ".bak", chapter, out data)
            ? data.saveName : null;
    }

    internal static bool Save(string name, out string message)
    {
        if (!CanSave())
        {
            message = UnavailableText;
            return false;
        }

        name = name?.Trim();
        if (string.IsNullOrEmpty(name) || name.Length > MaxNameLength)
        {
            message = $"Nhập tên từ 1 đến {MaxNameLength} ký tự.";
            return false;
        }

        var data = Chapter2Progress.IsActive
            ? Chapter2Checkpoint.Instance.CaptureManualSave()
            : UnityEngine.Object.FindObjectOfType<Chapter1Checkpoint>().CaptureManualSave();
        if (data == null)
        {
            message = "Chưa lưu được tiến trình.";
            return false;
        }

        var view = ApartmentSceneTraveller.Instance.GetComponentInChildren<FirstPersonCamera>(true);
        data.manualSave = true;
        data.saveName = name;
        data.viewPitch = Mathf.DeltaAngle(0f, view.transform.localEulerAngles.x);
        data.savedUtc = DateTimeOffset.UtcNow.ToString("O", CultureInfo.InvariantCulture);
        int chapter = ChapterReplayHistory.ChapterOf(data);
        try
        {
            Chapter1Checkpoint.WriteSaveFile(SlotPath(chapter), data);
            message = $"Đã lưu Chương {chapter} · {DisplayTime(data)}";
            return true;
        }
        catch (Exception exception)
        {
            Debug.LogError("Không ghi được bản lưu thủ công: " + exception.Message);
            message = "Không lưu được. Kiểm tra bộ nhớ và thử lại.";
            return false;
        }
    }

    internal static Dictionary<int, Chapter1SaveData> ReadAll()
    {
        var saves = new Dictionary<int, Chapter1SaveData>();
        for (int chapter = 1; chapter <= ChapterCount; chapter++)
        {
            string path = SlotPath(chapter);
            if (TryReadSlot(path, chapter, out var data) || TryReadSlot(path + ".bak", chapter, out data))
                saves.Add(chapter, data);
        }
        return saves;
    }

    private static bool TryReadSlot(string path, int chapter, out Chapter1SaveData data) =>
        Chapter1Checkpoint.TryReadFile(path, out data) && data.manualSave &&
        !float.IsNaN(data.viewPitch) && !float.IsInfinity(data.viewPitch) &&
        ChapterReplayHistory.ChapterOf(data) == chapter;

    internal static DateTimeOffset SavedAt(Chapter1SaveData data) =>
        DateTimeOffset.TryParse(data.savedUtc, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal,
            out var time) ? time : DateTimeOffset.MinValue;

    internal static string DisplayName(Chapter1SaveData data) =>
        string.IsNullOrWhiteSpace(data.saveName) ? ChapterReplayHistory.LabelOf(data) : data.saveName;

    internal static string DisplayTime(Chapter1SaveData data)
    {
        DateTimeOffset time = SavedAt(data);
        return time == DateTimeOffset.MinValue ? "" :
            time.ToLocalTime().ToString("HH:mm:ss · dd/MM/yyyy", CultureInfo.InvariantCulture);
    }

    internal static void RestoreView(Chapter1SaveData data, ApartmentSceneTraveller player)
    {
        if (!data.manualSave || Chapter1Continue.IsReplay || player == null) return;
        var view = player.GetComponentInChildren<FirstPersonCamera>(true);
        if (view != null) view.RestoreSavedPitch(data.viewPitch);
    }
}
