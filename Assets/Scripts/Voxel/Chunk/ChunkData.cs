using UnityEngine;

public class ChunkData
{
    public const int ChunkSize = 32;
    public const int CountBloks = ChunkSize * ChunkSize * ChunkSize;

    public static readonly Vector3 ChunkSizeVector = Vector3.one * ChunkSize;

    public Vector3Int ChunkPosition;
    public int ActiveBlockCount = -1;
    public BlockType[] Blocks = null;
    private bool[] standBlocks;
    internal int SolidFaces { get; private set; }

    public bool[] IsStandBlocks
    {
        get
        {
            if (standBlocks != null) return standBlocks;
            standBlocks = new bool[CountBloks];
            if (Blocks == null) return standBlocks;
            for (int i = 0; i < CountBloks; i++) standBlocks[i] = Blocks[i] != BlockType.Air;
            return standBlocks;
        }
        set => standBlocks = value;
    }

    public ChunkData() { }

    public ChunkData(BlockType[] _Blocks, Vector3Int _ChunkPosition) : this(_Blocks, _ChunkPosition, -1) { }

    public ChunkData(BlockType[] _Blocks, Vector3Int _ChunkPosition, int _ActiveBlockCount)
    {
        Blocks = _Blocks;
        ChunkPosition = _ChunkPosition;
        ActiveBlockCount = _ActiveBlockCount;
        UpdateSolidFaces(Blocks);
    }

    internal void UpdateSolidFaces(BlockType[] blocks)
    {
        SolidFaces = 0;
        if (blocks == null || ActiveBlockCount == 0) return;
        if (ActiveBlockCount == CountBloks)
        {
            SolidFaces = (1 << 6) - 1;
            return;
        }

        for (int face = 0; face < 6; face++)
        {
            bool solid = true;
            for (int cell = 0; cell < ChunkSize * ChunkSize; cell++)
            {
                if (blocks[FaceIndex(face, cell)] != BlockType.Air) continue;
                solid = false;
                break;
            }
            if (solid) SolidFaces |= 1 << face;
        }
    }

    // Face pairs use the same order as ChunkManager.NeighborDirections.
    internal static int FaceIndex(int face, int cell)
    {
        int u = cell & (ChunkSize - 1);
        int v = cell / ChunkSize;
        int boundary = (face & 1) == 0 ? ChunkSize - 1 : 0;
        if (face < 2) return Index.GetIndex(boundary, u, v);
        if (face < 4) return Index.GetIndex(u, boundary, v);
        return Index.GetIndex(u, v, boundary);
    }

}
