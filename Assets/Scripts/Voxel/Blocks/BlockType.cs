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
    public static Vector4 GetColor(this BlockType type)
    {
        return type switch
        {
            BlockType.Error => new Vector4(255, 0, 255, 0),
            BlockType.Air => new Vector4(0, 0, 0, 0),
            BlockType.Grass => new Vector4(162, 169, 71, 2),
            BlockType.Stone => new Vector4(155, 171, 178, 1),
            BlockType.Snow => new Vector4(255, 255, 255, 0),
            BlockType.Leaves => new Vector4(103, 102, 51, 255),
            BlockType.Ground => new Vector4(171, 148, 122, 255),
            BlockType.Wood => new Vector4(76, 62, 36, 255),
            BlockType.Bedrock => new Vector4(49, 54, 56, 1),
            BlockType.Coal => new Vector4(62, 53, 70, 3),
            BlockType.Copper => new Vector4(205, 104, 61, 3),
            BlockType.Tin => new Vector4(146, 169, 132, 3),
            BlockType.Iron => new Vector4(150, 108, 108, 3),
            BlockType.Silver => new Vector4(199, 220, 208, 3),
            BlockType.Gold => new Vector4(249, 194, 43, 3),
            BlockType.Mithril => new Vector4(11, 138, 143, 3),
            BlockType.Orichalcum => new Vector4(237, 128, 153, 3),
            BlockType.Adamantine => new Vector4(232, 59, 59, 3),
            BlockType.Chlorophyte => new Vector4(145, 219, 105, 3),
            BlockType.Demonite => new Vector4(144, 94, 169, 3),
            BlockType.Luminite => new Vector4(143, 248, 226, 3),

            _ => new Vector4(255, 0, 255, 0),
        };
    }
}