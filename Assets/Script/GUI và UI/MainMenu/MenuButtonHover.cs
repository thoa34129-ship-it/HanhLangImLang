using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using TMPro;

[RequireComponent(typeof(Button))]
public class MenuButtonHover : MonoBehaviour,
    IPointerEnterHandler, IPointerExitHandler
{
    private TMP_Text label;
    private Button button;
    private Color originalColor;
    private FontStyles originalStyle;

    private void Awake()
    {
        button = GetComponent<Button>();
        label = GetComponentInChildren<TMP_Text>(true);

        if (label == null) return;

        originalColor = label.color;
        originalStyle = label.fontStyle;
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (label == null || !button.interactable) return;

        label.color = Color.white;
        label.fontStyle = originalStyle | FontStyles.Underline;
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        Restore();
    }

    private void OnDisable()
    {
        Restore();
    }

    private void Restore()
    {
        if (label == null) return;

        label.color = originalColor;
        label.fontStyle = originalStyle;
    }
}