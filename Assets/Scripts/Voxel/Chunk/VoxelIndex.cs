using System.Runtime.CompilerServices;
using UnityEngine;

public static class VoxelIndex
{

    const int ChunkSize = ChunkData.ChunkSize;
    const int ChunkSizeChunkSize = ChunkSize * ChunkSize;

    const int SHIFT =
    ChunkSize == 1 ? 0 :
    ChunkSize == 2 ? 1 :
    ChunkSize == 4 ? 2 :
    ChunkSize == 8 ? 3 :
    ChunkSize == 16 ? 4 :
    ChunkSize == 32 ? 5 :
    ChunkSize == 64 ? 6 :
    ChunkSize == 128 ? 7 :
    -1;
    const int MASK = ChunkSize - 1;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static void XYZ(int index, out int x, out int y, out int z)
    {
        x = index & MASK;
        y = (index >> SHIFT) & MASK;
        z = (index >> (SHIFT * 2)) & MASK;
    }
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static int GetIndex(int x, int y, int z)
    {
        return x + y * ChunkSize + z * ChunkSizeChunkSize;
    }
    public static int GetIndex(Vector3Int position)
    {
        return position.x + position.y * ChunkSize + position.z * ChunkSizeChunkSize;
    }
}