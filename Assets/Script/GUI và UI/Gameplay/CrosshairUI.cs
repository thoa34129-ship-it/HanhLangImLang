using UnityEngine;
using UnityEngine.UI;

[DefaultExecutionOrder(1000)]
public class CrosshairUI : MonoBehaviour
{
    [Header("Chấm tâm trong GameHUD")]
    [SerializeField] private Image dot;

    [Header("Màu bình thường và khi hiện gợi ý E")]
    [SerializeField]
    private Color normalColor =
        new Color(0.90f, 0.89f, 0.85f, 0.55f);

    [SerializeField]
    private Color interactionColor =
        new Color(1f, 0.97f, 0.88f, 1f);

    private ApartmentSceneTraveller cachedPlayer;
    private PlayerMovement movement;
    private FirstPersonCamera playerLook;

    private void Awake()
    {
        if (dot == null)
            dot = GetComponent<Image>();

        if (dot != null)
        {
            dot.raycastTarget = false;
            dot.enabled = false;
        }
    }

    private void LateUpdate()
    {
        if (dot == null)
            return;

        var player = ApartmentSceneTraveller.Instance;

        // Tìm lại điều khiển nếu Player thay đổi khi chuyển map.
        if (cachedPlayer != player)
        {
            cachedPlayer = player;

            movement = player != null
                ? player.GetComponent<PlayerMovement>()
                : null;

            playerLook = player != null
                ? player.GetComponentInChildren<FirstPersonCamera>(true)
                : null;
        }

        var opening = OpeningGuidance.Instance;

        bool canShow =
            player != null &&
            player.PlayerCamera != null &&
            !player.IsTravelling &&
            !PauseMenuController.InputBlocked &&
            Time.timeScale > 0f &&
            Cursor.lockState == CursorLockMode.Locked &&
            movement != null &&
            movement.isActiveAndEnabled &&
            playerLook != null &&
            playerLook.isActiveAndEnabled &&
            !playerLook.lockLook &&
            playerLook.dialogueTarget == null &&
            !NPCDialogue.AnyDialogueActive &&
            (opening == null || !opening.BlocksWorldInteraction);

        dot.enabled = canShow;

        if (!canShow)
            return;

        var prompt = InteractionPromptUI.Instance;

        bool hasInteraction =
            prompt != null &&
            prompt.isActiveAndEnabled &&
            prompt.promptPanel != null &&
            prompt.promptPanel.activeInHierarchy;

        dot.color = hasInteraction
            ? interactionColor
            : normalColor;
    }

    private void OnDisable()
    {
        if (dot != null)
            dot.enabled = false;
    }
}