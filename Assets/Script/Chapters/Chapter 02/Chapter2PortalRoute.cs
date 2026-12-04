using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(ApartmentScenePortal))]
public class Chapter2PortalRoute : MonoBehaviour
{
    public string chapter2Scene =
        "Assets/MapMain/Apartment_GroundFloor.unity";

    public string chapter2SpawnId = "Ground_FromFloor4";
    public string chapter2Prompt = "Xuống sảnh quản lý";

    private ApartmentScenePortal portal;
    private string originalScene;
    private string originalSpawn;
    private string originalPrompt;

    private bool applied;
    private bool previousChapter2;

    private void Awake()
    {
        portal = GetComponent<ApartmentScenePortal>();

        originalScene = portal.destinationScene;
        originalSpawn = portal.destinationSpawnId;
        originalPrompt = portal.prompt;
    }

    private void Update()
    {
        bool chapter2 = Chapter2Progress.IsActive;

        if (applied && chapter2 == previousChapter2)
            return;

        applied = true;
        previousChapter2 = chapter2;

        portal.destinationScene =
            chapter2 ? chapter2Scene : originalScene;

        portal.destinationSpawnId =
            chapter2 ? chapter2SpawnId : originalSpawn;

        portal.prompt =
            chapter2 ? chapter2Prompt : originalPrompt;
    }
}