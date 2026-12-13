using System;
using UnityEngine;

public class TerrainGenerator : Singleton<TerrainGenerator>
{
    public int WorldSeed { get; private set; }

    public float BaseHeight;
    public NoiseOctaveSettings[] Octaves;

    [Header("Caves")]
    [SerializeField] private Vector2Int caveEntrance = new Vector2Int(16, 12);
    [SerializeField, Range(112, 180)]
    [Tooltip("Horizontal spacing of cave cells in blocks.")]
    private int caveCellSpacing = 128;
    [SerializeField, Range(1f, 1.35f)]
    [Tooltip("Size multiplier for cave chambers.")]
    private float caveChamberScale = 1.2f;
    [SerializeField, Range(0f, 1f)]
    [Tooltip("Chance of an additional passage between neighboring cave cells.")]
    private float caveLinkChance = 0.75f;
    [SerializeField, Range(0f, 1f)]
    [Tooltip("Strength of cave floor relief. 0 gives flat floors, 1 gives full hills, pits, and bridge fissures.")]
    private float caveReliefScale = 1f;

    [Serializable]
    public class NoiseOctaveSettings
    {
        public FastNoiseLite.NoiseType NoiseType;
        public float Frequency = 0.2f;
        public float Amplitude = 1f;
    }

    private readonly BlockType[] solidChunkVoxelData = new BlockType[ChunkData.CountBloks];
    private readonly BlockType[] airChunkVoxelData = new BlockType[ChunkData.CountBloks];
    private volatile TerrainSnapshot snapshot;

    protected override void Awake()
    {
        base.Awake();
        if (Main != this) return;
        // Pick once per world, independently of the gameplay random sequence.
        int? fixedSeed = TryGetComponent<OreGenerator>(out var ores) ? ores.FixedWorldSeed : null;
        WorldSeed = fixedSeed ?? (Guid.NewGuid().GetHashCode() & int.MaxValue);
        Debug.Log($"World seed = {WorldSeed}", this);
        Array.Fill(solidChunkVoxelData, BlockType.Stone);
        UpdateNoise();
    }

    public void UpdateNoise()
    {
        OreVeins[] oreVeins = TryGetComponent<OreGenerator>(out var ores)
            ? ores.CreateSnapshot(WorldSeed) : Array.Empty<OreVeins>();
        snapshot = new TerrainSnapshot(BaseHeight, Octaves, oreVeins, WorldSeed, caveEntrance,
            Mathf.Clamp(caveCellSpacing, 112, 180), Mathf.Clamp(caveChamberScale, 1f, 1.35f),
            Mathf.Clamp01(caveLinkChance), Mathf.Clamp01(caveReliefScale));
    }

    public float GetSurfaceHeight(float x, float z) => snapshot.GetHeight(x, z);
    public Vector3 CorePosition => snapshot.Caves.CorePosition;
    public int DepthFloor(float worldY) => snapshot.Caves.FloorAt(worldY);
    public float FloorBoundary(int floor) => snapshot.Caves.FloorBoundary(floor);

    internal int CaveFloor(Vector3 position)
    {
        var terrain = snapshot;
        if (terrain == null || position.y >= terrain.GetHeight(position.x, position.z) - 1f) return 0;
        return terrain.Caves.FloorAt(position.y);
    }

    // Alchemy uses the same ore availability as the live world.
    internal bool TryRollOreAtHeight(float worldY, out BlockType ore)
    {
        ore = BlockType.Air;
        TerrainSnapshot terrain = snapshot;
        if (terrain == null) return false;
        int floor = terrain.Caves.FloorAt(worldY);

        int totalWeight = 0;
        foreach (OreVeins vein in terrain.OreVeins)
            if (vein.SpawnsOnFloor(floor))
                totalWeight += Math.Min(100, vein.Chance);

        if (totalWeight == 0) return false;

        int roll = UnityEngine.Random.Range(0, totalWeight);
        foreach (OreVeins vein in terrain.OreVeins)
        {
            if (!vein.SpawnsOnFloor(floor)) continue;
            roll -= Math.Min(100, vein.Chance);
            if (roll >= 0) continue;
            ore = vein.Type;
            return true;
        }

        return false;
    }

    public ChunkData GenerateChunkData(Vector3Int chunkPosition)
    {
        TerrainSnapshot terrain = snapshot;
        float bottomY = chunkPosition.y;
        float topY = (long)chunkPosition.y + (ChunkData.ChunkSize - 1);

        // Snow can extend almost one block above the sampled height.
        if (terrain.HighestSurfaceHeight - bottomY <= -1f)
            return new ChunkData(airChunkVoxelData, chunkPosition, 0);

        var blocks = new BlockType[ChunkData.CountBloks];
        // Ground covers the four blocks immediately below the sampled height.
        if (terrain.LowestSurfaceHeight - topY > 4f)
        {
            int bedrockRows = terrain.Caves.BedrockTop - chunkPosition.y;
            if (bedrockRows >= ChunkData.ChunkSize)
            {
                Array.Fill(blocks, BlockType.Bedrock);
                return new ChunkData(blocks, chunkPosition, blocks.Length);
            }
            Array.Copy(solidChunkVoxelData, blocks, blocks.Length);
            if (bedrockRows > 0)
                for (int z = 0; z < ChunkData.ChunkSize; z++)
                    Array.Fill(blocks, BlockType.Bedrock, z * ChunkData.ChunkSize * ChunkData.ChunkSize,
                        bedrockRows * ChunkData.ChunkSize);
            return CreatePopulatedChunk(terrain, blocks, chunkPosition, blocks.Length);
        }

        var worldHeights = new float[ChunkData.ChunkSize, ChunkData.ChunkSize];
        for (int localX = 0; localX < ChunkData.ChunkSize; localX++)
        {
            float worldX = (long)chunkPosition.x + localX;
            for (int localZ = 0; localZ < ChunkData.ChunkSize; localZ++)
            {
                float worldZ = (long)chunkPosition.z + localZ;
                worldHeights[localX, localZ] = terrain.GetHeight(worldX, worldZ);
            }
        }

        int activeBlockCount = blocks.Length;
        int index = 0;
        for (int localZ = 0; localZ < ChunkData.ChunkSize; localZ++)
        for (int localY = 0; localY < ChunkData.ChunkSize; localY++)
        {
            float worldY = (long)chunkPosition.y + localY;
            for (int localX = 0; localX < ChunkData.ChunkSize; localX++, index++)
            {
                float worldHeight = worldHeights[localX, localZ];
                float depth = worldHeight - worldY;
                if (worldHeight > 32f && depth > -1f && depth < 0f)
                    blocks[index] = BlockType.Snow;
                else if (depth <= 1f && depth > 0f)
                    blocks[index] = BlockType.Grass;
                else if (depth <= 4f && depth > 0f)
                    blocks[index] = BlockType.Ground;
                else if (worldY < worldHeight)
                    blocks[index] = BlockType.Stone;
                else
                    activeBlockCount--;
            }
        }

        return CreatePopulatedChunk(terrain, blocks, chunkPosition, activeBlockCount);
    }

    private static ChunkData CreatePopulatedChunk(TerrainSnapshot terrain, BlockType[] blocks,
        Vector3Int position, int activeBlockCount)
    {
        if (activeBlockCount > 0)
            activeBlockCount = terrain.Caves.CarveChunk(blocks, position, activeBlockCount);

        if (activeBlockCount > 0)
        {
            foreach (OreVeins ore in terrain.OreVeins)
                ore.FillChunk(blocks, position, terrain.Caves);
        }

        return new ChunkData(blocks, position, activeBlockCount);
    }

    private sealed class TerrainSnapshot
    {
        private const float SpawnRadius = 5f;
        private const float BlendRadius = 10f;

        internal readonly float LowestSurfaceHeight;
        internal readonly float HighestSurfaceHeight;
        internal readonly OreVeins[] OreVeins;
        internal readonly CaveGenerator Caves;

        private readonly float baseHeight;
        private readonly (FastNoiseLite Noise, float Amplitude)[] octaves;

        internal TerrainSnapshot(float baseHeight, NoiseOctaveSettings[] settings, OreVeins[] oreVeins,
            int worldSeed, Vector2Int caveEntrance, int caveCellSpacing, float caveChamberScale,
            float caveLinkChance, float caveReliefScale)
        {
            this.baseHeight = baseHeight;
            OreVeins = oreVeins;
            octaves = new (FastNoiseLite, float)[settings.Length];
            float minOffset = 0f;
            float maxOffset = 0f;
            for (int i = 0; i < settings.Length; i++)
            {
                NoiseOctaveSettings octave = settings[i];
                var noise = new FastNoiseLite(unchecked(worldSeed + i));
                noise.SetNoiseType(octave.NoiseType);
                noise.SetFrequency(octave.Frequency);
                octaves[i] = (noise, octave.Amplitude);

                // Squared noise lies in [0, 1], so each signed octave only extends one bound.
                float limit = octave.Amplitude / 2f;
                minOffset += Math.Min(0f, limit);
                maxOffset += Math.Max(0f, limit);
            }
            LowestSurfaceHeight = minOffset + baseHeight;
            HighestSurfaceHeight = maxOffset + baseHeight;

            int surfaceY = Mathf.CeilToInt(GetHeight(caveEntrance.x, caveEntrance.y));
            Vector2Int approach = caveEntrance + CaveGenerator.ApproachOffset;
            int approachSurfaceY = Mathf.CeilToInt(GetHeight(approach.x, approach.y));
            Caves = new CaveGenerator(worldSeed, new Vector3Int(caveEntrance.x, surfaceY, caveEntrance.y),
                approachSurfaceY, caveCellSpacing, caveChamberScale, caveLinkChance, caveReliefScale);
        }

        internal float GetHeight(float worldX, float worldZ)
        {
            // The player, workshop and cave approach share a level starting area.
            float distanceSquared = worldX * worldX + worldZ * worldZ;
            if (distanceSquared <= SpawnRadius * SpawnRadius) return baseHeight;

            float height = 0f;
            foreach (var octave in octaves)
            {
                float noise = octave.Noise.GetNoise(worldX, worldZ);
                height += noise * noise * octave.Amplitude / 2f;
            }
            if (distanceSquared < BlendRadius * BlendRadius)
            {
                float t = ((float)Math.Sqrt(distanceSquared) - SpawnRadius) / (BlendRadius - SpawnRadius);
                height *= t * t * (3f - 2f * t);
            }
            return height + baseHeight;
        }
    }
}
