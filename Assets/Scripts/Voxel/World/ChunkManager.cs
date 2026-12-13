using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Threading.Tasks;
using UnityEngine;

public class ChunkManager : Singleton<ChunkManager>
{

    [NonSerialized] public Dictionary<Vector3Int, ChunkData> ChunksData = new Dictionary<Vector3Int, ChunkData>();

    [NonSerialized] public Dictionary<Vector3Int, GameObject> ChunksGameObject = new Dictionary<Vector3Int, GameObject>();
    [NonSerialized] public Dictionary<Vector3Int, bool> ChunksIsActive = new Dictionary<Vector3Int, bool>();

    public GameObject ChunkPrefab;
    public ParticleManager particleManager;

    [SerializeField] private ChunkSpawner chunkSpawner;

    [SerializeField, Range(0, 9)] private int[] floorHardness = { 0, 0, 2, 4, 6, 8 };

    public int HardnessAt(float worldY)
    {
        TerrainGenerator terrain = TerrainGenerator.Main;
        int floor = terrain != null ? terrain.DepthFloor(worldY) : 0;
        return floor < floorHardness.Length ? floorHardness[floor] : Math.Max(0, 2 * (floor - 1));
    }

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

    public Action<int> DestroedBlocks;
    public event Action<IReadOnlyDictionary<BlockType, int>> BlocksMined;

    internal static readonly Vector3Int[] NeighborDirections =
    {
        Vector3Int.right, Vector3Int.left, Vector3Int.up, Vector3Int.down,
        Vector3Int.forward, Vector3Int.back
    };

    private Task RenderChunksAndNeighborsAsync(List<GameObject> chunks)
    {
        var positions = new HashSet<Vector3Int>();
        foreach (var chunk in chunks)
        {
            if (chunk == null) continue;
            var origin = chunk.GetComponent<ChunkRendererAsync>().chunkData.ChunkPosition;
            positions.Add(origin);
            foreach (var direction in NeighborDirections)
                positions.Add(origin + direction * ChunkData.ChunkSize);
        }

        var tasks = new List<Task>(positions.Count);
        foreach (var position in positions) tasks.Add(chunkSpawner.RefreshPreparedChunk(position));
        return Task.WhenAll(tasks);
    }

    protected override void Awake()
    {   
        base.Awake();
        if (Main != this) return;
    }

    public ChunkData GetChunk(Vector3Int pos)
    {
        Vector3Int posChunk = new Vector3Int
            (
                pos.x & ChunkData.ChunkSize - 1,
                pos.y & ChunkData.ChunkSize - 1,
                pos.z & ChunkData.ChunkSize - 1
            );

        if(ChunksData.TryGetValue(posChunk, out ChunkData value))
        {
            return value;
        }
        return null;
    }
    public Task DestroyBlocksInChunks(float worldRadius, Vector3 worldHitPoint, float Forse)
    {
        PlayerStats miner = PlayerStats.MainPlayerStats;
        return DestroyBlocksInChunks(worldRadius, worldHitPoint, Forse, miner, miner != null ? miner.LifeVersion : 0);
    }

    internal Task DestroyBlocksInChunks(float worldRadius, Vector3 worldHitPoint, float force,
        PlayerStats miner, int miningLife) =>
        RemoveBlocks(worldRadius, worldHitPoint, force, playerMining: true, miner, miningLife);

    public Task DestroyBlocksFromEnemyBlast(float worldRadius, Vector3 worldHitPoint) =>
        worldRadius > 0 && float.IsFinite(worldRadius)
            ? RemoveBlocks(worldRadius, worldHitPoint, 0, playerMining: false)
            : Task.CompletedTask;

    private async Task RemoveBlocks(float worldRadius, Vector3 worldHitPoint, float force, bool playerMining,
        PlayerStats miner = null, int miningLife = 0)
    {
        if (worldRadius < 0 || !float.IsFinite(worldRadius)) return;
        if (playerMining && !CanPublishMining(miner, miningLife)) return;

        Vector3Int centerChunk = Vector3Int.FloorToInt(worldHitPoint);
        int chunkRadius = Mathf.CeilToInt(worldRadius);

        List<GameObject> Chunks = new List<GameObject>();
        for (int x = (centerChunk.x - chunkRadius) & ~(ChunkData.ChunkSize - 1); x <= centerChunk.x + chunkRadius; x += ChunkData.ChunkSize)
        {
            for (int y = (centerChunk.y - chunkRadius) & ~(ChunkData.ChunkSize - 1); y <= centerChunk.y + chunkRadius; y += ChunkData.ChunkSize)
            {
                for (int z = (centerChunk.z - chunkRadius) & ~(ChunkData.ChunkSize - 1); z <= centerChunk.z + chunkRadius; z += ChunkData.ChunkSize)
                {
                    Vector3Int positionChank = new Vector3Int(x, y, z);
                    if(!ChunksGameObject.TryGetValue(positionChank, out GameObject chunk))
                    {
                        if (!playerMining && !ChunksData.ContainsKey(positionChank)) continue;
                        chunkSpawner.SpawnChunk(positionChank);
                        chunk = ChunksGameObject[positionChank];
                    }
                    if (chunk != null) Chunks.Add(chunk);
                }
            }
        }

        // Snapshot each voxel row on the main thread. Enemy blasts use the same progression gate.
        PlayerStats player = playerMining ? miner : PlayerStats.MainPlayerStats;
        int power = player != null ? player.DestructionLevel : 0;
        int firstY = centerChunk.y - chunkRadius;
        var chances = new float[2 * chunkRadius + 1];
        for (int i = 0; i < chances.Length; i++)
            chances[i] = BreakChance(power, HardnessAt(firstY + i));

        var deleteTasks = new List<Task<(Vector3[] positions, Vector4[] materialData, int deleted, Dictionary<BlockType, int> blockCounts)>>();
        foreach (GameObject chunk in Chunks)
        {
            deleteTasks.Add(chunk.GetComponent<ChunkRendererAsync>().DeleteBlocksAsync(worldHitPoint, worldRadius, firstY, chances));
        }


        try
        {
            var results = await Task.WhenAll(deleteTasks);
            if (!playerMining) return;

            int total = 0;
            var blockCounts = new Dictionary<BlockType, int>();
            foreach (var result in results)
            {
                total += result.deleted;
                if (result.blockCounts == null) continue;

                foreach (var entry in result.blockCounts)
                {
                    blockCounts.TryGetValue(entry.Key, out int count);
                    blockCounts[entry.Key] = count + entry.Value;
                }
            }

            if (blockCounts.Count > 0 && CanPublishMining(miner, miningLife))
            {
                var rewards = new ReadOnlyDictionary<BlockType, int>(blockCounts);
                if (miner != null) miner.AddMinedBlocks(rewards, miningLife, worldHitPoint.y);
                if (CanPublishMining(miner, miningLife)) BlocksMined?.Invoke(rewards);
            }

            if (total > 0 && particleManager != null)
            {
                var allPositions = new Vector3[total];
                var allMaterialData = new Vector4[total];
                int offset = 0;
                foreach (var result in results)
                {
                    Array.Copy(result.positions, 0, allPositions, offset, result.deleted);
                    Array.Copy(result.materialData, 0, allMaterialData, offset, result.deleted);
                    offset += result.deleted;
                }
                particleManager.SpawnParicle(allPositions, allMaterialData, worldHitPoint, worldRadius, force);
            }

            foreach (var result in results)
            {
                if (!CanPublishMining(miner, miningLife)) break;
                if (result.deleted > 0) DestroedBlocks?.Invoke(result.deleted);
            }
        }
        finally
        {
            await RenderChunksAndNeighborsAsync(Chunks);
        }
    }

    private static bool CanPublishMining(PlayerStats miner, int miningLife) =>
        ReferenceEquals(miner, null) || (miner != null && miner.CanReceiveMiningRewards(miningLife));

    public async Task BuildBlocksInChunks(float worldRadius, Vector3 worldHitPoint)
    {
        Vector3Int centerChunk = Vector3Int.FloorToInt(worldHitPoint);
        int chunkRadius = Mathf.CeilToInt(worldRadius);

        List<GameObject> Chunks = new List<GameObject>();
        for (int x = (centerChunk.x - chunkRadius) & ~(ChunkData.ChunkSize - 1); x <= centerChunk.x + chunkRadius; x += ChunkData.ChunkSize)
        {
            for (int y = (centerChunk.y - chunkRadius) & ~(ChunkData.ChunkSize - 1); y <= centerChunk.y + chunkRadius; y += ChunkData.ChunkSize)
            {
                for (int z = (centerChunk.z - chunkRadius) & ~(ChunkData.ChunkSize - 1); z <= centerChunk.z + chunkRadius; z += ChunkData.ChunkSize)
                {
                    Vector3Int positionChank = new Vector3Int(x, y, z);
                    if (!ChunksGameObject.TryGetValue(positionChank, out GameObject chunk))
                    {
                        chunkSpawner.SpawnChunk(positionChank);
                    }
                    Chunks.Add(ChunksGameObject[positionChank]);
                }
            }
        }

        var buildTasks = new List<Task>();
        foreach (GameObject chunk in Chunks)
        {
            buildTasks.Add(chunk.GetComponent<ChunkRendererAsync>().BuildBlocksAsync(worldHitPoint, worldRadius));
        }
        await Task.WhenAll(buildTasks);

        await RenderChunksAndNeighborsAsync(Chunks);
    }

    public void AddStructure(Vector3Int position, ChunkDataObject ChunkDataObject)
    {
        if (ChunkDataObject == null) return;

        List<GameObject> Chunks = new List<GameObject>();

        for (int z = position.z & ~(ChunkData.ChunkSize - 1); z < position.z + ChunkDataObject.Size_Z; z += ChunkData.ChunkSize)
            for (int y = position.y & ~(ChunkData.ChunkSize - 1); y < position.y + ChunkDataObject.Size_Y; y += ChunkData.ChunkSize)
                for (int x = position.x & ~(ChunkData.ChunkSize - 1); x < position.x + ChunkDataObject.Size_X; x += ChunkData.ChunkSize)
                {
                    Vector3Int positionChank = new Vector3Int(x, y, z);
                    if (!ChunksGameObject.TryGetValue(positionChank, out GameObject chunk))
                    {
                        chunkSpawner.SpawnChunk(positionChank);
                    }
                    Chunks.Add(ChunksGameObject[positionChank]);
                }

        foreach(var chunk in Chunks)
        {
            chunk.GetComponent<ChunkRendererAsync>().AddStructure(position, ChunkDataObject);
        }

        _ = RenderChunksAndNeighborsAsync(Chunks);

    }

    public void ReplaceOnStructure(Vector3Int position, ChunkDataObject ChunkDataObject)
    {
        if (ChunkDataObject == null || ChunkDataObject.Blocks == null) return;



        List<GameObject> Chunks = new List<GameObject>();

        for (int z = position.z & ~(ChunkData.ChunkSize - 1); z < position.z + ChunkDataObject.Size_Z; z += ChunkData.ChunkSize)
            for (int y = position.y & ~(ChunkData.ChunkSize - 1); y < position.y + ChunkDataObject.Size_Y; y += ChunkData.ChunkSize)
                for (int x = position.x & ~(ChunkData.ChunkSize - 1); x < position.x + ChunkDataObject.Size_X; x += ChunkData.ChunkSize)
                {
                    Vector3Int positionChank = new Vector3Int(x, y, z);
                    if (!ChunksGameObject.TryGetValue(positionChank, out GameObject chunk))
                    {
                        chunkSpawner.SpawnChunk(positionChank);
                    }
                    Chunks.Add(ChunksGameObject[positionChank]);
                }

        foreach (var chunk in Chunks)
        {
            chunk.GetComponent<ChunkRendererAsync>().ReplaceOnStructure(position, ChunkDataObject);
        }

        _ = RenderChunksAndNeighborsAsync(Chunks);

    }
    public async Task SpawnOres(Vector3Int position, OreData oreData)
    {
        if (oreData == null || oreData.Blocks == null) return;

        List<GameObject> Chunks = new List<GameObject>();

        for (int z = position.z & ~(ChunkData.ChunkSize - 1); z < position.z + oreData.Size_Z; z += ChunkData.ChunkSize)
            for (int y = position.y & ~(ChunkData.ChunkSize - 1); y < position.y + oreData.Size_Y; y += ChunkData.ChunkSize)
                for (int x = position.x & ~(ChunkData.ChunkSize - 1); x < position.x + oreData.Size_X; x += ChunkData.ChunkSize)
                {
                    Vector3Int positionChank = new Vector3Int(x, y, z);
                    if (!ChunksGameObject.TryGetValue(positionChank, out GameObject chunk))
                    {
                        chunkSpawner.SpawnChunk(positionChank);
                    }
                    Chunks.Add(ChunksGameObject[positionChank]);
                }


        ChunkRendererAsync[] chunksRendererAsync = new ChunkRendererAsync[Chunks.Count];
        for (int i = 0; i < chunksRendererAsync.Length; i++)
        {
            chunksRendererAsync[i] = Chunks[i].GetComponent<ChunkRendererAsync>();
        }


        Task[] updateDataTasks = new Task[Chunks.Count];
        for (int i = 0; i < chunksRendererAsync.Length; i++) 
        { 
            ChunkRendererAsync chunkRendererAsync = chunksRendererAsync[i];
            updateDataTasks[i] = Task.Run(() => chunkRendererAsync.SpawnOre(position, oreData));
        }

        await Task.WhenAll(updateDataTasks);

        await RenderChunksAndNeighborsAsync(Chunks);
    }
}
