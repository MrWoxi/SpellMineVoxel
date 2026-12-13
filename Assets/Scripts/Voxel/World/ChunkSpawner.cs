using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

public class ChunkSpawner : Singleton<ChunkSpawner>, IChunkPresentation
{
    const int GenerationBatchSize = 64;

    [SerializeField] int ChunkViewRadiusY = 10;
    [SerializeField] int ChunkViewRadiusXZ = 4;
    [SerializeField] GameObject player;
    [SerializeField] ChunkManager chunkManager;
    [SerializeField] TerrainGenerator terrainGenerator;

    public bool IsWorldReady { get; private set; }
    public float InitialLoadProgress { get; private set; }

    readonly HashSet<Vector3Int> readyChunks = new HashSet<Vector3Int>();
    Rigidbody playerBody;
    Vector3 savedVelocity;
    Vector3Int? pendingCrossing;
    bool spawning;
    bool rebuildRequested;
    bool failed;
    Vector3 entry;
    Vector3Int? streamedCenter;
    BoundsInt? visibleBounds;

    private enum Population
    {
        SpawnSearch,
        Initial,
        Crossing,
        Streaming
    }

    protected override void Awake()
    {
        base.Awake();
        if (Main != this || player == null) return;
        playerBody = player.GetComponent<Rigidbody>();
        entry = player.transform.position;
        player.SetActive(false);
    }

    private void FixedUpdate()
    {
        if (!IsWorldReady || pendingCrossing.HasValue || playerBody == null) return;
        var next = ChunkData.Origin(playerBody.position + playerBody.linearVelocity * Time.fixedDeltaTime);
        if (readyChunks.Contains(next)) return;
        savedVelocity = playerBody.linearVelocity;
        pendingCrossing = next;
        player.SetActive(false);
    }

    private async void Update()
    {
        if (player == null || failed) return;
        var center = ChunkData.Origin(player.transform.position);
        if (IsWorldReady) UpdateVisibility(center);
        if (spawning) return;
        if (IsWorldReady && !pendingCrossing.HasValue && streamedCenter == center) return;
        spawning = true;
        try
        {
            if (rebuildRequested)
            {
                rebuildRequested = false;
                chunkManager.ClearChunks();
                terrainGenerator.UpdateNoise();
                streamedCenter = null;
                visibleBounds = null;
                readyChunks.Clear();
            }

            if (!IsWorldReady)
            {
                var start = PlayerSpawn.StartPoint(entry, terrainGenerator);
                var startCenter = ChunkData.Origin(start);
                UpdateVisibility(startCenter);
                await Populate(startCenter, 1, 1, Population.SpawnSearch);
                if (this == null || rebuildRequested) return;
                PlayerSpawn.Place(playerBody, start, chunkManager.ChunkPrefab.layer);
                var finalCenter = ChunkData.Origin(playerBody.position);
                UpdateVisibility(finalCenter);
                await Populate(finalCenter, Mathf.Max(1, ChunkViewRadiusXZ), Mathf.Max(1, ChunkViewRadiusY),
                    Population.Initial);
                if (this == null || rebuildRequested) return;

                Physics.SyncTransforms();
                streamedCenter = finalCenter;
                InitialLoadProgress = 1f;
                IsWorldReady = true;
                player.SetActive(true);
                return;
            }

            if (pendingCrossing.HasValue)
            {
                await Populate(pendingCrossing.Value, 1, 1, Population.Crossing);
                if (this == null || rebuildRequested) return;
                Physics.SyncTransforms();
                player.SetActive(true);
                playerBody.linearVelocity = savedVelocity;
                pendingCrossing = null;
                streamedCenter = null;
                return;
            }

            bool completed = await Populate(center, Mathf.Max(1, ChunkViewRadiusXZ), Mathf.Max(1, ChunkViewRadiusY),
                Population.Streaming);
            if (completed && this != null && !rebuildRequested && !StreamTargetChanged(center))
                streamedCenter = center;
        }
        catch (Exception e)
        {
            if (this != null) { failed = true; Debug.LogException(e, this); }
        }
        finally { spawning = false; }
    }

    private static Vector3Int ChunkIndex(Vector3Int origin)
    {
        int size = ChunkData.ChunkSize;
        return new Vector3Int(origin.x / size, origin.y / size, origin.z / size);
    }

    private void UpdateVisibility(Vector3Int center)
    {
        int horizontal = Mathf.Max(1, ChunkViewRadiusXZ);
        int vertical = Mathf.Max(1, ChunkViewRadiusY);
        var radius = new Vector3Int(horizontal, vertical, horizontal);
        var nextBounds = new BoundsInt(ChunkIndex(center) - radius, radius * 2 + Vector3Int.one);
        if (visibleBounds == nextBounds) return;

        var previousBounds = visibleBounds;
        visibleBounds = nextBounds;
        if (previousBounds.HasValue)
        {
            foreach (var index in previousBounds.Value.allPositionsWithin)
                if (!nextBounds.Contains(index)) SetChunkVisible(index, false);
        }

        foreach (var index in nextBounds.allPositionsWithin)
            if (!previousBounds.HasValue || !previousBounds.Value.Contains(index)) SetChunkVisible(index, true);
    }

    private void SetChunkVisible(Vector3Int index, bool visible)
    {
        if (chunkManager.TryGetChunkObject(index * ChunkData.ChunkSize, out var chunk))
            chunk.GetComponent<MeshRenderer>().forceRenderingOff = !visible;
    }

    public void SpawnChunk(Vector3Int position)
    {
        if (chunkManager.TryGetChunkObject(position, out _)) return;
        if (!chunkManager.TryGetChunkData(position, out var data))
            data = terrainGenerator.GenerateChunkData(position);
        SpawnChunk(data);
    }

    public void SpawnChunk(ChunkData data)
    {
        var position = data.ChunkPosition;
        if (chunkManager.TryGetChunkObject(position, out _)) return;

        var obj = Instantiate(chunkManager.ChunkPrefab, position, Quaternion.identity, transform);
        var renderer = obj.GetComponent<ChunkRendererAsync>();
        renderer.chunkData = data;
        bool visible = visibleBounds.HasValue && visibleBounds.Value.Contains(ChunkIndex(position));
        obj.GetComponent<MeshRenderer>().forceRenderingOff = !visible;
        chunkManager.RegisterChunk(renderer);
    }

    private bool NeedsChunkObject(ChunkData data)
    {
        if (data.ActiveBlockCount == 0) return false;
        if (data.ActiveBlockCount != ChunkData.BlockCount) return true;

        var directions = ChunkData.NeighborDirections;
        for (int face = 0; face < directions.Length; face++)
        {
            var adjacent = data.ChunkPosition + directions[face] * ChunkData.ChunkSize;
            if (chunkManager.TryGetChunkData(adjacent, out var neighbor) &&
                (neighbor.SolidFaces & (1 << (face ^ 1))) == 0) return true;
        }

        return false;
    }

    Task IChunkPresentation.RenderChunksAndNeighborsAsync(List<ChunkData> chunks)
    {
        var positions = new HashSet<Vector3Int>();
        foreach (var chunk in chunks)
        {
            var origin = chunk.ChunkPosition;
            positions.Add(origin);
            foreach (var direction in ChunkData.NeighborDirections)
                positions.Add(origin + direction * ChunkData.ChunkSize);
        }

        var tasks = new List<Task>(positions.Count);
        foreach (var position in positions) tasks.Add(RefreshPreparedChunk(position));
        return Task.WhenAll(tasks);
    }

    private Task RefreshPreparedChunk(Vector3Int position)
    {
        if (chunkManager.TryGetChunkObject(position, out var chunk))
            return chunk.GetComponent<ChunkRendererAsync>().RenderingMeshAsync();

        return readyChunks.Contains(position) ? PrepareChunk(position) : Task.CompletedTask;
    }

    private async Task PrepareChunk(Vector3Int position)
    {
        if (rebuildRequested) return;
        if (!chunkManager.TryGetChunkObject(position, out var chunk))
        {
            if (!chunkManager.TryGetChunkData(position, out var data))
                throw new InvalidOperationException($"Missing generated chunk at {position}");
            if (!NeedsChunkObject(data))
            {
                readyChunks.Add(position);
                return;
            }

            while (!ChunkWork.TryStartMainThreadWork())
            {
                await Awaitable.NextFrameAsync();
                if (this == null || rebuildRequested) return;
                if (chunkManager.TryGetChunkObject(position, out _)) break;
            }

            SpawnChunk(data);
            if (!chunkManager.TryGetChunkObject(position, out chunk))
                throw new InvalidOperationException($"Missing spawned chunk at {position}");
        }

        await chunk.GetComponent<ChunkRendererAsync>().RenderingMeshAsync();
        if (this != null && !rebuildRequested) readyChunks.Add(position);
    }

    private async Task<bool> Populate(Vector3Int center, int horizontal, int vertical, Population population)
    {
        var missing = new List<Vector3Int>();
        for (int ring = 0; ring <= horizontal; ring++)
        foreach (int y in VerticalOffsets(vertical))
        foreach (var offset in HorizontalRing(ring))
        {
            var position = center + new Vector3Int(offset.x, y, offset.y) * ChunkData.ChunkSize;
            if (!readyChunks.Contains(position)) missing.Add(position);
        }

        int targetCount = (horizontal * 2 + 1) * (horizontal * 2 + 1) * (vertical * 2 + 1);
        int preparedCount = targetCount - missing.Count;
        if (population == Population.Initial) InitialLoadProgress = (float)preparedCount / targetCount;

        for (int i = 0; i < missing.Count; i += GenerationBatchSize)
        {
            if (population == Population.Streaming && StreamTargetChanged(center)) return false;
            int count = Math.Min(GenerationBatchSize, missing.Count - i);
            var toGenerate = new HashSet<Vector3Int>();
            for (int index = i; index < i + count; index++)
            {
                var position = missing[index];
                if (!chunkManager.TryGetChunkData(position, out _)) toGenerate.Add(position);

                // Queue adjacent voxel data before meshing so new chunks have their final shared faces.
                foreach (var direction in ChunkData.NeighborDirections)
                {
                    var adjacent = position + direction * ChunkData.ChunkSize;
                    if (!chunkManager.TryGetChunkData(adjacent, out _)) toGenerate.Add(adjacent);
                }
            }

            var refresh = new HashSet<Vector3Int>();
            if (toGenerate.Count > 0)
            {
                var positions = new Vector3Int[toGenerate.Count];
                toGenerate.CopyTo(positions);
                var generated = await GenerateChunks(positions);
                if (this == null || rebuildRequested) return false;

                // A spell may have created and edited a chunk while generation was in flight.
                foreach (var data in generated)
                {
                    if (!chunkManager.TryAddChunkData(data)) continue;
                    foreach (var direction in ChunkData.NeighborDirections)
                    {
                        var adjacent = data.ChunkPosition + direction * ChunkData.ChunkSize;
                        if (readyChunks.Contains(adjacent) || chunkManager.TryGetChunkObject(adjacent, out _))
                            refresh.Add(adjacent);
                    }
                }
            }

            var tasks = new List<Task>(count + refresh.Count);
            bool currentTarget = population != Population.Streaming || !StreamTargetChanged(center);
            if (currentTarget)
            {
                for (int index = i; index < i + count; index++)
                    tasks.Add(PrepareChunk(missing[index]));
            }
            foreach (var position in refresh) tasks.Add(RefreshPreparedChunk(position));

            await Task.WhenAll(tasks);
            if (this == null || rebuildRequested || !currentTarget) return false;
            preparedCount += count;
            if (population == Population.Initial) InitialLoadProgress = (float)preparedCount / targetCount;
        }

        return true;
    }

    private Task<ChunkData[]> GenerateChunks(Vector3Int[] positions)
    {
        var generator = terrainGenerator;
        return Task.Run(() =>
        {
            var generated = new ChunkData[positions.Length];
            var options = new ParallelOptions { MaxDegreeOfParallelism = ChunkWork.WorkerCount };
            Parallel.For(0, positions.Length, options,
                index => generated[index] = generator.GenerateChunkData(positions[index]));
            return generated;
        });
    }

    private bool StreamTargetChanged(Vector3Int center) =>
        pendingCrossing.HasValue || ChunkData.Origin(player.transform.position) != center;

    private static IEnumerable<int> VerticalOffsets(int radius)
    {
        yield return 0;
        for (int distance = 1; distance <= radius; distance++)
        {
            yield return -distance;
            yield return distance;
        }
    }

    private static IEnumerable<Vector2Int> HorizontalRing(int ring)
    {
        if (ring == 0)
        {
            yield return Vector2Int.zero;
            yield break;
        }

        for (int z = 1 - ring; z <= ring; z++) yield return new Vector2Int(ring, z);
        for (int x = ring - 1; x >= -ring; x--) yield return new Vector2Int(x, ring);
        for (int z = ring - 1; z >= -ring; z--) yield return new Vector2Int(-ring, z);
        for (int x = 1 - ring; x <= ring; x++) yield return new Vector2Int(x, -ring);
    }

    [ContextMenu("Regenerate Chunks")]
    public void RegenerateChunks()
    {
        if (!Application.isPlaying || player == null) return;
        player.SetActive(false);
        IsWorldReady = false;
        InitialLoadProgress = 0f;
        pendingCrossing = null;
        failed = false;
        rebuildRequested = true;
    }
}
