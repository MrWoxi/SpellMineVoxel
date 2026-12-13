using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using Image = UnityEngine.UI.Image;

internal static class FinaleView
{
    internal static GameObject Hint(int required)
    {
        var root = Overlay();
        var panel = Box(root.transform, "Resistance", 730, 64, -185, new Color32(13, 18, 38, 235));
        Label(panel, $"Для разрушения ядра нужен уровень разрушения {required}", 24, 0, WorkshopCounter.Gold);
        return root;
    }

    internal static GameObject Victory(int seconds, long blocks)
    {
        var root = Overlay();
        var shade = root.AddComponent<Image>();
        shade.color = new Color32(5, 9, 23, 205);
        var rim = Box(root.transform, "Gold rim", 704, 434, 0, WorkshopCounter.Gold);
        var panel = Box(rim, "Victory", 700, 430, 0, new Color32(20, 26, 47, 255));
        Label(panel, "ЭКСПЕДИЦИЯ ЗАВЕРШЕНА", 20, 148, new Color32(124, 224, 252, 255));
        Label(panel, "Ядро разрушено", 52, 88, WorkshopCounter.Gold);
        Label(panel, $"Время экспедиции    {seconds / 3600:00}:{seconds / 60 % 60:00}:{seconds % 60:00}", 26, 2, Color.white);
        Label(panel, $"Добыто блоков    {blocks}", 26, -42, Color.white);
        Action(panel, "Новая экспедиция", -154, WorkshopCounter.Gold, Color.black, SceneLoader.LoadGame);
        Action(panel, "Главное меню", 154, new Color32(53, 65, 98, 255), Color.white, SceneLoader.LoadMenu);
        return root;
    }

    private static GameObject Overlay()
    {
        var root = new GameObject("Expedition Overlay", typeof(RectTransform), typeof(Canvas),
            typeof(CanvasScaler), typeof(GraphicRaycaster));
        var canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 800;
        var scaler = root.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1200, 800);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        return root;
    }

    private static RectTransform Box(Transform parent, string name, float width, float height, float y, Color color)
    {
        var image = new GameObject(name, typeof(RectTransform)).AddComponent<Image>();
        image.transform.SetParent(parent, false);
        image.color = color;
        image.rectTransform.sizeDelta = new Vector2(width, height);
        image.rectTransform.anchoredPosition = new Vector2(0, y);
        return image.rectTransform;
    }

    private static void Label(RectTransform parent, string text, float size, float y, Color color)
    {
        var label = new GameObject("Label", typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
        label.transform.SetParent(parent, false);
        label.rectTransform.sizeDelta = new Vector2(parent.sizeDelta.x, size * 1.4f);
        label.rectTransform.anchoredPosition = new Vector2(0, y);
        label.font = Resources.Load<WorkshopTheme>("WorkshopTheme").Font;
        label.fontSize = size;
        label.alignment = TextAlignmentOptions.Center;
        label.color = color;
        label.text = text;
        label.raycastTarget = false;
    }

    private static void Action(RectTransform parent, string text, float x, Color color, Color ink, UnityAction click)
    {
        var box = Box(parent, text, 286, 68, -137, color);
        box.anchoredPosition += Vector2.right * x;
        var button = box.gameObject.AddComponent<Button>();
        button.targetGraphic = box.GetComponent<Image>();
        button.onClick.AddListener(click);
        Label(box, text, 24, 0, ink);
    }
}
