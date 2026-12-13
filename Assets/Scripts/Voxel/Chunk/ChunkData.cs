using System.Threading;
using UnityEngine;

public class ChunkData
{
    public const int ChunkSize = 32;
    public const int BlockCount = ChunkSize * ChunkSize * ChunkSize;

    public static readonly Vector3 ChunkSizeVector = Vector3.one * ChunkSize;

    internal static readonly Vector3Int[] NeighborDirections =
    {
        Vector3Int.right, Vector3Int.left, Vector3Int.up, Vector3Int.down,
        Vector3Int.forward, Vector3Int.back
    };

    internal static Vector3Int Origin(Vector3 point) => Origin(Vector3Int.FloorToInt(point));

    internal static Vector3Int Origin(Vector3Int cell)
    {
        int mask = ~(ChunkData.ChunkSize - 1);
        return new Vector3Int(cell.x & mask, cell.y & mask, cell.z & mask);
    }

    public Vector3Int ChunkPosition;
    public int ActiveBlockCount = -1;
    public BlockType[] Blocks = null;
    internal int SolidFaces { get; private set; }

    public ChunkData() { }

    public ChunkData(BlockType[] _Blocks, Vector3Int _ChunkPosition) : this(_Blocks, _ChunkPosition, -1) { }

    public ChunkData(BlockType[] _Blocks, Vector3Int _ChunkPosition, int _ActiveBlockCount)
    {
        Blocks = _Blocks;
        ChunkPosition = _ChunkPosition;
        ActiveBlockCount = _ActiveBlockCount;
        UpdateSolidFaces(Blocks);
    }

    internal (BlockType[] blocks, int active) Snapshot()
    {
        lock (this)
        {
            if (ActiveBlockCount < 0)
            {
                ActiveBlockCount = 0;
                foreach (var block in Blocks)
                    if (block != BlockType.Air) ActiveBlockCount++;
            }
            return (Blocks, ActiveBlockCount);
        }
    }

    // Called with the chunk locked. Existing mesh workers keep the old snapshot.
    internal void PublishRemoval(BlockType[] blocks, int deleted)
    {
        ActiveBlockCount -= deleted;
        UpdateSolidFaces(blocks);
        Volatile.Write(ref Blocks, blocks);
    }

    private void UpdateSolidFaces(BlockType[] blocks)
    {
        SolidFaces = 0;
        if (blocks == null || ActiveBlockCount == 0) return;
        if (ActiveBlockCount == BlockCount)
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

    // Face pairs use the same order as NeighborDirections.
    internal static int FaceIndex(int face, int cell)
    {
        int u = cell & (ChunkSize - 1);
        int v = cell / ChunkSize;
        int boundary = (face & 1) == 0 ? ChunkSize - 1 : 0;
        if (face < 2) return VoxelIndex.GetIndex(boundary, u, v);
        if (face < 4) return VoxelIndex.GetIndex(u, boundary, v);
        return VoxelIndex.GetIndex(u, v, boundary);
    }
}
