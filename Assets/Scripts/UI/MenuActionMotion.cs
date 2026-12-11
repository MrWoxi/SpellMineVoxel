using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

[RequireComponent(typeof(Button))]
public sealed class MenuActionMotion : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler,
    ISelectHandler, IDeselectHandler, IPointerDownHandler, IPointerUpHandler
{
    [SerializeField] private RawImage highlight;
    [SerializeField] private TMP_Text label;
    [SerializeField] private MenuBackdrop backdrop;
    [SerializeField] private Color normalLabel = new Color32(241, 237, 228, 255);
    [SerializeField] private Color highlightedLabel = new Color32(255, 246, 219, 255);
    [SerializeField, Range(0f, 1f)] private float highlightOpacity = 1f;
    [SerializeField] private bool slideHighlight = true;

    private Button button;
    private bool hovered;
    private bool focused;
    private bool pressed;
    private float intensity;

    private void Awake() => button = GetComponent<Button>();

    private void OnDisable()
    {
        hovered = focused = pressed = false;
        intensity = 0f;
        highlight.color = Color.clear;
        transform.localScale = Vector3.one;
    }

    private void Update()
    {
        bool highlighted = button.IsInteractable() && (hovered || focused);
        float duration = highlighted ? .15f : .24f;
        intensity = Mathf.MoveTowards(intensity, highlighted ? 1f : 0f, Time.unscaledDeltaTime / duration);
        float ease = Mathf.SmoothStep(0f, 1f, intensity);
        highlight.color = new Color(1f, 1f, 1f, ease * highlightOpacity);
        if (slideHighlight)
            highlight.rectTransform.anchoredPosition = new Vector2(Mathf.Lerp(-4f, 0f, ease), 0f);
        label.color = Color.Lerp(normalLabel, highlightedLabel, ease);
        transform.localScale = Vector3.one * (pressed && button.IsInteractable() ? .98f : 1f);
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        hovered = true;
        TriggerBackdrop();
    }

    public void OnPointerExit(PointerEventData eventData) => hovered = false;

    public void OnSelect(BaseEventData eventData)
    {
        focused = eventData is not PointerEventData;
        if (focused)
            TriggerBackdrop();
    }

    public void OnDeselect(BaseEventData eventData) => focused = false;

    public void OnPointerDown(PointerEventData eventData)
    {
        if (eventData.button == PointerEventData.InputButton.Left)
            pressed = true;
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        if (eventData.button == PointerEventData.InputButton.Left)
            pressed = false;
    }

    private void TriggerBackdrop()
    {
        if (backdrop != null && button.IsInteractable())
            backdrop.BreakCliff();
    }
}
