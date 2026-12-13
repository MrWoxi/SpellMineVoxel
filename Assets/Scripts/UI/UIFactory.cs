using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Button = UnityEngine.UI.Button;
using Image = UnityEngine.UI.Image;

public static class UIFactory
{
    public static GameObject CreateOverlayCanvas(string name, int sortingOrder, Vector2 referenceResolution,
        CanvasScaler.ScreenMatchMode screenMatchMode, bool receivesInput, float matchWidthOrHeight = 0f)
    {
        var root = receivesInput
            ? new GameObject(name, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster))
            : new GameObject(name, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        var canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = sortingOrder;
        var scaler = root.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = referenceResolution;
        scaler.screenMatchMode = screenMatchMode;
        scaler.matchWidthOrHeight = matchWidthOrHeight;
        return root;
    }

    public static RectTransform CreateRect(string name, Transform parent, int layer = 0)
    {
        var root = new GameObject(name, typeof(RectTransform)) { layer = layer };
        var rect = (RectTransform)root.transform;
        rect.SetParent(parent, false);
        return rect;
    }

    internal static RectTransform CreateRect(string name, Transform parent, Vector2 anchor, Vector2 pivot,
        Vector2 position, Vector2 size)
    {
        var rect = CreateRect(name, parent);
        rect.anchorMin = rect.anchorMax = anchor;
        rect.pivot = pivot;
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        return rect;
    }

    internal static RectTransform TopLeftRect(Transform parent, string name, float x, float y, float width, float height)
    {
        var rect = CreateRect(name, parent);
        SetTopLeft(rect, x, y, width, height);
        return rect;
    }

    internal static void SetTopLeft(RectTransform rect, float x, float y, float width, float height)
    {
        rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.up;
        rect.anchoredPosition = new Vector2(x, -y);
        rect.sizeDelta = new Vector2(width, height);
    }

    internal static void Stretch(RectTransform rect)
        => SetBounds(rect, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

    public static void SetBounds(RectTransform rect, Vector2 anchorMin, Vector2 anchorMax,
        Vector2 offsetMin, Vector2 offsetMax)
    {
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.offsetMin = offsetMin;
        rect.offsetMax = offsetMax;
    }

    public static Image AddImage(RectTransform rect, Color color, Sprite sprite = null, bool raycastTarget = false)
    {
        var image = rect.gameObject.AddComponent<Image>();
        image.sprite = sprite;
        image.color = color;
        image.raycastTarget = raycastTarget;
        return image;
    }

    public static TextMeshProUGUI AddText(RectTransform rect, TMP_FontAsset font, float size, Color color,
        TextAlignmentOptions alignment, bool raycastTarget = false)
    {
        var text = rect.gameObject.AddComponent<TextMeshProUGUI>();
        if (font != null) text.font = font;
        text.fontSize = size;
        text.color = color;
        text.alignment = alignment;
        text.raycastTarget = raycastTarget;
        return text;
    }

    public static Button AddButton(RectTransform rect, Graphic target)
    {
        var button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = target;
        return button;
    }
}
