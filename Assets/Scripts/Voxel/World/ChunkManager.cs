using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

public class ChunkManager : Singleton<ChunkManager>
{

    [NonSerialized] public Dictionary<Vector3Int, ChunkData> ChunksData = new Dictionary<Vector3Int, ChunkData>();

    [NonSerialized] public Dictionary<Vector3Int, GameObject> ChunksGameObject = new Dictionary<Vector3Int, GameObject>();
    [NonSerialized] public Dictionary<Vector3Int, bool> ChunksIsActive = new Dictionary<Vector3Int, bool>();

    public GameObject ChunkPrefab;
    public GameObject MovingObjectPrefab;
    public ParticleManager particleManager;

    [SerializeField] private ChunkSpawner chunkSpawner;

    public Action<int> DestroedBlocks;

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
    public async Task DestroyBlocksInChunks(float worldRadius, Vector3 worldHitPoint, float Forse)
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
                    if(!ChunksGameObject.TryGetValue(positionChank, out GameObject chunk))
                    {
                        chunkSpawner.SpawnChunk(positionChank);
                    }
                    Chunks.Add(ChunksGameObject[positionChank]); 
                }
            }
        }

        var deleteTasks = new List<Task<(Vector3[] position, Vector4[] Collor, int countBloks)>>();
        foreach (GameObject chunk in Chunks)
        {
            deleteTasks.Add(chunk.GetComponent<ChunkRendererAsync>().DeleteBlocksAsync(worldHitPoint , worldRadius));
        }


        var results = await Task.WhenAll(deleteTasks);

        int total = 0;
        for (int i = 0; i < results.Length; i++)
            total += results[i].countBloks;


        var allPositions = new Vector3[total];
        var allColors = new Vector4[total];
        int offset = 0;
        for (int i = 0; i < results.Length; i++)
        {
            Array.Copy(results[i].position, 0, allPositions, offset, results[i].countBloks);
            Array.Copy(results[i].Collor, 0, allColors, offset, results[i].countBloks);
            offset += results[i].countBloks;
        }


        particleManager.SpawnParicle(allPositions, allColors, worldHitPoint, worldRadius, Forse);

        for (int i = 0; i < results.Length; i++)
        {
            DestroedBlocks?.Invoke(results[i].countBloks);
        }
        var renderTasks = new List<Task>();
        foreach(GameObject chunk in Chunks)
        {
            renderTasks.Add(chunk.GetComponent<ChunkRendererAsync>().RenderingMeshAsync());
        }
        await Task.WhenAll(renderTasks);
    }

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

        var renderTasks = new List<Task>();
        foreach (GameObject chunk in Chunks)
        {
            renderTasks.Add(chunk.GetComponent<ChunkRendererAsync>().RenderingMeshAsync());
        }
        await Task.WhenAll(renderTasks);
    }

    public ChunkDataObject someStructureField;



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

        foreach (var chunk in Chunks)
        {
            chunk.GetComponent<ChunkRendererAsync>().RenderingMeshAsync();
        }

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

        foreach (var chunk in Chunks)
        {
            chunk.GetComponent<ChunkRendererAsync>().RenderingMeshAsync();
        }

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

        Task[] updateMeshTasks = new Task[Chunks.Count];
        for (int i = 0; i < chunksRendererAsync.Length; i++)
        {
            ChunkRendererAsync chunkRendererAsync = chunksRendererAsync[i];
            updateMeshTasks[i] = chunkRendererAsync.RenderingMeshAsync();
        }
    }
}
