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
    private const float GaugeWidth = 408f;
    private const float GaugeTextureScale = GaugeWidth / 1770f;
    private const float GaugeHeight = GaugeTextureScale * 140f;
    private const float GaugeSpacing = 5f;
    private static readonly Color GoldText = new Color32(255, 224, 155, 255);

    private readonly GameObject root;
    private readonly UnityEngine.UI.Image healthFill;
    private readonly UnityEngine.UI.Image manaFill;
    private readonly UnityEngine.UI.Image flightFill;
    private readonly TMP_Text coins;
    private readonly List<InventoryRow> inventory = new();
    private readonly GameObject expedition, aim;
    private readonly TMP_Text status, progress, bearing, chanceText;
    private (int floor, int level) lastStatus = (-1, 0);
    private (string direction, int distance) lastBearing;
    private (float? chance, bool core) lastChance;

    public PlayerHudView(TMP_FontAsset font, bool hasFlight)
    {
        root = new GameObject("SpellVoxHud", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        var rect = (RectTransform)root.transform;
        var canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 50; // Lower than the workshop and pause overlays.
        var scaler = root.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

        var emptyTrack = Load("EmptyTrack");
        healthFill = BuildGauge(rect, "Hp", Margin, 42, 67, emptyTrack, new Color32(212, 42, 30, 255));
        manaFill = BuildGauge(rect, "Mana", Margin + GaugeHeight + GaugeSpacing, 36, 66, emptyTrack,
            new Color32(24, 178, 215, 255));
        if (hasFlight)
            flightFill = BuildGauge(rect, "Flight", Margin + (GaugeHeight + GaugeSpacing) * 2f, 36, 66, emptyTrack,
                new Color32(168, 102, 235, 255));

        var panel = Place("Expedition", rect, Vector2.up, Vector2.up,
            new Vector2(Margin, -Margin - 3 * (GaugeHeight + GaugeSpacing) - 6), new Vector2(GaugeWidth, 105));
        expedition = panel.gameObject;
        AddImage(panel, null).color = new Color32(19, 17, 31, 175);
        AddImage(Place("Accent", panel, Vector2.up, Vector2.up, Vector2.zero, new Vector2(4, 105)), null).color = GoldText;
        status = Label(panel, "Status", 15, -5, GaugeWidth - 28, GoldText, 24, font);
        progress = Label(panel, "Progress", 15, -37, GaugeWidth - 28, Color.white, 24, font);
        bearing = Label(panel, "Core", 15, -69, GaugeWidth - 28, new Color32(150, 233, 255, 255), 24, font);
        var center = Vector2.one * .5f;
        var reticle = Place("Aim", rect, center, center, Vector2.zero, Vector2.one * 10);
        aim = reticle.gameObject;
        AddImage(reticle, null).color = new Color32(20, 16, 24, 215);
        AddImage(Place("Dot", reticle, center, center, Vector2.zero, Vector2.one * 6), null).color = Color.white;
        chanceText = Label(reticle, "BreakChance", -145, -23, 300, Color.white, 24, font);
        chanceText.alignment = TextAlignmentOptions.Center;
        chanceText.text = string.Empty;

        RectTransform coinRow = TopRightRow("Coins", rect, Margin);
        Icon("CoinIcon", coinRow, Load("Coin"));
        coins = Count(coinRow, "CoinCount", GoldText, 31, font);

        foreach (BlockType type in Enum.GetValues(typeof(BlockType)))
        {
            if (type is BlockType.Air or BlockType.Error) continue;

            var row = TopRightRow("InventoryRow_" + type, rect, Margin + RowHeight);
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
        string depth = floor == 0 ? "Поверхность" : $"Этаж {floor}";
        status.text = $"{depth}   Уровень добычи {level}/{AstralSkillCatalog.MaxMiningLevel}";
    }

    public void SetMiningProgress(PlayerStats stats)
    {
        if (stats.DestructionLevel >= AstralSkillCatalog.MaxMiningLevel)
        {
            progress.text = "Разбейте ядро фаерболом";
            return;
        }

        AstralOreProgress.OreLine? closest = null;
        foreach (var material in stats.NextMiningCost())
        {
            if (material.Owned >= material.Cost) continue;
            if (closest is not { } current || material.Cost - material.Owned < current.Cost - current.Owned)
                closest = material;
        }

        progress.text = closest is { } missing
            ? $"{AstralOreProgress.OreName(missing.Ore)}   {missing.Owned} / {missing.Cost}"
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

    public void SetCoins(int value) => coins.SetText(value.ToString());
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
                row.Rect.anchoredPosition = new Vector2(-Margin, -Margin - RowHeight * ++index);
                row.Count.SetText(amount.ToString());
            }
            if (row.Rect.gameObject.activeSelf != visible)
                row.Rect.gameObject.SetActive(visible);
        }
    }

    private static Sprite Load(string key) => Resources.Load<Sprite>(ArtPath + key);

    private static void SetFill(UnityEngine.UI.Image fill, float value, float maximum)
    {
        float fraction = maximum > 0 ? value / maximum : 0f;
        fill.fillAmount = float.IsFinite(fraction) ? Mathf.Clamp01(fraction) : 0f;
    }

    private static UnityEngine.UI.Image BuildGauge(RectTransform parent, string key, float top, float trackTop,
        float trackHeight, Sprite emptyTrack, Color fillColor)
    {
        var frameAt = Place(key + "Gauge", parent, Vector2.up, Vector2.up, new Vector2(Margin, -top),
            new Vector2(GaugeWidth, GaugeHeight));
        var frame = AddImage(frameAt, Load(key + "Frame"));
        if (frame.sprite == null)
            frame.color = new Color32(30, 27, 24, 235);

        // Offsets select the recessed track in the 1770 x 140 frame, outside the emblem and bevel.
        var trackAt = Place(key + "EmptyTrack", frameAt, Vector2.up, Vector2.up,
            new Vector2(147, -trackTop) * GaugeTextureScale, new Vector2(1595, trackHeight) * GaugeTextureScale);
        var track = AddImage(trackAt, emptyTrack);
        if (emptyTrack == null)
            track.color = new Color32(31, 31, 32, 255);

        var fillAt = Place(key + "Fill", frameAt, Vector2.up, Vector2.up,
            new Vector2(149, -(trackTop + 1)) * GaugeTextureScale,
            new Vector2(1591, trackHeight - 2) * GaugeTextureScale);
        var art = Load(key + "Fill");
        var fill = AddImage(fillAt, art != null ? art : WhiteFillSprite());
        if (art == null) fill.color = fillColor;
        fill.type = UnityEngine.UI.Image.Type.Filled;
        fill.fillMethod = UnityEngine.UI.Image.FillMethod.Horizontal;
        fill.fillOrigin = (int)UnityEngine.UI.Image.OriginHorizontal.Left;
        return fill;
    }

    private static Sprite fallbackFill;

    private static Sprite WhiteFillSprite()
    {
        if (fallbackFill != null) return fallbackFill;
        var texture = Texture2D.whiteTexture;
        fallbackFill = Sprite.Create(texture, new Rect(0f, 0f, texture.width, texture.height), Vector2.one * .5f);
        return fallbackFill;
    }

    private static RectTransform TopRightRow(string name, RectTransform parent, float top)
        => Place(name, parent, Vector2.one, Vector2.one, new Vector2(-Margin, -top),
            new Vector2(StackWidth, RowHeight));

    private static void Icon(string name, RectTransform row, Sprite art)
    {
        var rect = Place(name, row, new Vector2(0, .5f), new Vector2(0, .5f), new Vector2(0, 0),
            Vector2.one * IconSize);
        AddImage(rect, art).preserveAspect = true;
    }

    private static TMP_Text Count(RectTransform row, string name, Color color, float size, TMP_FontAsset font)
    {
        return Label(row, name, IconSize + 8, 0, StackWidth - IconSize - 8, color, size, font, RowHeight);
    }

    private static TMP_Text Label(RectTransform row, string name, float x, float y, float width, Color color,
        float size, TMP_FontAsset font, float height = 32f)
    {
        var place = Place(name, row, Vector2.up, Vector2.up, new Vector2(x, y), new Vector2(width, height));
        var text = place.gameObject.AddComponent<TextMeshProUGUI>();
        if (font != null) text.font = font;
        text.fontSize = size;
        text.fontStyle = FontStyles.Bold;
        text.alignment = TextAlignmentOptions.MidlineLeft;
        text.color = color;
        text.raycastTarget = false;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.enableAutoSizing = true;
        text.fontSizeMin = 14;
        text.fontSizeMax = size;
        text.outlineColor = new Color32(19, 17, 16, 255);
        text.outlineWidth = .16f;
        return text;
    }

    private static RectTransform Place(string name, Transform parent, Vector2 anchor, Vector2 pivot,
        Vector2 position, Vector2 size)
    {
        var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = anchor;
        rect.pivot = pivot;
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        return rect;
    }

    private static UnityEngine.UI.Image AddImage(RectTransform rect, Sprite sprite)
    {
        var image = rect.gameObject.AddComponent<UnityEngine.UI.Image>();
        image.sprite = sprite;
        image.raycastTarget = false;
        return image;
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
