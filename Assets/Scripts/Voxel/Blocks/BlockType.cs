using UnityEngine;

public enum BlockType : byte
{
    Error = 255,
    Air = 0,
    Grass = 1,
    Stone = 2,
    Snow = 3,
    Leaves = 4,
    Wood = 5,
    Bedrock = 6,
    Ground = 7,
    Coal = 8,
    Copper = 9,
    Tin = 10,
    Iron = 11,
    Silver = 12,
    Gold = 13,
    Mithril = 14,
    Orichalcum = 15,
    Adamantine = 16,
    Chlorophyte = 17,
    Demonite = 18,
    Luminite = 19,
}

public static class BlockAtlasLayout
{
    public const int Columns = 3;
    public const int Rows = 9;
}

public static class BlockTypeExtensions
{
    // Three 3 x 3 sheets, stacked vertically. Read each from the top left.
    public static int GetTextureIndex(this BlockType type) => type switch
    {
        BlockType.Grass => 0,
        BlockType.Ground => 1,
        BlockType.Snow => 2,
        BlockType.Stone => 3,
        BlockType.Bedrock => 5,
        BlockType.Leaves => 6,
        BlockType.Wood => 7,
        >= BlockType.Coal and <= BlockType.Gold => 9 + (int)type - (int)BlockType.Coal,
        >= BlockType.Mithril and <= BlockType.Luminite => 18 + (int)type - (int)BlockType.Mithril,
        _ => 0
    };

    // UV channel 2 and the VFX buffer carry the same unnormalized texture index in W.
    public static Vector4 GetMaterialData(this BlockType type, Vector3Int worldPosition)
    {
        // Hash the block origin so all faces and its debris keep the same pattern.
        uint hash;
        unchecked
        {
            hash = (uint)(worldPosition.x * 92837111 ^ worldPosition.y * 689287499 ^ worldPosition.z * 283923481);
            hash ^= hash >> 16;
            hash *= 0x7feb352du;
            hash ^= hash >> 15;
        }

        int index = type switch
        {
            BlockType.Stone when (hash & 1) != 0 => 4,
            BlockType.Grass when (hash & 1) != 0 => 8,
            BlockType.Coal when hash % 3 == 0 => 15,
            BlockType.Copper when hash % 3 == 0 => 16,
            BlockType.Gold when hash % 3 == 0 => 17,
            BlockType.Mithril when hash % 3 == 0 => 24,
            BlockType.Demonite when hash % 3 == 0 => 25,
            BlockType.Luminite when hash % 3 == 0 => 26,
            _ => type.GetTextureIndex()
        };
        return new Vector4(0, 0, 0, index);
    }
}
