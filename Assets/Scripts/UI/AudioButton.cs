using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

[RequireComponent(typeof(Button))]
public class AudioButton : MonoBehaviour, IPointerEnterHandler
{
    [SerializeField] private AudioClip HoverFx;
    [SerializeField] private AudioClip ClickFx;

    private Button button;

    private void Awake()
    {
        button = GetComponent<Button>();
        button.onClick.AddListener(ClickSound);
    }

    private void OnDestroy()
    {
        if (button != null)
        {
            button.onClick.RemoveListener(ClickSound);
        }
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (button.IsInteractable())
        {
            HoverSound();
        }
    }

    public void HoverSound()
    {
        if (AudioManager.Instance != null)
        {
            AudioManager.Instance.PlayUi(false, HoverFx);
        }
    }

    public void ClickSound()
    {
        if (AudioManager.Instance != null)
        {
            AudioManager.Instance.PlayUi(true, ClickFx);
        }
    }
}
