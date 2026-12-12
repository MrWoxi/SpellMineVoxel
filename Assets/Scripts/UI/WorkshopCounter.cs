using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Button = UnityEngine.UI.Button;
using Image = UnityEngine.UI.Image;

// Coordinates follow the same painted 1396 x 854 sheet as SpellVoxSettingsUI.
internal sealed class WorkshopCounter
{
    internal static readonly Color Gold = new Color32(248, 207, 130, 255);
    private static readonly Color Paper = new Color32(241, 233, 216, 255);
    private static readonly Color Muted = new Color32(173, 186, 211, 255);
    private static readonly Color Slate = new Color32(42, 54, 76, 255);
    private static readonly Color Ink = new Color32(21, 29, 43, 210);
    private static readonly Color Warning = new Color32(255, 176, 138, 255);
    private static readonly Vector2 DesignSize = new(1396, 854);
    private readonly Dictionary<BlockType, (Button button, Image rim, TMP_Text title, TMP_Text count)> rows = new();
    private readonly RectTransform panel;
    private readonly WorkshopTheme theme;
    private readonly PlayerStats stats;
    private readonly OreExchange exchange;
    private readonly Func<bool> canPurchaseHere;

    private TMP_Text coins, title, rate, quantity, remaining, proceeds, reserve, sellLabel, feedback;
    private RectTransform wallet;
    private Button decrease, increase, half, surplus, sell;
    private Slider slider;
    private Image ore;
    private BlockType selected = Workshop.OreTypes[0];
    private int stock, amount, keep;

    internal WorkshopCounter(RectTransform parent, WorkshopTheme theme, PlayerStats stats, OreExchange exchange,
        Func<bool> canPurchaseHere, Action openTree, Action close)
    {
        this.theme = theme;
        this.stats = stats;
        this.exchange = exchange;
        this.canPurchaseHere = canPurchaseHere;
        panel = At(parent, "Workshop", 0, 0, DesignSize.x, DesignSize.y);
        panel.anchorMin = panel.anchorMax = panel.pivot = Vector2.one * .5f;
        panel.anchoredPosition = Vector2.zero;
        Paint(panel, Color.white, theme.Panel);
        Header(openTree, close);
        Catalogue();
        QuantityControls();
        TradeSummary();
    }

    internal void Fit(Vector2 available)
    {
        float scale = Mathf.Min(available.x / DesignSize.x, available.y / DesignSize.y);
        panel.localScale = Vector3.one * Mathf.Max(.001f, scale * .88f);
    }

    internal void Show()
    {
        panel.gameObject.SetActive(true);
        if (stats.GetBlockCount(selected) == 0)
        {
            foreach (var type in Workshop.OreTypes)
            {
                if (stats.GetBlockCount(type) == 0) continue;
                selected = type;
                break;
            }
        }
        SelectOre(selected);
        EventSystem.current?.SetSelectedGameObject(rows[selected].button.gameObject);
    }

    internal void Hide() => panel.gameObject.SetActive(false);

    private void SelectOre(BlockType type)
    {
        selected = type;
        amount = 1;
        Refresh();
    }

    internal void Refresh()
    {
        coins.text = stats.SumCoins.ToString();
        wallet.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, coins.rectTransform.anchoredPosition.x + coins.preferredWidth);
        foreach (var (type, row) in rows)
        {
            int count = stats.GetBlockCount(type);
            row.rim.color = type == selected ? Gold : new Color32(141, 164, 196, 60);
            row.title.color = type == selected ? Gold : count == 0 ? Muted : Paper;
            row.count.color = count == 0 ? Muted : Paper;
            row.count.text = count.ToString();
        }

        stock = stats.GetBlockCount(selected);
        keep = exchange.Reserve(selected);
        title.text = AstralOreProgress.OreName(selected);
        ore.sprite = theme.OreIcon(selected);
        ore.color = theme.OreTint(selected);
        rate.text = Workshop.GetUnitPrice(selected) + " мон. за ед.";
        // Changing a slider's bounds can fire a callback before the selection is ready.
        slider.onValueChanged.RemoveListener(OnSlide);
        slider.minValue = stock > 0 ? 1 : 0;
        slider.maxValue = stock;
        slider.onValueChanged.AddListener(OnSlide);
        SelectAmount(amount);
    }

    private void OnSlide(float value) => SelectAmount(value >= stock ? stock : Mathf.RoundToInt(value));

    private void SelectAmount(int value)
    {
        amount = stock == 0 ? 0 : Mathf.Clamp(value, 1, stock);
        int left = stock - amount;
        long payout = (long)amount * Workshop.GetUnitPrice(selected);
        slider.SetValueWithoutNotify(amount);
        slider.interactable = stock > 1;
        decrease.interactable = amount > 1;
        increase.interactable = amount < stock;
        half.interactable = stock > 1;
        surplus.interactable = stock > keep;
        sell.interactable = canPurchaseHere() && exchange.CanSell(selected, amount);
        sellLabel.color = sell.interactable ? Paper : Muted;

        quantity.text = $"{amount} из {stock}";
        remaining.text = left.ToString();
        proceeds.text = $"+{payout}";
        sellLabel.text = stock > 0 ? $"Продать за {payout} мон." : "Продать";
        reserve.text = keep == 0 ? "Для ближайших улучшений эта руда не нужна"
            : $"На один навык может понадобиться до {keep} ед.";
        reserve.color = left < keep && stock > 0 ? Warning : Paper;
        feedback.color = Paper;
        feedback.text = stock == 0 ? "Этой руды нет в рюкзаке. Добудьте её в шахте."
            : !sell.interactable ? "Сейчас обмен недоступен."
            : left < keep ? "После обмена руды может не хватить для улучшения."
            : keep > 0 ? "Излишки можно продать, сохранив запас на один навык."
            : "Выберите количество руды для обмена.";
    }

    private void Sell()
    {
        if (!canPurchaseHere() || !panel.gameObject.activeInHierarchy) return;
        // A sale raises both inventory and coin events before TrySell returns.
        int sold = amount;
        if (!exchange.TrySell(selected, sold))
        {
            Refresh();
            feedback.text = "Обмен не состоялся. Проверьте запас и баланс.";
            feedback.color = Warning;
            return;
        }
        SelectAmount(1);
        feedback.color = Gold;
        long earned = (long)sold * Workshop.GetUnitPrice(selected);
        feedback.text = $"{AstralOreProgress.OreName(selected)} × {sold}      Получено {earned} мон.      В рюкзаке осталось {stock} ед.";
    }

    private void Header(Action openTree, Action close)
    {
        Label(panel, "ExchangeTab", "Обмен руды", 70, 13, 374, 55, 34, Gold);
        Paint(At(panel, "TabLine", 156, 71, 202, 3), Gold);
        var tree = Control(panel, "OpenMiningTree", 467, 17, 350, 69, openTree, Color.clear);
        Label(tree.transform, "TreeLabel", "Древо навыков", 0, 0, 350, 60, 32, Paper);
        Label(panel, "Title", "Мастерская", 53, 95, 500, 70, 42, Paper, TextAlignmentOptions.Left);
        wallet = At(panel, "Wallet", -56, 101, 390, 56);
        wallet.anchorMin = wallet.anchorMax = wallet.pivot = Vector2.one;
        Label(wallet, "Balance", "Баланс", 0, 0, 130, 56, 27, Paper, TextAlignmentOptions.Right);
        Paint(At(wallet, "Coin", 145, 8, 40, 40), Color.white, Resources.Load<Sprite>("Hud/Coin"));
        coins = Label(wallet, "Coins", "", 197, 0, 193, 56, 34, Gold, TextAlignmentOptions.Left);
        feedback = Label(panel, "Feedback", "", 56, 779, 1065, 58, 25, Paper, TextAlignmentOptions.Left);
        var shadow = feedback.gameObject.AddComponent<Shadow>();
        shadow.effectColor = new Color32(7, 11, 20, 200);
        shadow.effectDistance = new Vector2(1, -1);
        ActionKey("CloseWorkshop", "Закрыть", 1138, 784, 202, 48, close);
    }

    private void Catalogue()
    {
        for (int group = 0; group < 2; group++)
        {
            var list = At(panel, group == 0 ? "CommonOre" : "RareOre", 48, 171 + group * 310, 642, 288);
            Label(list, "GroupTitle", group == 0 ? "Основные руды" : "Редкие руды", 20, 6, 602, 48, 32, Gold);
            for (int i = 0; i < 6; i++)
            {
                BlockType type = Workshop.OreTypes[group * 6 + i];
                var slot = At(list, type.ToString(), 21 + i % 2 * 306, 60 + i / 2 * 72, 294, 64);
                var rim = Paint(slot, Gold, theme.Rounded);
                var button = Control(slot, "Ore_" + type, 2, 2, 290, 60, () => SelectOre(type), Ink);
                Paint(At(slot, "Icon", 11, 10, 44, 44), theme.OreTint(type), theme.OreIcon(type));
                var name = Label(slot, "Name", AstralOreProgress.OreName(type), 65, 2, 150, 34, 26, Paper, TextAlignmentOptions.Left);
                Label(slot, "Price", Workshop.GetUnitPrice(type) + " мон.", 65, 32, 132, 26, 21, Muted, TextAlignmentOptions.Left);
                var count = Label(slot, "Stock", "", 201, 5, 78, 54, 28, Paper, TextAlignmentOptions.Right);
                rows.Add(type, (button, rim, name, count));
            }
        }
    }

    private void QuantityControls()
    {
        ore = Paint(At(panel, "SelectedIcon", 753, 193, 54, 54), Color.white);
        title = Label(panel, "SelectedOre", "", 823, 187, 300, 65, 37, Gold, TextAlignmentOptions.Left);
        rate = Label(panel, "Rate", "", 1119, 190, 185, 60, 26, Paper, TextAlignmentOptions.Right);
        decrease = ActionKey("Decrease", "-", 754, 267, 66, 54, () => SelectAmount(amount - 1));
        increase = ActionKey("Increase", "+", 1239, 267, 66, 54, () => SelectAmount(amount + 1));
        quantity = Label(panel, "Quantity", "", 834, 257, 392, 69, 43, Paper);
        var track = At(panel, "QuantitySlider", 753, 326, 553, 47);
        Paint(track, Color.clear).raycastTarget = true;
        slider = track.gameObject.AddComponent<Slider>();
        slider.wholeNumbers = true;
        Paint(At(track, "Track", 8, 20, 537, 7), Ink, theme.Rounded);
        var bar = At(track, "Bar", 8, 20, 537, 7);
        slider.fillRect = Paint(At(bar, "Fill", 0, 0, 0, 0), Gold).rectTransform;
        var rail = At(track, "Rail", 8, 0, 537, 47);
        var handle = Paint(At(rail, "Handle", 0, 0, 16, -12), Gold, theme.Rounded);
        handle.rectTransform.pivot = Vector2.one * .5f;
        handle.rectTransform.localRotation = Quaternion.Euler(0, 0, -12);
        slider.handleRect = handle.rectTransform;
        slider.targetGraphic = handle;
        half = ActionKey("Half", "Половина", 754, 382, 265, 50, () => SelectAmount(stock / 2));
        surplus = ActionKey("Surplus", "Излишки", 1040, 382, 265, 50, () => SelectAmount(stock - keep));
    }

    private void TradeSummary()
    {
        Label(panel, "SummaryTitle", "Расчёт продажи", 738, 492, 580, 50, 32, Gold);
        Label(panel, "LeftCaption", "Останется руды", 739, 548, 275, 34, 24, Muted);
        Label(panel, "IncomeCaption", "Монет за обмен", 1044, 548, 275, 34, 24, Muted);
        Paint(At(panel, "Divider", 1027, 555, 2, 69), new Color32(167, 179, 206, 75));
        remaining = Label(panel, "Remaining", "", 739, 579, 275, 50, 40, Paper);
        proceeds = Label(panel, "Proceeds", "", 1044, 579, 275, 50, 40, Gold);
        reserve = Label(panel, "Reserve", "", 734, 624, 589, 40, 23, Muted);
        sell = Control(panel, "Sell", 846, 657, 364, 101, Sell, Color.white, theme.Banner);
        sellLabel = Label(sell.transform, "SellLabel", "", 24, 28, 293, 61, 31, Paper);
    }

    private Button ActionKey(string name, string caption, int x, int y, int width, int height, Action action)
    {
        var key = Control(panel, name, x, y, width, height, action, Slate);
        Label(key.transform, "Caption", caption, 0, 0, width, height, width < 100 ? 37 : 26, Paper);
        return key;
    }

    private Button Control(Transform parent, string name, float x, float y, float width, float height,
        Action action, Color color, Sprite art = null)
    {
        var rect = At(parent, name, x, y, width, height);
        var image = Paint(rect, Color.white, art ?? theme.Rounded);
        image.raycastTarget = true;
        var button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        var colors = button.colors;
        colors.normalColor = color;
        colors.highlightedColor = Color.Lerp(color, Paper, .2f);
        colors.pressedColor = Color.Lerp(color, Ink, .35f);
        colors.selectedColor = Color.Lerp(color, Muted, .22f);
        colors.disabledColor = new Color32(94, 103, 120, 115);
        colors.fadeDuration = .1f;
        button.colors = colors;
        image.canvasRenderer.SetColor(color);
        rect.gameObject.AddComponent<AudioButton>();
        button.onClick.AddListener(() => action());
        return button;
    }

    private TMP_Text Label(Transform parent, string name, string value, float x, float y, float width, float height,
        float size, Color color, TextAlignmentOptions alignment = TextAlignmentOptions.Center)
    {
        var text = At(parent, name, x, y, width, height).gameObject.AddComponent<TextMeshProUGUI>();
        text.font = theme.Font;
        text.fontSize = text.fontSizeMax = size;
        text.fontSizeMin = Mathf.Min(17, size);
        text.enableAutoSizing = true;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.alignment = alignment;
        text.color = color;
        text.raycastTarget = false;
        text.text = value;
        return text;
    }

    private static Image Paint(RectTransform rect, Color color, Sprite sprite = null)
    {
        var image = rect.gameObject.AddComponent<Image>();
        image.sprite = sprite;
        if (sprite != null && sprite.border != Vector4.zero) image.type = Image.Type.Sliced;
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    private static RectTransform At(Transform parent, string name, float x, float y, float width, float height)
    {
        var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.up;
        rect.anchoredPosition = new Vector2(x, -y);
        rect.sizeDelta = new Vector2(width, height);
        return rect;
    }
}
