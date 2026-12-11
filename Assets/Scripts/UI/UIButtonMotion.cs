using UnityEngine;
using UnityEngine.EventSystems;

public class UIButtonMotion : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, ISelectHandler, IDeselectHandler
{
    [SerializeField] private float selectedScale = 1.025f;
    [SerializeField] private float speed = 14f;

    private Vector3 targetScale = Vector3.one;

    private void OnEnable()
    {
        transform.localScale = Vector3.one;
        targetScale = Vector3.one;
    }

    private void Update()
    {
        transform.localScale = Vector3.Lerp(transform.localScale, targetScale, Time.unscaledDeltaTime * speed);
    }

    public void OnPointerEnter(PointerEventData eventData) => SetSelected(true);
    public void OnPointerExit(PointerEventData eventData) => SetSelected(false);
    public void OnSelect(BaseEventData eventData) => SetSelected(true);
    public void OnDeselect(BaseEventData eventData) => SetSelected(false);

    private void SetSelected(bool selected)
    {
        targetScale = Vector3.one * (selected ? selectedScale : 1f);
    }
}
