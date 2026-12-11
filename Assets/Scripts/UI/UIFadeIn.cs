using UnityEngine;

[RequireComponent(typeof(CanvasGroup))]
public class UIFadeIn : MonoBehaviour
{
    [SerializeField] private float duration = 0.3f;
    [SerializeField] private float startOffset = 18f;

    private CanvasGroup canvasGroup;
    private RectTransform rectTransform;
    private Vector2 restingPosition;
    private float elapsed;

    private void Awake()
    {
        canvasGroup = GetComponent<CanvasGroup>();
        rectTransform = transform as RectTransform;
        restingPosition = rectTransform.anchoredPosition;
    }

    private void OnEnable()
    {
        if (canvasGroup == null)
            canvasGroup = GetComponent<CanvasGroup>();
        if (rectTransform == null)
            rectTransform = transform as RectTransform;

        elapsed = 0f;
        canvasGroup.alpha = 0f;
        rectTransform.anchoredPosition = restingPosition + Vector2.down * startOffset;
    }

    private void Update()
    {
        elapsed += Time.unscaledDeltaTime;
        float t = Mathf.Clamp01(elapsed / duration);
        float eased = 1f - Mathf.Pow(1f - t, 3f);
        canvasGroup.alpha = eased;
        rectTransform.anchoredPosition = Vector2.Lerp(restingPosition + Vector2.down * startOffset, restingPosition, eased);
    }
}
