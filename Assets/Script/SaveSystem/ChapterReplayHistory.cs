using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

internal static class ChapterReplayHistory
{
    internal sealed class Point
    {
        internal readonly int Chapter;
        internal readonly string Key;
        internal readonly string Label;
        internal readonly string Scene;

        internal Point(int chapter, string key, string label, string scene = null)
        {
            Chapter = chapter;
            Key = key;
            Label = label;
            Scene = scene;
        }
    }

    internal static readonly Point[] Points =
    {
        new Point(1, "night_awake", "Thức giấc và kiểm tra tiếng động"),
        new Point(1, "door_listened", "Ra hành lang kiểm tra"),
        new Point(1, "hallway_shadow_passed", "Sau khi gặp bóng người"),
        new Point(1, "chapter1_complete", "Sáng hôm sau"),

        new Point(2, "AskLocAboutWoman", "Hỏi chú Lộc về người trong hành lang"),
        new Point(2, "ReturnTo403", "Sắp xếp đồ trong phòng 403"),
        new Point(2, "AskLocAboutPower", "Báo mất điện"),
        new Point(2, "GoToBasement", "Sửa tủ điện", Chapter2Checkpoint.GroundScene),
        new Point(2, "WaitForBasementNoise", "Nghe tiếng động dưới hầm", Chapter2Checkpoint.GroundScene),
        new Point(2, "ReadGalinaLedger", "Đọc sổ của Galina"),
        new Point(2, "FindResidentRecords", "Tìm hồ sơ cư dân"),
        new Point(2, "FindMaintenanceKeys", "Tìm chùm chìa khóa bảo trì"),
        new Point(2, "ClosePanelAfterScare", "Đóng cửa tủ điện"),

        new Point(3, "InvestigateApartment405", "Khám phá căn 405", Chapter2Checkpoint.LobbyScene),
        new Point(3, "InvestigateApartment408", "Phát băng cassette căn 408", Chapter2Checkpoint.LobbyScene),
        new Point(3, "FindViktorArchive", "Tìm ảnh Galina và Viktor", Chapter2Checkpoint.GroundScene),
        new Point(3, "FindViktorFile", "Đọc hồ sơ Viktor"),
        new Point(3, "FindOriginalPlan1982", "Tìm bản vẽ năm 1982"),
        new Point(3, "CompareResidentPlan", "Đối chiếu sơ đồ tầng 4", Chapter2Checkpoint.LobbyScene),

        new Point(4, "Chapter3Complete", "Tìm lối kỹ thuật"),
        new Point(4, "InspectTechnicalSightPort", "Giải khóa nắp kiểm tra"),
        new Point(4, "ReadSurveillanceLedger", "Đọc sổ theo dõi căn 403"),
        new Point(4, "ReturnTo403AtNight", "Về phòng 403 chờ trời tối"),

        new Point(5, "FollowAtticFootsteps", "Theo tiếng chân lên gác"),
        new Point(5, "ExploreSecretArchive", "Khám phá phòng lưu trữ"),
        new Point(5, "Archive403", "Đối chiếu mã tìm hồ sơ 403"),
        new Point(5, "ArchiveExit", "Rời chung cư cùng bằng chứng")
    };

    private static string Folder => Path.Combine(Path.GetDirectoryName(Chapter1Checkpoint.SavePath), "chapter_replays");

    internal static Point FindPoint(Chapter1SaveData save)
    {
        if (save == null) return null;
        if (!save.IsChapter2) return Array.Find(Points, point => point.Key == save.checkpointId);

        var story = save.chapter2;
        string key = story.step;
        if (key == "ExploreSecretArchive")
        {
            var evidence = (Chapter2Progress.ArchiveEvidence)story.archiveEvidence;
            if (story.copiedArchive || story.locConfessed) key = "ArchiveExit";
            else if (evidence.HasFlag(Chapter2Progress.ArchiveEvidence.Photos) && !story.opened403Archive)
                key = "Archive403";
            else if (evidence != 0 || story.opened403Archive)
                return null;
        }
        return Array.Find(Points, point => point.Key == key && (point.Scene == null || point.Scene == save.scenePath));
    }

    internal static Dictionary<Point, Chapter1SaveData> ReadAll()
    {
        var result = new Dictionary<Point, Chapter1SaveData>();
        foreach (var point in Points)
        {
            string path = Path.Combine(Folder, point.Key + ".json");
            if (Chapter1Checkpoint.TryReadFile(path, out var saved) && FindPoint(saved) == point)
                result.Add(point, saved);
        }

        foreach (var save in AvailableLegacySaves())
        {
            var point = FindPoint(save);
            if (point != null && !result.ContainsKey(point)) result.Add(point, save);
        }
        return result;
    }

    private static IEnumerable<Chapter1SaveData> AvailableLegacySaves()
    {
        if (Chapter1Checkpoint.TryReadFile(Chapter1Checkpoint.SavePath, out var active))
            yield return active;
        if (Chapter1Checkpoint.TryReadFile(Chapter1Checkpoint.SavePath + ".bak", out var backup))
            yield return backup;
    }

    internal static void PreserveLegacySaves()
    {
        foreach (var save in AvailableLegacySaves())
            Record(save);
    }

    internal static void Record(Chapter1SaveData save)
    {
        if (Chapter1Continue.IsReplay) return;
        var point = FindPoint(save);
        if (point == null) return;
        try
        {
            string path = Path.Combine(Folder, point.Key + ".json");
            if (Chapter1Checkpoint.TryReadFile(path, out var stored) && FindPoint(stored) == point)
                return;
            Directory.CreateDirectory(Folder);
            string temp = path + ".tmp";
            File.WriteAllText(temp, JsonUtility.ToJson(save, true));
            if (File.Exists(path)) File.Replace(temp, path, null);
            else File.Move(temp, path);
        }
        catch (Exception ex)
        {
            Debug.LogWarning("Chưa lưu được mốc chơi lại " + point.Label + ". " + ex.Message);
        }
    }

    internal static int ChapterOf(Chapter1SaveData save)
    {
        if (save == null || !save.IsChapter2) return 1;
        var story = save.chapter2;
        return story.step switch
        {
            "FollowAtticFootsteps" or "ExploreSecretArchive" or "FinishedStory" => 5,
            _ when Enum.TryParse(story.step, out Chapter2Progress.StoryStep step) &&
                Chapter2Progress.IsAfterBlueprint(step) => 4,
            _ when story.hasMaintenanceKeys && story.step != "ClosePanelAfterScare" => 3,
            _ => 2
        };
    }

    internal static string LabelOf(Chapter1SaveData save)
    {
        var point = FindPoint(save) ?? Array.Find(Points, entry => entry.Key == save.chapter2?.step);
        if (point != null) return point.Label;
        return save.chapter2?.step switch
        {
            "FinishedStory" => "Xem lại kết thúc",
            "ReportPowerRestored" => "Báo chú Lộc đã sửa điện",
            "ReturnTo403AfterRepair" => "Về căn 403 sau khi sửa điện",
            "InvestigateBasementNoise" => "Kiểm tra tiếng động dưới hầm",
            "FindSergeiEvidence" => "Tìm giấy tờ về Mikhail",
            "AskLocAboutGalina" => "Hỏi chú Lộc về Galina",
            "ReturnToGalinaBox" => "Quay lại thùng đồ của Galina",
            "CheckOtherResidentRecords" => "Kiểm tra hồ sơ 405",
            "FindMaintenanceHandover" => "Tìm phiếu bàn giao",
            _ => "Tiếp tục từ mốc đã lưu"
        };
    }
}
