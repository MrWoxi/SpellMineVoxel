using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

internal sealed class SkillTreeStyle
{
    internal static readonly Color Sheet = new Color32(62, 53, 70, 255);
    internal static readonly Color Ink = new Color32(39, 31, 42, 255);
    internal static readonly Color Paper = new Color32(253, 203, 176, 255);
    internal static readonly Color Body = new Color32(199, 220, 208, 255);
    internal static readonly Color Muted = new Color32(155, 171, 178, 255);
    internal static readonly Color Gold = new Color32(251, 185, 84, 255);
    internal static readonly Color Edge = new Color32(98, 85, 101, 255);
    internal static readonly Color Rust = new Color32(230, 144, 78, 255);
    internal static readonly Color UpgradeReady = new Color32(108, 255, 202, 255);

    private readonly TMP_FontAsset font;

    internal SkillTreeStyle()
    {
        font = Resources.Load<MiningTreeTheme>("MiningTreeTheme")?.Font ?? TMP_Settings.defaultFontAsset;
    }

    internal UnityEngine.UI.Button ActionButton(RectTransform parent, string name, string title,
        float x, float y, float w, float h, Action action, bool primary = false)
    {
        RectTransform rect = At(parent, name, x, y, w, h);
        var border = Paint(rect, primary ? Paper : Edge);
        border.raycastTarget = true;
        var face = Paint(At(rect, "Surface", 1, 1, w - 2, h - 2), Color.white);
        Text(rect, "Label", title, 4, 0, w - 8, h, h >= 40 ? 18 : 16, primary ? Ink : Paper, TextAlignmentOptions.Center);
        var button = UIFactory.AddButton(rect, face);
        var colors = button.colors;
        colors.normalColor = primary ? Paper : Sheet;
        colors.highlightedColor = primary ? Gold : new Color32(96, 75, 96, 255);
        colors.selectedColor = colors.highlightedColor;
        colors.pressedColor = primary ? Rust : Edge;
        colors.disabledColor = primary ? Muted : WithAlpha(Sheet, .62f);
        colors.fadeDuration = .14f;
        button.colors = colors;
        button.onClick.AddListener(() => action());
        return button;
    }

    internal TMP_Text Text(RectTransform parent, string name, string value, float x, float y, float w, float h,
        float size, Color color, TextAlignmentOptions alignment = TextAlignmentOptions.MidlineLeft, float tracking = 0)
    {
        var t = UIFactory.AddText(At(parent, name, x, y, w, h), font, size, color, alignment);
        t.text = value;
        t.characterSpacing = tracking;
        t.richText = false;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.overflowMode = TextOverflowModes.Overflow;
        return t;
    }

    internal static void Panel(RectTransform r)
    {
        Paint(r, Sheet);
        var outline = r.gameObject.AddComponent<Outline>();
        outline.effectDistance = Vector2.one;
        outline.effectColor = Edge;
    }

    internal static RectTransform At(RectTransform parent, string name, float x, float y, float w, float h)
        => UIFactory.TopLeftRect(parent, name, x, y, w, h);

    internal static UnityEngine.UI.Image Paint(RectTransform r, Color color)
        => UIFactory.AddImage(r, color);

    internal static RawImage Artwork(RectTransform parent, string name, Texture texture, float x, float y, float w, float h, Color color)
    {
        var image = At(parent, name, x, y, w, h).gameObject.AddComponent<RawImage>();
        image.texture = texture;
        image.enabled = texture != null;
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    internal static Color WithAlpha(Color c, float alpha) => new Color(c.r, c.g, c.b, alpha);
}
