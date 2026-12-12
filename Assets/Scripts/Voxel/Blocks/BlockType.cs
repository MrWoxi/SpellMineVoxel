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

public static class BlockTypeExtensions
{
    // The chunk shader reads UV3.w as a texture family, not opacity.
    // Keep UI swatches and destruction particles on the regular RGBA color path.
    internal static Vector4 GetTerrainMaterialData(this BlockType type)
    {
        Vector4 data = type.GetColor();
        data.w = type switch
        {
            BlockType.Stone or BlockType.Bedrock => 1,
            BlockType.Grass => 2,
            >= BlockType.Coal and <= BlockType.Luminite => 3,
            _ => 0,
        };
        return data;
    }

    public static Vector4 GetColor(this BlockType type)
    {
        return type switch
        {
            BlockType.Error => new Vector4(255, 0, 255, 255),
            BlockType.Air => new Vector4(0, 0, 0, 0),
            BlockType.Grass => new Vector4(162, 169, 71, 255),
            BlockType.Stone => new Vector4(155, 171, 178, 255),
            BlockType.Snow => new Vector4(255, 255, 255, 255),
            BlockType.Leaves => new Vector4(103, 102, 51, 255),
            BlockType.Ground => new Vector4(171, 148, 122, 255),
            BlockType.Wood => new Vector4(76, 62, 36, 255),
            BlockType.Bedrock => new Vector4(49, 54, 56, 255),
            BlockType.Coal => new Vector4(62, 53, 70, 255),
            BlockType.Copper => new Vector4(205, 104, 61, 255),
            BlockType.Tin => new Vector4(146, 169, 132, 255),
            BlockType.Iron => new Vector4(150, 108, 108, 255),
            BlockType.Silver => new Vector4(199, 220, 208, 255),
            BlockType.Gold => new Vector4(249, 194, 43, 255),
            BlockType.Mithril => new Vector4(11, 138, 143, 255),
            BlockType.Orichalcum => new Vector4(237, 128, 153, 255),
            BlockType.Adamantine => new Vector4(232, 59, 59, 255),
            BlockType.Chlorophyte => new Vector4(145, 219, 105, 255),
            BlockType.Demonite => new Vector4(144, 94, 169, 255),
            BlockType.Luminite => new Vector4(143, 248, 226, 255),

            _ => new Vector4(255, 0, 255, 255),
        };
    }
}
