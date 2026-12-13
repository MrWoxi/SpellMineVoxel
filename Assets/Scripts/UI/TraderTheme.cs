using TMPro;
using UnityEngine;

// The trader UI shares the menu's imported art and typeface without duplicating textures.
public sealed class TraderTheme : ScriptableObject
{
    public TMP_FontAsset Font;
    public Sprite Panel;
    public Sprite Banner;
    public Sprite Rounded;
    public Sprite Stone;
    public Sprite Gold;
}
