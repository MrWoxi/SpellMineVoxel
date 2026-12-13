using UnityEngine;
using static BlockAtlasLayout;

internal static class BlockIcons
{
    private static readonly Sprite[] Icons = new Sprite[Columns * Rows];
    private static Texture2D atlas;

    internal static Sprite Get(BlockType type)
    {
        int index = ResourceCatalog.IconIndex(type);
        if (Icons[index] != null) return Icons[index];

        if (atlas == null) atlas = Resources.Load<Texture2D>("BlockAtlas");
        if (atlas == null) return null;

        int width = atlas.width / Columns;
        int height = atlas.height / Rows;
        // Atlas indices start at the top left, Sprite.Create starts at the bottom left.
        int x = index % Columns;
        int y = Rows - 1 - index / Columns;
        var rect = new Rect(x * width, y * height, width, height);
        var sprite = Sprite.Create(atlas, rect, Vector2.one * .5f, 100f, 0, SpriteMeshType.FullRect);
        sprite.name = type.ToString();
        Icons[index] = sprite;
        return sprite;
    }
}
