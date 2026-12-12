using System;
using System.Collections.Generic;
using UnityEngine;

public class OreGenerator : Singleton<OreGenerator>
{
    [SerializeField] private Ore[] ores = Array.Empty<Ore>();
    [Tooltip("Enable before starting the game to reproduce a particular world.")]
    [SerializeField] private bool useFixedWorldSeed;
    [SerializeField] private int worldSeed = 182;
    internal int? FixedWorldSeed => useFixedWorldSeed ? worldSeed : null;

    // Called by TerrainGenerator on the main thread, before handing chunks to workers.
    internal OreVeins[] CreateSnapshot(int seed)
    {
        var result = new List<OreVeins>();
        foreach (Ore ore in ores)
        {
            if (ore == null || ore.NoiseSettings == null || ore.SellSize <= 0 ||
                ore.MaxHeight <= (ore.ExtendsToDepth ? int.MinValue : ore.MinHeight) ||
                ore.MinRadius <= 0 || ore.MaxRadius < ore.MinRadius ||
                ore.BlockType < BlockType.Coal || ore.BlockType > BlockType.Luminite || ore.Chance <= 0)
                continue;

            result.Add(new OreVeins(ore, seed));
        }

        // A vein can only replace stone, so resolve rarer deposits first.
        result.Sort((a, b) => a.Chance != b.Chance
            ? a.Chance.CompareTo(b.Chance)
            : a.Type.CompareTo(b.Type));
        return result.ToArray();
    }
}

internal sealed class OreVeins
{
    public readonly BlockType Type;
    public readonly int Chance;
    private readonly uint seed;
    private readonly int cellSize, minHeight, maxHeight, minRadius, maxRadius;
    private readonly float density, frequency, amplitude;
    private readonly FastNoiseLite.NoiseType noiseType;

    internal OreVeins(Ore ore, int worldSeed)
    {
        Type = ore.BlockType;
        Chance = ore.Chance;
        seed = Mix(unchecked((uint)worldSeed) ^ (uint)Type);
        cellSize = ore.SellSize;
        minHeight = ore.ExtendsToDepth ? int.MinValue : ore.MinHeight;
        maxHeight = ore.MaxHeight;
        minRadius = ore.MinRadius;
        maxRadius = ore.MaxRadius;
        density = ore.PlotnostiOre;
        noiseType = ore.NoiseSettings.NoiseType;
        frequency = ore.NoiseSettings.Frequency;
        amplitude = ore.NoiseSettings.Amplitude;
    }

    internal bool SpawnsAtHeight(float worldY) => worldY >= minHeight && worldY < maxHeight;

    internal void FillChunk(BlockType[] blocks, Vector3Int origin)
    {
        const int lastBlock = ChunkData.ChunkSize - 1;
        long firstWorldY = Math.Max(origin.y, minHeight);
        long lastWorldY = Math.Min((long)origin.y + lastBlock, (long)maxHeight - 1);
        if (firstWorldY > lastWorldY) return;

        int firstBlockY = (int)(firstWorldY - origin.y);
        int lastBlockY = (int)(lastWorldY - origin.y);

        // A vein centered in another cell or chunk may still reach these blocks.
        int firstCellX = FloorDivide(origin.x - maxRadius, cellSize);
        int lastCellX = FloorDivide(origin.x + lastBlock + maxRadius, cellSize);
        int firstCellY = FloorDivide((int)Math.Max(firstWorldY - maxRadius, minHeight), cellSize);
        int lastCellY = FloorDivide((int)Math.Min(lastWorldY + maxRadius, (long)maxHeight - 1), cellSize);
        int firstCellZ = FloorDivide(origin.z - maxRadius, cellSize);
        int lastCellZ = FloorDivide(origin.z + lastBlock + maxRadius, cellSize);

        // Local to this call so setting the per-vein seed is safe on concurrent workers.
        var noise = new FastNoiseLite();
        noise.SetNoiseType(noiseType);
        noise.SetFrequency(frequency);
        for (int z = firstCellZ; z <= lastCellZ; z++)
        for (int y = firstCellY; y <= lastCellY; y++)
        for (int x = firstCellX; x <= lastCellX; x++)
        {
            uint state = Mix(Mix(Mix(seed ^ (uint)x) ^ (uint)y) ^ (uint)z);
            if (Sample(ref state, 100) >= Chance) continue;

            int centerX = x * cellSize + Sample(ref state, cellSize);
            long centerY = (long)y * cellSize + Sample(ref state, cellSize);
            int centerZ = z * cellSize + Sample(ref state, cellSize);
            if (centerY < minHeight || centerY >= maxHeight) continue;

            // Existing Ore assets use an exclusive upper radius (or a fixed radius when equal).
            int radius = minRadius + Sample(ref state, Math.Max(1, maxRadius - minRadius));
            noise.SetSeed(unchecked((int)Mix(state + 0x9e3779b9u)));
            var center = new Vector3Int(centerX, (int)centerY, centerZ);
            FillVein(blocks, origin, center, radius, firstBlockY, lastBlockY, noise);
        }
    }

    private void FillVein(BlockType[] blocks, Vector3Int origin, Vector3Int center, int radius,
        int firstBlockY, int lastBlockY, FastNoiseLite noise)
    {
        const int lastBlock = ChunkData.ChunkSize - 1;
        int localX = center.x - origin.x;
        long localY = (long)center.y - origin.y;
        int localZ = center.z - origin.z;
        int firstX = Math.Max(0, localX - radius);
        int lastX = Math.Min(lastBlock, localX + radius);
        long firstY = Math.Max(firstBlockY, localY - radius);
        long lastY = Math.Min(lastBlockY, localY + radius);
        int firstZ = Math.Max(0, localZ - radius);
        int lastZ = Math.Min(lastBlock, localZ + radius);
        if (firstY > lastY) return;

        for (int z = firstZ; z <= lastZ; z++)
        for (int y = (int)firstY; y <= (int)lastY; y++)
        for (int x = firstX; x <= lastX; x++)
        {
            int index = Index.GetIndex(x, y, z);
            if (blocks[index] != BlockType.Stone) continue;
            int dx = x - localX, dy = (int)(y - localY), dz = z - localZ;
            float distanceSquared = (float)dx * dx + (float)dy * dy + (float)dz * dz;
            if (distanceSquared >= (float)radius * radius) continue;

            float falloff = 1f - (float)Math.Sqrt(distanceSquared) / radius;
            float value = noise.GetNoise(origin.x + x, origin.y + y, origin.z + z);
            if ((1f + amplitude * value) * 0.5f * falloff > density)
                blocks[index] = Type;
        }
    }

    private static int FloorDivide(int value, int divisor) =>
        value / divisor - (value % divisor < 0 ? 1 : 0);

    private static int Sample(ref uint state, int exclusiveMax)
    {
        state = unchecked(state + 0x9e3779b9u);
        return (int)(Mix(state) % (uint)exclusiveMax);
    }

    // 32-bit avalanche finalizer. Unsigned arithmetic is independent of the runtime's hash seed.
    private static uint Mix(uint value)
    {
        unchecked
        {
            value = (value ^ (value >> 16)) * 0x85ebca6bu;
            value = (value ^ (value >> 13)) * 0xc2b2ae35u;
            return value ^ (value >> 16);
        }
    }
}

[Serializable]
public class NoiseOctaveSettings
{
    public FastNoiseLite.NoiseType NoiseType;
    public float Frequency = 0.2f;
    public float Amplitude = 1f;
}
