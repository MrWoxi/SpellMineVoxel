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
    Ground = 7 ,

}

public static class BlockTypeExtensions
{
    public static Vector4 GetColor(this BlockType type)
    {
        return type switch
        {
            BlockType.Error => new Vector4(255, 0, 255, 255),
            BlockType.Air => new Vector4(0, 0, 0, 0),
            BlockType.Grass => new Vector4(0, 150, 0, 255),
            BlockType.Stone => new Vector4(64, 64, 64, 255),
            BlockType.Snow => new Vector4(255, 255, 255, 255),
            BlockType.Leaves => new Vector4(0, 125, 44, 255),
            BlockType.Ground => new Vector4(58, 35, 9, 255),
            BlockType.Wood => new Vector4(71, 36, 6, 255),
            BlockType.Bedrock => new Vector4(10, 10, 10, 255),

            _ => new Vector4(255, 0, 255, 255),
        };
    }
}