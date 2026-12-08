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

}

public static class BlockTypeExtensions
{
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

            _ => new Vector4(255, 0, 255, 255),
        };
    }
}