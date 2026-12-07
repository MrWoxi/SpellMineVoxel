using NUnit.Framework;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using static Index;

public class ChunkSpawner : Singleton<ChunkSpawner>
{

    bool _spawning = false;
    [SerializeField] int ChunkViewRadiusY = 10;
    [SerializeField] int ChunkViewRadiusXZ = 4;

    [SerializeField] GameObject player;
    [SerializeField] ChunkManager chunkManager;
    [SerializeField] TerrainGenerator terrainGenerator;
    Vector3Int previousPlayerChunkPosition = new Vector3Int(0, 0, 0);
    protected override void Awake()
    {
        base.Awake();
        if (Main != this) return;
    }
    private async void Start()
    {
        if (_spawning) return;
        _spawning = true;

        try
        {
            await SpawnNewChunks(Vector3Int.zero);
        }
        catch (Exception e)
        {
            Debug.LogException(e);
        }
        finally
        {
            _spawning = false;
        }
    }
    private async void FixedUpdate()
    {
        if (player == null) return;

        Vector3Int playerPosition = Vector3Int.FloorToInt(player.transform.position);
        Vector3Int playerChunkPosition = new Vector3Int(
            playerPosition.x & ~(ChunkData.ChunkSize - 1),
            playerPosition.y & ~(ChunkData.ChunkSize - 1),
            playerPosition.z & ~(ChunkData.ChunkSize - 1));
        if (previousPlayerChunkPosition == playerChunkPosition) return;


        if (_spawning) return;    
        _spawning = true;

        previousPlayerChunkPosition = playerChunkPosition;
        try
        {
            await SpawnNewChunks(playerChunkPosition);
        }
        catch (Exception e)
        {
            Debug.LogException(e);
        }
        finally
        {
            _spawning = false;
        }
    }

    private void DisableChunks(Vector3Int playerChunkPosition)
    {
        foreach (KeyValuePair<Vector3Int, GameObject> pair in chunkManager.ChunksGameObject)
        {
            Vector3Int position = pair.Key;
            GameObject chunk = pair.Value;
            bool isVisibleToPlayer =
                Mathf.Abs(position.x - playerChunkPosition.x) <= ChunkViewRadiusXZ * ChunkData.ChunkSize &&
                Mathf.Abs(position.z - playerChunkPosition.z) <= ChunkViewRadiusXZ * ChunkData.ChunkSize;

            if (!isVisibleToPlayer)
            {
                chunk.GetComponent<ChunkRendererAsync>().DisableChunk();
            }
            else
            {
                chunk.GetComponent<ChunkRendererAsync>().EnableChunk();
            }
        }
    }

    public void SpawnChunk(Vector3Int chunkPosition)
    {
        ChunkData chunkData = terrainGenerator.GenerateChunkData(chunkPosition);


            GameObject newChunk = Instantiate(
            chunkManager.ChunkPrefab,
            chunkData.ChunkPosition,
            Quaternion.identity,
            gameObject.transform);

            newChunk.GetComponent<ChunkRendererAsync>().chunkData = chunkData;
            chunkManager.ChunksData.Add(chunkData.ChunkPosition, chunkData);
            chunkManager.ChunksGameObject.Add(chunkData.ChunkPosition, newChunk);
            chunkManager.ChunksIsActive.Add(chunkData.ChunkPosition, false);
        

    }
    public void SpawnChunk(ChunkData chunkData)
    {
        GameObject newChunk = Instantiate(
            chunkManager.ChunkPrefab,
            chunkData.ChunkPosition,
            Quaternion.identity,
            gameObject.transform);

        newChunk.GetComponent<ChunkRendererAsync>().chunkData = chunkData;
        chunkManager.ChunksData.Add(chunkData.ChunkPosition, chunkData);
        chunkManager.ChunksGameObject.Add(chunkData.ChunkPosition, newChunk);
        chunkManager.ChunksIsActive.Add(chunkData.ChunkPosition, false);
    }
    private ChunkData[] GenerateChunksData(Vector3Int playerChunkPosition)
    {
        
        List <ChunkData> AddChunks = new List<ChunkData>();
        for (int x = playerChunkPosition.x - ChunkViewRadiusXZ * ChunkData.ChunkSize; x < playerChunkPosition.x + ChunkViewRadiusXZ * ChunkData.ChunkSize; x += ChunkData.ChunkSize)
        {
            for (int y = playerChunkPosition.y - ChunkViewRadiusY * ChunkData.ChunkSize; y < playerChunkPosition.y + ChunkViewRadiusY * ChunkData.ChunkSize; y += ChunkData.ChunkSize)
            {
                for (int z = playerChunkPosition.z - ChunkViewRadiusXZ * ChunkData.ChunkSize; z < playerChunkPosition.z + ChunkViewRadiusXZ * ChunkData.ChunkSize; z += ChunkData.ChunkSize)
                {
                    Vector3Int positionChunk = new Vector3Int(x, y, z);
                    if (chunkManager.ChunksGameObject.TryGetValue(positionChunk, out GameObject existingChunk)) continue;

                    ChunkData chunkData = terrainGenerator.GenerateChunkData(positionChunk);
                    AddChunks.Add(chunkData);
                    
                }
            }
        }
        return AddChunks.ToArray();
    }
    private void SpawnGameObjectChunks(ChunkData[] chunksData)
    {
        foreach(var chunk in chunksData)
        {
            SpawnChunk(chunk);
        }
    }
    private async Task RenderNewChunks(ChunkData [] chunksData)
    {
        var renderTasks = new List<Task>();
        foreach (var chunk in chunksData)
        {
            renderTasks.Add(chunkManager.ChunksGameObject[chunk.ChunkPosition].GetComponent<ChunkRendererAsync>().RenderingMeshAsync());
        }
        await Task.WhenAll(renderTasks);
    }
    private async Task SpawnNewChunks(Vector3Int playerChunkPosition)
    {
        var TaskGenerateChunksData = Task.Run(() => GenerateChunksData(playerChunkPosition));

        ChunkData[] ChunksData = await TaskGenerateChunksData;

        SpawnGameObjectChunks(ChunksData);
        await RenderNewChunks(ChunksData);
    }
    [ContextMenu("Update Lokarion")]
    public void ReSpawnChunk()
    {
        foreach(GameObject chunk in chunkManager.ChunksGameObject.Values)
        {
            Destroy(chunk);
        }
        chunkManager.ChunksData.Clear();
        chunkManager.ChunksGameObject.Clear();
        chunkManager.ChunksIsActive.Clear();
        terrainGenerator.UpdateNoise();
        previousPlayerChunkPosition = new Vector3Int(100, 0 ,100);

    }
}
