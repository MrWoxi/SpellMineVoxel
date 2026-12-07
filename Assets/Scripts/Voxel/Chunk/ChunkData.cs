using UnityEngine;

public class ChunkData
{
    public const int ChunkSize = 32;
    public const int CountBloks = ChunkSize * ChunkSize * ChunkSize;

    public static readonly Vector3 ChunkSizeVector = Vector3.one * ChunkSize;

    public Vector3Int ChunkPosition;
    public int ActiveBlockCount = -1;
    public BlockType[] Blocks = null;
    public bool[] IsStandBlocks = null;


    public ChunkData() { }

    public ChunkData(BlockType[] _Blocks, Vector3Int _ChunkPosition)
    {
        IsStandBlocks = new bool[CountBloks];
        Blocks = _Blocks;
        ChunkPosition = _ChunkPosition;

        if (Blocks != null)
        {
            for (int i = 0; i < CountBloks; i++)
            {
                if (Blocks[i] != BlockType.Air)
                {
                    IsStandBlocks[i] = true;
                }
            }
        }
    }
    public ChunkData(BlockType[] _Blocks, Vector3Int _ChunkPosition, int _ActiveBlockCount)
    {
        IsStandBlocks = new bool[CountBloks];
        Blocks = _Blocks;
        ChunkPosition = _ChunkPosition;
        ActiveBlockCount = _ActiveBlockCount;
        if (Blocks != null)
        {
            for (int i = 0; i < CountBloks; i++)
            {
                if (Blocks[i] != BlockType.Air)
                {
                    IsStandBlocks[i] = true;
                }
            }
        }
    }

}
