using TMPro;
using UnityEngine;

public class InteractionPromptUI : MonoBehaviour
{
    public static InteractionPromptUI Instance { get; private set; }

    [Header("UI do ban thiet ke trong Canvas")]
    public GameObject promptPanel;
    public TMP_Text keyText;
    public TMP_Text actionText;

    [Header("Dong nhac vali cu - neu con")]
    public GameObject legacyPickupPrompt;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Instance = null;
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            if (promptPanel != null && promptPanel != gameObject)
                promptPanel.SetActive(false);
            enabled = false;
            return;
        }

        Instance = this;

        if (promptPanel == gameObject)
        {
            Debug.LogError(
                "InteractionPromptUI: gan Panel con, khong gan ca GameHUD.",
                this);
            promptPanel = null;
        }

        if (legacyPickupPrompt != null)
            legacyPickupPrompt.SetActive(false);

        Hide();
    }

    public void Show(string action, KeyCode key)
    {
        if (!isActiveAndEnabled || promptPanel == null ||
            keyText == null || actionText == null)
            return;

        keyText.text = key.ToString();
        actionText.text = action;
        promptPanel.SetActive(true);
    }

    public void Hide()
    {
        if (promptPanel != null && promptPanel != gameObject)
            promptPanel.SetActive(false);
    }

    private void OnDisable()
    {
        Hide();
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }
}

