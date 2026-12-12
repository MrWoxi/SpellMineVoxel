using TMPro;
using UnityEngine;

// The runtime workshop shares the menu's imported art and typeface without duplicating textures.
public sealed class WorkshopTheme : ScriptableObject
{
    public TMP_FontAsset Font;
    public Sprite Panel;
    public Sprite Banner;
    public Sprite Rounded;
    public Sprite Stone;
    public Sprite Gold;

    internal Sprite OreIcon(BlockType type) => type == BlockType.Gold ? Gold : Stone;

    internal Color OreTint(BlockType type) =>
        type == BlockType.Gold ? Color.white : Color.Lerp((Color)(type.GetColor() / 255f), Color.white, 0.4f);
}
