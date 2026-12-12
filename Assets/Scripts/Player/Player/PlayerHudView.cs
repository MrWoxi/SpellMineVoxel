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

        RectTransform coinRow = TopRightRow("Coins", rect, Margin);
        Icon("CoinIcon", coinRow, Load("Coin"));
        coins = Count(coinRow, "CoinCount", GoldText, 31, font);

        var grass = Load("Grass");
        var ground = Load("Ground");
        var stone = Load("Stone");
        var snow = Load("Snow");
        var gold = Load("Gold");
        foreach (BlockType type in Enum.GetValues(typeof(BlockType)))
        {
            if (type is BlockType.Air or BlockType.Error) continue;

            var row = TopRightRow("InventoryRow_" + type, rect, Margin + RowHeight);
            Sprite material = type switch
            {
                BlockType.Grass => grass,
                BlockType.Ground => ground,
                BlockType.Stone => stone,
                BlockType.Snow => snow,
                BlockType.Gold => gold,
                _ => null
            };
            var icon = Icon("MaterialIcon", row, material ?? stone);
            if (material == null)
                icon.color = FallbackTint(type);
            inventory.Add(new InventoryRow(type, row, Count(row, "Count", Color.white, 29, font)));
            row.gameObject.SetActive(false);
        }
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

    private static Color FallbackTint(BlockType type)
    {
        Color material = (Color)(type.GetColor() / 255f);
        // A little white keeps the source stone texture readable at HUD size.
        return Color.Lerp(material, Color.white, .4f);
    }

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

    private static UnityEngine.UI.Image Icon(string name, RectTransform row, Sprite art)
    {
        var rect = Place(name, row, new Vector2(0, .5f), new Vector2(0, .5f), new Vector2(0, 0),
            Vector2.one * IconSize);
        var image = AddImage(rect, art);
        image.preserveAspect = true;
        return image;
    }

    private static TMP_Text Count(RectTransform row, string name, Color color, float size, TMP_FontAsset font)
    {
        var place = Place(name, row, new Vector2(0, .5f), new Vector2(0, .5f),
            new Vector2(IconSize + 8, 0), new Vector2(StackWidth - IconSize - 8, RowHeight));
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
