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
        Label(panel, $"Для разрушения ядра нужен уровень разрушения {required}", 24, 0, TradingView.Gold);
        return root;
    }

    internal static GameObject Victory(int seconds, long blocks)
    {
        var root = Overlay();
        UIFactory.AddImage((RectTransform)root.transform, new Color32(5, 9, 23, 205), raycastTarget: true);
        var rim = Box(root.transform, "Gold rim", 704, 434, 0, TradingView.Gold);
        var panel = Box(rim, "Victory", 700, 430, 0, new Color32(20, 26, 47, 255));
        Label(panel, "ЭКСПЕДИЦИЯ ЗАВЕРШЕНА", 20, 148, new Color32(124, 224, 252, 255));
        Label(panel, "Ядро разрушено", 52, 88, TradingView.Gold);
        Label(panel, $"Время экспедиции    {seconds / 3600:00}:{seconds / 60 % 60:00}:{seconds % 60:00}", 26, 2, Color.white);
        Label(panel, $"Добыто блоков    {blocks}", 26, -42, Color.white);
        Action(panel, "Новая экспедиция", -154, TradingView.Gold, Color.black, SceneLoader.LoadGame);
        Action(panel, "Главное меню", 154, new Color32(53, 65, 98, 255), Color.white, SceneLoader.LoadMenu);
        return root;
    }

    internal static GameObject Defeat(int seconds, long blocks, int level, int coins)
    {
        var root = Overlay();
        root.name = "Expedition Defeat";
        UIFactory.AddImage((RectTransform)root.transform, new Color32(5, 9, 23, 228), raycastTarget: true);
        Color coral = new Color32(255, 139, 114, 255);
        var rim = Box(root.transform, "Coral rim", 744, 504, 0, coral);
        var panel = Box(rim, "Defeat", 740, 500, 0, new Color32(20, 26, 47, 255));
        Label(panel, "Экспедиция провалена", 42, 177, coral);
        Box(panel, "Divider", 596, 2, 122, new Color32(77, 82, 107, 255));
        Box(panel, "Gem", 12, 12, 122, coral).localRotation = Quaternion.Euler(0, 0, 45);

        Stat(panel, "Время экспедиции", $"{seconds / 3600:00}:{seconds / 60 % 60:00}:{seconds % 60:00}", 76);
        Stat(panel, "Добыто блоков", blocks.ToString(), 24);
        Stat(panel, "Уровень добычи", level.ToString(), -28);
        Stat(panel, "Монет в кошельке", coins.ToString(), -80);

        var restart = Action(panel, "Начать новый забег", 0, TradingView.Gold, Color.black,
            width: 396, y: -174);
        restart.onClick.AddListener(() =>
        {
            if (!restart.interactable) return;
            restart.interactable = false;
            SceneLoader.LoadGame();
        });
        restart.Select();
        return root;
    }

    private static void Stat(RectTransform parent, string caption, string value, float y)
    {
        var row = Box(parent, caption, 596, 48, y, Color.clear);
        var key = Label(row, caption, 25, 0, new Color32(194, 205, 230, 255));
        key.alignment = TextAlignmentOptions.Left;
        var number = Label(row, value, 27, 0, Color.white);
        number.alignment = TextAlignmentOptions.Right;
        number.rectTransform.sizeDelta = new Vector2(300, 42);
        number.rectTransform.anchoredPosition = new Vector2(148, 0);
        number.fontSizeMin = 16;
        number.fontSizeMax = 27;
        number.enableAutoSizing = true;
    }

    private static GameObject Overlay() =>
        UIFactory.CreateOverlayCanvas("Expedition Overlay", 800, new Vector2(1200, 800),
            CanvasScaler.ScreenMatchMode.Expand, receivesInput: true);

    private static RectTransform Box(Transform parent, string name, float width, float height, float y, Color color)
    {
        var rect = UIFactory.CreateRect(name, parent, Center, Center, new Vector2(0, y), new Vector2(width, height));
        UIFactory.AddImage(rect, color, raycastTarget: true);
        return rect;
    }

    private static TextMeshProUGUI Label(RectTransform parent, string text, float size, float y, Color color)
    {
        var rect = UIFactory.CreateRect("Label", parent, Center, Center, new Vector2(0, y),
            new Vector2(parent.sizeDelta.x, size * 1.4f));
        var label = UIFactory.AddText(rect, Resources.Load<TraderTheme>("WorkshopTheme").Font, size, color,
            TextAlignmentOptions.Center);
        label.text = text;
        return label;
    }

    private static Button Action(RectTransform parent, string text, float x, Color color, Color ink,
        UnityAction click = null, float width = 286, float y = -137)
    {
        var box = Box(parent, text, width, 68, y, color);
        box.anchoredPosition += Vector2.right * x;
        var button = UIFactory.AddButton(box, box.GetComponent<Image>());
        if (click != null) button.onClick.AddListener(click);
        Label(box, text, 24, 0, ink);
        return button;
    }

    private static readonly Vector2 Center = Vector2.one * .5f;
}
