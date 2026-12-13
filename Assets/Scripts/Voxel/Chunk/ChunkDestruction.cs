using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using static VoxelIndex;

internal readonly struct ChunkDestructionResult
{
    internal readonly Vector3[] Positions;
    internal readonly Vector4[] MaterialData;
    internal readonly int Deleted;
    internal readonly Dictionary<BlockType, int> BlockCounts;

    internal ChunkDestructionResult(Vector3[] positions, Vector4[] materialData, int deleted,
        Dictionary<BlockType, int> blockCounts)
    {
        Positions = positions;
        MaterialData = materialData;
        Deleted = deleted;
        BlockCounts = blockCounts;
    }
}

internal static class ChunkDestruction
{
    [ThreadStatic] private static System.Random breakRolls;

    public static float BreakChance(int power, int hardness)
    {
        if (hardness >= 10) return 0f;
        return (hardness - power) switch
        {
            <= 0 => 1f,
            1 => .5f,
            2 => .25f,
            3 => .125f,
            _ => 0f
        };
    }

    public static float BreakChanceAtDistance(float maxChance, float distance, float radius)
    {
        if (radius < 0f || distance > radius || maxChance <= 0f) return 0f;
        if (maxChance >= 1f) return 1f;
        if (radius == 0f) return 0f;
        return maxChance * (1f - Mathf.Clamp01(distance / radius));
    }

    internal static async Task<ChunkDestructionResult> DeleteBlocksAsync(ChunkData data,
        Vector3 point, float radius, int firstY, float[] chances, bool collect)
    {
        await ChunkWork.Workers.WaitAsync().ConfigureAwait(false);
        try
        {
            return await Task.Run(() => Remove(data, point, radius, firstY, chances, collect))
                .ConfigureAwait(false);
        }
        finally
        {
            ChunkWork.Workers.Release();
        }
    }

    private static ChunkDestructionResult Remove(ChunkData data, Vector3 worldHitPoint, float worldRadius,
        int firstY, float[] maxChances, bool collect)
    {
        Vector3Int chunkPosition = data.ChunkPosition;
        Vector3 localHitPoint = worldHitPoint - (Vector3)chunkPosition;
        Vector3Int centerBlocksIndex = Vector3Int.FloorToInt(localHitPoint);
        int radius = Mathf.CeilToInt(worldRadius);
        float sqrRadius = worldRadius * worldRadius;

        // Serialize overlapping blasts on this chunk only. Clone on the first successful hit.
        lock (data)
        {
            var (source, active) = data.Snapshot();
            if (active == 0) return default;
            BlockType[] blocks = null;

            int minX = Math.Max(0, centerBlocksIndex.x - radius);
            int maxX = Math.Min(ChunkData.ChunkSize - 1, centerBlocksIndex.x + radius);

            int minY = Math.Max(0, centerBlocksIndex.y - radius);
            int maxY = Math.Min(ChunkData.ChunkSize - 1, centerBlocksIndex.y + radius);

            int minZ = Math.Max(0, centerBlocksIndex.z - radius);
            int maxZ = Math.Min(ChunkData.ChunkSize - 1, centerBlocksIndex.z + radius);

            if (minX > maxX || minY > maxY || minZ > maxZ)
                return default;

            int deleted = 0;
            int capacity = (maxX - minX + 1) * (maxY - minY + 1) * (maxZ - minZ + 1);
            var positions = collect ? new Vector3[capacity] : null;
            var materialData = collect ? new Vector4[capacity] : null;
            Dictionary<BlockType, int> blockCounts = null;
            Vector3 blockCenterOffset = Vector3.one * 0.5f;
            Vector3 localCenterOffset = blockCenterOffset - localHitPoint;
            for (int z = minZ; z <= maxZ; z++)
            {
                float dz = z + localCenterOffset.z;
                float sqrZ = dz * dz;
                for (int y = minY; y <= maxY; y++)
                {
                    int row = chunkPosition.y + y - firstY;
                    if ((uint)row >= maxChances.Length || maxChances[row] <= 0f) continue;
                    float maxChance = maxChances[row];
                    float dy = y + localCenterOffset.y;
                    float sqrYZ = dy * dy + sqrZ;
                    if (sqrYZ > sqrRadius) continue;

                    for (int x = minX; x <= maxX; x++)
                    {
                        float dx = x + localCenterOffset.x;
                        float sqrDistance = dx * dx + sqrYZ;
                        if (!(sqrDistance <= sqrRadius)) continue;

                        int index = GetIndex(x, y, z);
                        BlockType type = source[index];
                        if (type == BlockType.Air || type == BlockType.Bedrock || type == BlockType.Error)
                            continue;

                        if (maxChance < 1f)
                        {
                            float chance = BreakChanceAtDistance(maxChance, Mathf.Sqrt(sqrDistance), worldRadius);
                            if (chance <= 0f || (breakRolls ??= new System.Random(Guid.NewGuid().GetHashCode())).NextDouble() >= chance)
                                continue;
                        }

                        blocks ??= (BlockType[])source.Clone();
                        blocks[index] = BlockType.Air;
                        if (!collect)
                        {
                            deleted++;
                            continue;
                        }

                        var worldPosition = new Vector3Int(x, y, z) + chunkPosition;
                        positions[deleted] = (Vector3)worldPosition + blockCenterOffset;
                        materialData[deleted] = type.GetMaterialData(worldPosition);
                        deleted++;
                        blockCounts ??= new Dictionary<BlockType, int>();
                        blockCounts.TryGetValue(type, out int count);
                        blockCounts[type] = count + 1;
                    }
                }
            }
            if (deleted > 0) data.PublishRemoval(blocks, deleted);
            return new ChunkDestructionResult(positions, materialData, deleted, blockCounts);
        }
    }
}
