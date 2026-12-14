using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

internal sealed class PlayerHudView
{
    private const string ArtPath = "Hud/";
    private const float Margin = 24f;
    private const float StackWidth = 142f;
    private const float RowHeight = 46f;
    private const float IconSize = 36f;
    private const float PanelWidth = 480f;
    // The HUD artwork uses a 200 x 48 grid at 26% of a 1920-wide reference canvas.
    private const float Unit = 2.5f;
    private static readonly Color Ink = new Color32(46, 34, 47, 255);
    private static readonly Color Track = new Color32(62, 53, 70, 255);
    private static readonly Color GoldText = new Color32(255, 224, 155, 255);

    private readonly GameObject root;
    private readonly RectTransform healthFill, manaFill, flightFill;
    private readonly TMP_Text coins, miningLevel;
    private readonly GameObject inventoryPanel;
    private readonly List<InventoryRow> inventory = new();
    private readonly GameObject expedition, aim;
    private readonly TMP_Text status, progress, bearing, chanceText;
    private (int floor, int level) lastStatus = (-1, 0);
    private (string direction, int distance) lastBearing;
    private (float? chance, bool core) lastChance;

    public PlayerHudView(TMP_FontAsset font, bool hasFlight)
    {
        // Lower than the workshop and pause overlays.
        root = UIFactory.CreateOverlayCanvas("SpellVoxHud", 50, new Vector2(1920, 1080),
            CanvasScaler.ScreenMatchMode.Expand, receivesInput: false);
        var rect = (RectTransform)root.transform;

        var hud = UIFactory.TopLeftRect(rect, "Lines", 34, 26, 200 * Unit, 48 * Unit);
        Art(hud, "Portrait", 19, 0, 38, 46);
        Art(hud, "Bag", 0, 10, 19, 20);
        Box(hud, "KeyFrame", 4, 31, 11, 10, Ink);
        var key = Box(hud, "Key", 5, 32, 9, 8, new Color32(98, 85, 101, 255));
        Counter(key, "Binding", 0, font).text = "R";

        var level = Box(hud, "Mining", 59, 1, 39, 11, Ink);
        Art(level, "Pick", 2, 1, 9, 9);
        miningLevel = Counter(level, "Level", 11, font);
        miningLevel.text = $"0/{AstralSkillCatalog.MaxMiningLevel}";

        var wallet = Box(hud, "Coins", 100, 1, 35, 11, Ink);
        var coinIcon = GridRect(wallet, "CoinIcon", 2, 1, 9, 9);
        UIFactory.AddImage(coinIcon, Color.white, Resources.Load<Sprite>(ArtPath + "Coin")).preserveAspect = true;
        coins = Counter(wallet, "CoinCount", 11, font);

        healthFill = BuildGauge(hud, "Health", 14, new Color32(232, 59, 59, 255), new Color32(246, 129, 129, 255));
        manaFill = BuildGauge(hud, "Mana", 25, new Color32(168, 132, 243, 255), new Color32(234, 173, 237, 255));
        if (hasFlight)
            flightFill = BuildGauge(hud, "Stamina", 36, new Color32(251, 185, 84, 255), new Color32(251, 255, 134, 255));

        var stock = UIFactory.CreateRect("Inventory", rect);
        UIFactory.Stretch(stock);
        inventoryPanel = stock.gameObject;
        inventoryPanel.SetActive(false);
        var panel = UIFactory.TopLeftRect(stock, "Expedition", 34, 158, PanelWidth, 105);
        expedition = panel.gameObject;
        UIFactory.AddImage(panel, new Color32(19, 17, 31, 175));
        UIFactory.AddImage(UIFactory.CreateRect("Accent", panel, Vector2.up, Vector2.up, Vector2.zero,
            new Vector2(4, 105)), GoldText);
        status = Label(panel, "Status", 15, -5, PanelWidth - 28, GoldText, 24, font);
        progress = Label(panel, "Progress", 15, -37, PanelWidth - 28, Color.white, 24, font);
        bearing = Label(panel, "Core", 15, -69, PanelWidth - 28, new Color32(150, 233, 255, 255), 24, font);
        var center = Vector2.one * .5f;
        var reticle = UIFactory.CreateRect("Aim", rect, center, center, Vector2.zero, Vector2.one * 10);
        aim = reticle.gameObject;
        UIFactory.AddImage(reticle, new Color32(20, 16, 24, 215));
        UIFactory.AddImage(UIFactory.CreateRect("Dot", reticle, center, center, Vector2.zero, Vector2.one * 6), Color.white);
        chanceText = Label(reticle, "BreakChance", -145, -23, 300, Color.white, 24, font);
        chanceText.alignment = TextAlignmentOptions.Center;
        chanceText.text = string.Empty;

        foreach (BlockType type in Enum.GetValues(typeof(BlockType)))
        {
            if (type is BlockType.Air or BlockType.Error) continue;

            var row = TopRightRow("InventoryRow_" + type, stock, Margin);
            Icon("MaterialIcon", row, BlockIcons.Get(type));
            inventory.Add(new InventoryRow(type, row, Count(row, "Count", Color.white, 29, font)));
            row.gameObject.SetActive(false);
        }
    }

    public void SetExpeditionActive(bool active)
    {
        if (expedition.activeSelf != active) expedition.SetActive(active);
        if (!active) SetAimActive(false);
    }

    public void SetAimActive(bool active)
    {
        if (aim.activeSelf != active) aim.SetActive(active);
    }

    public void SetExpeditionStatus(int floor, int level)
    {
        if (lastStatus == (floor, level)) return;
        lastStatus = (floor, level);
        miningLevel.text = $"{level}/{AstralSkillCatalog.MaxMiningLevel}";
        string depth = floor == 0 ? "Поверхность" : $"Этаж {floor}";
        status.text = $"{depth}   Уровень добычи {level}/{AstralSkillCatalog.MaxMiningLevel}";
    }

    public void SetMiningProgress(PlayerStats stats)
    {
        var objective = stats.NextMiningObjective();
        progress.text = objective.TargetCore ? "Разбейте ядро фаерболом"
            : objective.Missing is { } missing
                ? $"{ResourceCatalog.OreName(missing.Ore)}   {missing.Owned} / {missing.Cost}"
                : "Улучшите добычу у гоблина";
    }

    public void SetCoreBearing(Vector3 heading, int distance)
    {
        float angle = Mathf.Atan2(heading.x, heading.z) * Mathf.Rad2Deg;
        string direction = heading.y < -2f && heading.y * heading.y > 4f * (heading.x * heading.x + heading.z * heading.z)
            ? "внизу" : Mathf.Abs(angle) <= 12f ? "впереди" :
            Mathf.Abs(angle) > 160f ? "позади" : angle < 0f ? "слева" : "справа";
        if (lastBearing == (direction, distance)) return;
        lastBearing = (direction, distance);
        bearing.text = $"Ядро {direction}    {distance} м";
    }

    public void SetBreakChance(float? chance, bool core)
    {
        if (lastChance == (chance, core)) return;
        lastChance = (chance, core);
        chanceText.color = chance == 0f ? new Color32(255, 138, 106, 255) : GoldText;
        chanceText.text = chance switch
        {
            null => string.Empty,
            0f when core => $"Нужна сила {ExpeditionFinale.RequiredLevel}",
            0f => "0%",
            1f => "100%",
            .125f => "до 12,5%",
            _ => $"до {chance.Value * 100:0}%"
        };
    }

    public void SetActive(bool active)
    {
        if (root != null) root.SetActive(active);
    }

    public void Destroy()
    {
        if (root != null) UnityEngine.Object.Destroy(root);
    }

    public void SetInventoryVisible(bool visible) => inventoryPanel.SetActive(visible);

    public void SetCoins(int value)
    {
        string amount = value.ToString();
        float width = Mathf.Max(35, 16 + amount.Length * 5);
        var wallet = (RectTransform)coins.transform.parent;
        wallet.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width * Unit);
        coins.SetText(amount);
    }
    public void SetHealth(float value, float maximum) => SetFill(healthFill, value, maximum);
    public void SetMana(float value, float maximum) => SetFill(manaFill, value, maximum);
    public void SetFlightStamina(float value, float maximum)
    {
        if (flightFill != null) SetFill(flightFill, value, maximum);
    }

    public void SetInventory(PlayerStats stats)
    {
        int index = 0;
        foreach (var row in inventory)
        {
            int amount = stats.GetBlockCount(row.Type);
            bool visible = amount > 0;
            if (visible)
            {
                row.Rect.anchoredPosition = new Vector2(-Margin, -Margin - RowHeight * index++);
                row.Count.SetText(amount.ToString());
            }
            if (row.Rect.gameObject.activeSelf != visible)
                row.Rect.gameObject.SetActive(visible);
        }
    }

    private static RectTransform GridRect(RectTransform parent, string name, float x, float y, float width, float height)
        => UIFactory.TopLeftRect(parent, name, x * Unit, y * Unit, width * Unit, height * Unit);

    private static RectTransform Box(RectTransform parent, string name, float x, float y, float width, float height, Color color)
    {
        var rect = GridRect(parent, name, x, y, width, height);
        UIFactory.AddImage(rect, color);
        return rect;
    }

    private static void Art(RectTransform parent, string name, float x, float y, float width, float height)
    {
        var image = GridRect(parent, name, x, y, width, height).gameObject.AddComponent<RawImage>();
        image.texture = Resources.Load<Texture2D>(ArtPath + "Lines/" + name);
        image.raycastTarget = false;
    }

    private static TMP_Text Counter(RectTransform parent, string name, float inset, TMP_FontAsset font)
    {
        var label = Label(parent, name, 0, 0, 0, Color.white, 8 * Unit, font);
        UIFactory.SetBounds(label.rectTransform, Vector2.zero, Vector2.one, Vector2.right * inset * Unit, Vector2.zero);
        label.alignment = TextAlignmentOptions.Midline;
        return label;
    }

    private static void SetFill(RectTransform fill, float value, float maximum)
    {
        float fraction = maximum > 0 ? value / maximum : 0f;
        fraction = float.IsFinite(fraction) ? Mathf.Clamp01(fraction) : 0f;
        fill.anchorMax = new Vector2(fraction, 1f);
        if (fill.gameObject.activeSelf != (fraction > 0f)) fill.gameObject.SetActive(fraction > 0f);
    }

    private static RectTransform BuildGauge(RectTransform hud, string name, float top, Color color, Color shine)
    {
        Box(hud, name + "Badge", 57, top, 14, 10, Ink);
        Art(hud, name, 58, top - 1, 12, 12);
        Box(hud, name + "Frame", 70, top + 1, 127, 8, Ink);
        var track = Box(hud, name + "Track", 72, top + 3, 124, 4, Track);
        var fill = UIFactory.CreateRect(name + "Fill", track);
        UIFactory.Stretch(fill);
        UIFactory.AddImage(fill, color);
        var highlight = UIFactory.CreateRect("Highlight", fill);
        UIFactory.SetBounds(highlight, new Vector2(0, .75f), Vector2.one, Vector2.zero, Vector2.zero);
        UIFactory.AddImage(highlight, shine);
        var end = UIFactory.CreateRect("End", fill, new Vector2(1, .5f), new Vector2(1, .5f),
            Vector2.zero, new Vector2(Unit, 6 * Unit));
        UIFactory.AddImage(end, shine);
        for (int i = 1; i < 4; i++)
            Box(track, "Tick" + i, 31 * i, 2, 1, 2, Ink);
        return fill;
    }

    private static RectTransform TopRightRow(string name, RectTransform parent, float top)
        => UIFactory.CreateRect(name, parent, Vector2.one, Vector2.one, new Vector2(-Margin, -top),
            new Vector2(StackWidth, RowHeight));

    private static void Icon(string name, RectTransform row, Sprite art)
    {
        var rect = UIFactory.CreateRect(name, row, new Vector2(0, .5f), new Vector2(0, .5f), Vector2.zero,
            Vector2.one * IconSize);
        UIFactory.AddImage(rect, Color.white, art).preserveAspect = true;
    }

    private static TMP_Text Count(RectTransform row, string name, Color color, float size, TMP_FontAsset font)
    {
        return Label(row, name, IconSize + 8, 0, StackWidth - IconSize - 8, color, size, font, RowHeight);
    }

    private static TMP_Text Label(RectTransform row, string name, float x, float y, float width, Color color,
        float size, TMP_FontAsset font, float height = 32f)
    {
        var place = UIFactory.CreateRect(name, row, Vector2.up, Vector2.up, new Vector2(x, y), new Vector2(width, height));
        var text = UIFactory.AddText(place, font, size, color, TextAlignmentOptions.MidlineLeft);
        text.fontStyle = FontStyles.Bold;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.enableAutoSizing = true;
        text.fontSizeMin = 14;
        text.fontSizeMax = size;
        text.outlineColor = new Color32(19, 17, 16, 255);
        text.outlineWidth = .16f;
        return text;
    }

    private readonly struct InventoryRow
    {
        public readonly BlockType Type;
        public readonly RectTransform Rect;
        public readonly TMP_Text Count;

        public InventoryRow(BlockType type, RectTransform rect, TMP_Text count)
        {
            Type = type;
            Rect = rect;
            Count = count;
        }
    }
}
