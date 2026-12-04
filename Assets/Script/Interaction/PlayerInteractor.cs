using UnityEngine;

// Chạy sau các script hội thoại thông thường.
[DefaultExecutionOrder(500)]
public class PlayerInteractor : MonoBehaviour
{
    [Header("Để trống để tự tìm Camera")]
    public Camera playerCamera;
    public KeyCode interactionKey = KeyCode.E;

    private PlayerMovement movement;
    private static int consumedFrame = -1;

    [RuntimeInitializeOnLoadMethod(
        RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        consumedFrame = -1;
    }

    public static void ConsumeThisFrame()
    {
        consumedFrame = Time.frameCount;
    }

    private void Awake()
    {
        movement = GetComponent<PlayerMovement>();
    }

    private void LateUpdate()
    {
        if (PauseMenuController.InputBlocked)
            return;
        var ui = InteractionPromptUI.Instance;

        if (playerCamera == null)
        {
            var traveller = ApartmentSceneTraveller.Instance;

            playerCamera = traveller != null
                ? traveller.PlayerCamera
                : Camera.main;
        }

        var travel = ApartmentSceneTraveller.Instance;
        var opening = OpeningGuidance.Instance;

        bool blocked =
            consumedFrame == Time.frameCount ||
            Chapter2Progress.Instance?.Step == Chapter2Progress.StoryStep.FinishedStory ||
            playerCamera == null ||
            Time.timeScale <= 0f ||
            Cursor.lockState != CursorLockMode.Locked ||
            (travel != null && travel.IsTravelling) ||
            (movement != null && !movement.enabled) ||
            NPCDialogue.AnyDialogueActive ||
            Chapter2LedgerReader.AnyReading ||
            (opening != null && opening.BlocksWorldInteraction);

        if (blocked)
        {
            if (ui != null)
                ui.Hide();

            return;
        }

        var hand = PlayerHandHold.Instance;
        bool handBlocks = hand != null && hand.BlocksWorldInteraction;

        IWorldInteraction chosen = null;
        int bestPriority = int.MinValue;
        float bestDistance = float.PositiveInfinity;

        foreach (var owner in WorldInteractionRegistry.Entries)
        {
            if (owner == null || !owner.isActiveAndEnabled)
                continue;

            if (handBlocks && (!(owner is DoorInteractable door) || !door.CanUnlockWithHeldKey))
                continue;

            var candidate = owner as IWorldInteraction;

            if (candidate == null || !candidate.CanInteract())
                continue;

            int priority = candidate.InteractionPriority;

            float distance = (
                candidate.InteractionPosition -
                playerCamera.transform.position).sqrMagnitude;

            if (priority > bestPriority ||
                (priority == bestPriority &&
                 distance < bestDistance))
            {
                chosen = candidate;
                bestPriority = priority;
                bestDistance = distance;
            }
        }

        if (chosen == null && handBlocks)
        {
            if (hand.CanStowKey)
            {
                if (ui != null)
                    ui.Show("Cất chìa khóa", interactionKey);

                if (Input.GetKeyDown(interactionKey) ||
                    Input.GetMouseButtonDown(0))
                {
                    ConsumeThisFrame();
                    hand.PutAwayKey();

                    if (ui != null)
                        ui.Hide();
                }
            }
            else if (ui != null)
            {
                ui.Hide();
            }

            return;
        }

        if (chosen is DoorInteractable roomDoor && roomDoor.NeedsRoomKeyFromInventory)
        {
            if (ui != null)
                ui.Show(roomDoor.GetInteractionText(), Chapter2Inventory.ToggleKey);

            return;
        }

        if (chosen == null)
        {
            if (ui != null)
            {
                if (Chapter2Inventory.ShouldShowChapter1Hint(travel))
                    ui.Show("Mở túi đồ", Chapter2Inventory.ToggleKey);
                else
                    ui.Hide();
            }

            return;
        }

        // Kiểm tra đèn nếu đối tượng này có điều kiện ngủ.
        var chosenOwner = chosen as MonoBehaviour;

        var sleepRule = chosenOwner != null
            ? chosenOwner.GetComponent<SleepLightRequirement>()
            : null;

        string reason = "";

        bool canProceed =
            sleepRule == null ||
            !sleepRule.isActiveAndEnabled ||
            sleepRule.CanSleep(out reason);

        if (ui != null)
        {
            ui.Show(
                canProceed
                    ? chosen.GetInteractionText()
                    : reason,
                interactionKey);
        }

        if (Input.GetKeyDown(interactionKey))
        {
            ConsumeThisFrame();

            if (!canProceed)
            {
                if (opening != null)
                    opening.TryShowThought(reason, 3f, true);

                if (ui != null)
                    ui.Hide();

                return;
            }

            chosen.Interact();

            if (ui != null)
                ui.Hide();
        }
    }

    private void OnDisable()
    {
        if (InteractionPromptUI.Instance != null)
            InteractionPromptUI.Instance.Hide();
    }
}