using UnityEngine;
using UnityEngine.SceneManagement;
using Ending = Chapter2Progress.StoryEnding;
using Sequence = Chapter5EndingCinematic.Sequence;
using Result = Chapter5EndingCinematic.Result;

[DefaultExecutionOrder(950)]
[DisallowMultipleComponent]
public sealed class Chapter5EndingPresentation : MonoBehaviour
{
    [SerializeField] private bool isExterior;
    [SerializeField] private Chapter5EndingCinematic cinematic;

    private enum Stage { Waiting, Cinematic, Travelling, Summary, Epilogue }
    private Stage stage;
    private float acceptInputAt;
    private Ending currentEnding;
    private Sequence? currentSequence;
    private readonly ChapterStoryCard card = new ChapterStoryCard();

    private void LateUpdate()
    {
        var story = Chapter2Progress.Instance;
        var player = ApartmentSceneTraveller.Instance;
        if (story == null || story.Step != Chapter2Progress.StoryStep.FinishedStory ||
            Chapter1Continue.IsLoading || player == null || player.IsTravelling || PauseMenuController.InputBlocked)
            return;

        switch (stage)
        {
            case Stage.Waiting:
                Begin(player, story.Ending);
                break;
            case Stage.Cinematic:
                var result = cinematic.Tick();
                if (result == Result.Playing) break;
                cinematic.Finish();
                FinishScene(player, result == Result.Skipped);
                break;
            case Stage.Epilogue:
                if (cinematic.Tick() == Result.Playing) break;
                cinematic.Finish();
                stage = Stage.Travelling;
                MainMenuActions.ReturnFromGameplay(player);
                break;
            case Stage.Summary:
                if (Time.unscaledTime >= acceptInputAt &&
                    (Input.GetKeyDown(KeyCode.E) || Input.GetKeyDown(KeyCode.Space)))
                {
                    PlayerInteractor.ConsumeThisFrame();
                    ReturnToMenu(player);
                }
                break;
        }
    }

    private void Begin(ApartmentSceneTraveller player, Ending ending)
    {
        currentEnding = ending;
        if (ending == Ending.Dawn) SetClock(6.35f);
        else if (isExterior) SetClock(23.5f);

        string scene = SceneManager.GetActiveScene().path;
        if (ending == Ending.LocalPolice && scene == Chapter2Checkpoint.GroundScene)
            EnsureSaved(ending);

        currentSequence = ending switch
        {
            Ending.Escape when isExterior => Sequence.EscapeStreet,
            Ending.Escape when scene == Chapter2Checkpoint.LobbyScene => Sequence.Empty403,
            Ending.LocalPolice when scene == Chapter2Checkpoint.GroundScene => Sequence.Police,
            Ending.LocHelps when scene == Chapter2Checkpoint.GroundScene => Sequence.Loc,
            Ending.Dawn when isExterior => Sequence.Dawn,
            _ => null
        };

        if (currentSequence.HasValue && cinematic != null && cinematic.Begin(player, currentSequence.Value))
        {
            stage = Stage.Cinematic;
            return;
        }

        FinishScene(player, skipped: true);
    }

    private void FinishScene(ApartmentSceneTraveller player, bool skipped)
    {
        if (currentSequence == Sequence.EscapeStreet && !skipped &&
            player.TravelTo(Chapter2Checkpoint.LobbyScene, "Hall_FromTown"))
        {
            stage = Stage.Travelling;
            return;
        }
        if (currentSequence == Sequence.Loc &&
            player.TravelTo("Assets/MapMain/Town.unity", "Town_FromLobby"))
        {
            stage = Stage.Travelling;
            return;
        }

        stage = Stage.Summary;
        acceptInputAt = Time.unscaledTime + .35f;
    }

    private void ReturnToMenu(ApartmentSceneTraveller player)
    {
        EnsureSaved(currentEnding);
        if (currentEnding == Ending.Dawn && isExterior && cinematic != null &&
            cinematic.Begin(player, Sequence.Epilogue))
        {
            stage = Stage.Epilogue;
            return;
        }

        stage = Stage.Travelling;
        MainMenuActions.ReturnFromGameplay(player);
    }

    private static void EnsureSaved(Ending ending)
    {
        if (Chapter1Continue.IsReplay) return;
        if (!Chapter1Checkpoint.TryRead(out var data) || data.chapter2?.ending != (int)ending)
            Chapter2Checkpoint.Instance?.WriteCheckpoint();
    }

    private static void SetClock(float hour)
    {
        var clock = FindObjectOfType<DayNightCycle>(true);
        if (clock == null) return;
        clock.useComputerClock = false;
        clock.runClock = false;
        clock.hour = hour;
    }

    private void OnGUI()
    {
        if (stage != Stage.Summary || PauseMenuController.InputBlocked ||
            ApartmentSceneTraveller.Instance?.IsTravelling == true)
            return;

        string title;
        string summary;
        switch (currentEnding)
        {
            case Ending.Escape:
                title = "MÀN ĐÊM NUỐT CHỬNG";
                summary = "Lâm gục xuống trên con phố vắng của Velarsk. Sáng hôm sau, phòng 403 lại trống. Chú Lộc lặng lẽ quét trước sảnh.";
                break;
            case Ending.LocalPolice:
                title = "LỜI KẾT LUẬN SAI LẦM";
                summary = "Cảnh sát địa phương xếp hồ sơ Galina và Viktor vào một vụ cũ. Họ đổ tiếng động cho chuột trong đường ống. Lâm chuyển đi, vẫn giật mình trước mỗi tiếng gõ.";
                break;
            case Ending.LocHelps:
                title = "BÓC TRẦN BÓNG TỐI";
                summary = "Chú Lộc giúp Lâm mang hồ sơ ra ngoài. Cảnh sát tỉnh phong tỏa chung cư để điều tra. Người đứng sau bức tường đêm đó vẫn chưa rõ là ai.";
                break;
            default:
                title = "HÀNH LANG IM LẶNG";
                summary = "Lâm rời Velarsk trong ánh bình minh với bản sao hồ sơ. Cuộc điều tra bắt đầu. Người vừa viết dòng cuối cùng trong cuốn sổ vẫn biệt tăm.";
                break;
        }

        card.Draw(title, summary, "HOÀN THÀNH CHƯƠNG 5  ·  [E / Space] Về menu", true);
    }
}
