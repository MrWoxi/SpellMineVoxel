using System;
using System.Collections.Generic;
using UnityEngine;

public class OreGenerator : Singleton<OreGenerator>
{
    [SerializeField] private Ore[] ores = Array.Empty<Ore>();
    [SerializeField] private int worldSeed = 182;

    // Called by TerrainGenerator on the main thread, before handing chunks to workers.
    internal OreVeins[] CreateSnapshot()
    {
        var result = new List<OreVeins>();
        foreach (Ore ore in ores)
        {
            if (ore == null || ore.NoiseSettings == null || ore.SellSize <= 0 ||
                ore.MinHeight >= ore.MaxHeight || ore.MinRadius <= 0 || ore.MaxRadius < ore.MinRadius ||
                ore.BlockType < BlockType.Coal || ore.BlockType > BlockType.Luminite || ore.Chance <= 0)
                continue;

            result.Add(new OreVeins(ore, worldSeed));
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
        minHeight = ore.MinHeight;
        maxHeight = ore.MaxHeight;
        minRadius = ore.MinRadius;
        maxRadius = ore.MaxRadius;
        density = ore.PlotnostiOre;
        noiseType = ore.NoiseSettings.NoiseType;
        frequency = ore.NoiseSettings.Frequency;
        amplitude = ore.NoiseSettings.Amplitude;
    }

    internal void FillChunk(BlockType[] blocks, Vector3Int origin)
    {
        Vector3Int last = origin + Vector3Int.one * (ChunkData.ChunkSize - 1);
        if (last.y < minHeight || origin.y >= maxHeight) return;

        // A vein centered in another cell or chunk may still reach these blocks.
        Vector3Int padding = Vector3Int.one * maxRadius;
        Vector3Int firstCell = CellAt(origin - padding);
        Vector3Int lastCell = CellAt(last + padding);
        firstCell.y = Math.Max(firstCell.y, FloorDivide(minHeight, cellSize));
        lastCell.y = Math.Min(lastCell.y, FloorDivide(maxHeight - 1, cellSize));

        // Local to this call so setting the per-vein seed is safe on concurrent workers.
        var noise = new FastNoiseLite();
        noise.SetNoiseType(noiseType);
        noise.SetFrequency(frequency);
        for (int z = firstCell.z; z <= lastCell.z; z++)
        for (int y = firstCell.y; y <= lastCell.y; y++)
        for (int x = firstCell.x; x <= lastCell.x; x++)
        {
            uint state = Mix(Mix(Mix(seed ^ (uint)x) ^ (uint)y) ^ (uint)z);
            if (Sample(ref state, 100) >= Chance) continue;

            var center = new Vector3Int(x * cellSize + Sample(ref state, cellSize),
                y * cellSize + Sample(ref state, cellSize), z * cellSize + Sample(ref state, cellSize));
            if (center.y < minHeight || center.y >= maxHeight) continue;

            // Existing Ore assets use an exclusive upper radius (or a fixed radius when equal).
            int radius = minRadius + Sample(ref state, Math.Max(1, maxRadius - minRadius));
            noise.SetSeed(unchecked((int)Mix(state + 0x9e3779b9u)));
            FillVein(blocks, origin, center, radius, noise);
        }
    }

    private void FillVein(BlockType[] blocks, Vector3Int origin, Vector3Int center, int radius, FastNoiseLite noise)
    {
        Vector3Int local = center - origin;
        Vector3Int extent = Vector3Int.one * radius;
        Vector3Int first = Vector3Int.Max(Vector3Int.zero, local - extent);
        Vector3Int last = Vector3Int.Min(Vector3Int.one * (ChunkData.ChunkSize - 1), local + extent);
        first.y = Math.Max(first.y, minHeight - origin.y);
        last.y = Math.Min(last.y, maxHeight - 1 - origin.y);

        for (int z = first.z; z <= last.z; z++)
        for (int y = first.y; y <= last.y; y++)
        for (int x = first.x; x <= last.x; x++)
        {
            int index = Index.GetIndex(x, y, z);
            if (blocks[index] != BlockType.Stone) continue;
            int dx = x - local.x, dy = y - local.y, dz = z - local.z;
            float distanceSquared = (float)dx * dx + (float)dy * dy + (float)dz * dz;
            if (distanceSquared >= (float)radius * radius) continue;

            float falloff = 1f - (float)Math.Sqrt(distanceSquared) / radius;
            float value = noise.GetNoise(origin.x + x, origin.y + y, origin.z + z);
            if ((1f + amplitude * value) * 0.5f * falloff > density)
                blocks[index] = Type;
        }
    }

    private Vector3Int CellAt(Vector3Int p) =>
        new Vector3Int(FloorDivide(p.x, cellSize), FloorDivide(p.y, cellSize), FloorDivide(p.z, cellSize));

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
