using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

public class ChunkSpawner : Singleton<ChunkSpawner>
{
    const int GenerationBatchSize = 64;
    const int ChunkOperationsPerFrame = 8;
    const double ChunkWorkSecondsPerFrame = .003;

    static int workFrame = -1;
    static int workCount;
    static double workStart;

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

    internal static bool TryStartChunkWork()
    {
        int frame = Time.frameCount;
        double now = Time.realtimeSinceStartupAsDouble;
        if (workFrame != frame)
        {
            workFrame = frame;
            workCount = 0;
            workStart = now;
        }

        if (workCount >= ChunkOperationsPerFrame ||
            (workCount > 0 && now - workStart >= ChunkWorkSecondsPerFrame)) return false;
        workCount++;
        return true;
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
        var next = ChunkOrigin(playerBody.position + playerBody.linearVelocity * Time.fixedDeltaTime);
        if (readyChunks.Contains(next)) return;
        savedVelocity = playerBody.linearVelocity;
        pendingCrossing = next;
        player.SetActive(false);
    }

    private async void Update()
    {
        if (player == null || failed) return;
        var center = ChunkOrigin(player.transform.position);
        if (IsWorldReady) UpdateVisibility(center);
        if (spawning) return;
        if (IsWorldReady && !pendingCrossing.HasValue && streamedCenter == center) return;
        spawning = true;
        try
        {
            if (rebuildRequested)
            {
                rebuildRequested = false;
                foreach (var chunk in chunkManager.ChunksGameObject.Values)
                {
                    chunk.SetActive(false);
                    Destroy(chunk);
                }
                chunkManager.ChunksData.Clear();
                chunkManager.ChunksGameObject.Clear();
                chunkManager.ChunksIsActive.Clear();
                terrainGenerator.UpdateNoise();
                streamedCenter = null;
                visibleBounds = null;
                readyChunks.Clear();
            }

            if (!IsWorldReady)
            {
                // Spawn at the centre of a voxel rather than a seam between four colliders.
                var start = new Vector3(Mathf.Floor(entry.x) + .5f, 0, Mathf.Floor(entry.z) + .5f);
                start.y = terrainGenerator.GetSurfaceHeight(start.x, start.z);
                var startCenter = ChunkOrigin(start);
                UpdateVisibility(startCenter);
                await Populate(startCenter, 1, 1, Population.SpawnSearch);
                if (this == null || rebuildRequested) return;
                Physics.SyncTransforms();
                if (!TryFindSpawnFloor(start, out var floor))
                    throw new InvalidOperationException($"No voxel floor near spawn {start} in {readyChunks.Count} prepared chunks.");
                var capsule = player.GetComponent<CapsuleCollider>();
                float feetOffset = (capsule.height * .5f - capsule.center.y) * player.transform.lossyScale.y;
                player.transform.position = floor.point + Vector3.up * (feetOffset + .02f);
                var body = player.GetComponent<Rigidbody>();
                body.position = player.transform.position;
                body.linearVelocity = Vector3.zero;
                body.angularVelocity = Vector3.zero;
                var finalCenter = ChunkOrigin(body.position);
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

    private bool TryFindSpawnFloor(Vector3 start, out RaycastHit floor)
    {
        floor = default;
        for (int ring = 0; ring <= 4; ring++)
        for (int x = -ring; x <= ring; x++)
        for (int z = -ring; z <= ring; z++)
        {
            if (Mathf.Max(Mathf.Abs(x), Mathf.Abs(z)) != ring) continue;
            var top = start + new Vector3(x, ChunkData.ChunkSize, z);
            var hits = Physics.RaycastAll(top, Vector3.down, 2 * ChunkData.ChunkSize,
                1 << chunkManager.ChunkPrefab.layer, QueryTriggerInteraction.Ignore);
            foreach (var hit in hits)
            {
                if (hit.normal.y < .65f || !hit.collider.GetComponentInParent<ChunkRendererAsync>()) continue;
                if (floor.collider == null || hit.distance < floor.distance) floor = hit;
            }
            if (floor.collider != null) return true;
        }
        return false;
    }

    static Vector3Int ChunkOrigin(Vector3 position)
    {
        int mask = ~(ChunkData.ChunkSize - 1);
        var cell = Vector3Int.FloorToInt(position);
        return new Vector3Int(cell.x & mask, cell.y & mask, cell.z & mask);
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
        if (chunkManager.ChunksGameObject.TryGetValue(index * ChunkData.ChunkSize, out var chunk))
            chunk.GetComponent<MeshRenderer>().forceRenderingOff = !visible;
    }

    public void SpawnChunk(Vector3Int position)
    {
        if (chunkManager.ChunksGameObject.ContainsKey(position)) return;
        if (!chunkManager.ChunksData.TryGetValue(position, out var data))
            data = terrainGenerator.GenerateChunkData(position);
        SpawnChunk(data);
    }

    public void SpawnChunk(ChunkData data)
    {
        var position = data.ChunkPosition;
        if (chunkManager.ChunksGameObject.ContainsKey(position)) return;
        if (chunkManager.ChunksData.TryGetValue(position, out var existing)) data = existing;

        var obj = Instantiate(chunkManager.ChunkPrefab, position, Quaternion.identity, transform);
        obj.GetComponent<ChunkRendererAsync>().chunkData = data;
        bool visible = visibleBounds.HasValue && visibleBounds.Value.Contains(ChunkIndex(position));
        obj.GetComponent<MeshRenderer>().forceRenderingOff = !visible;
        chunkManager.ChunksData.TryAdd(position, data);
        chunkManager.ChunksGameObject.Add(position, obj);
        chunkManager.ChunksIsActive.Add(position, false);
    }

    private bool NeedsChunkObject(ChunkData data)
    {
        if (data.ActiveBlockCount == 0) return false;
        if (data.ActiveBlockCount != ChunkData.CountBloks) return true;

        var directions = ChunkManager.NeighborDirections;
        for (int face = 0; face < directions.Length; face++)
        {
            var adjacent = data.ChunkPosition + directions[face] * ChunkData.ChunkSize;
            if (chunkManager.ChunksData.TryGetValue(adjacent, out var neighbor) &&
                (neighbor.SolidFaces & (1 << (face ^ 1))) == 0) return true;
        }

        return false;
    }

    internal Task RefreshPreparedChunk(Vector3Int position)
    {
        if (chunkManager.ChunksGameObject.TryGetValue(position, out var chunk))
            return chunk.GetComponent<ChunkRendererAsync>().RenderingMeshAsync();

        return readyChunks.Contains(position) ? PrepareChunk(position) : Task.CompletedTask;
    }

    private async Task PrepareChunk(Vector3Int position)
    {
        if (rebuildRequested) return;
        if (!chunkManager.ChunksGameObject.TryGetValue(position, out var chunk))
        {
            var data = chunkManager.ChunksData[position];
            if (!NeedsChunkObject(data))
            {
                readyChunks.Add(position);
                return;
            }

            while (!TryStartChunkWork())
            {
                await Awaitable.NextFrameAsync();
                if (this == null || rebuildRequested) return;
                if (chunkManager.ChunksGameObject.ContainsKey(position)) break;
            }

            SpawnChunk(data);
            chunk = chunkManager.ChunksGameObject[position];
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
                if (!chunkManager.ChunksData.ContainsKey(position)) toGenerate.Add(position);

                // Queue adjacent voxel data before meshing so new chunks have their final shared faces.
                foreach (var direction in ChunkManager.NeighborDirections)
                {
                    var adjacent = position + direction * ChunkData.ChunkSize;
                    if (!chunkManager.ChunksData.ContainsKey(adjacent)) toGenerate.Add(adjacent);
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
                    if (!chunkManager.ChunksData.TryAdd(data.ChunkPosition, data)) continue;
                    foreach (var direction in ChunkManager.NeighborDirections)
                    {
                        var adjacent = data.ChunkPosition + direction * ChunkData.ChunkSize;
                        if (readyChunks.Contains(adjacent) || chunkManager.ChunksGameObject.ContainsKey(adjacent))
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
            var options = new ParallelOptions { MaxDegreeOfParallelism = ChunkRendererAsync.WorkerCount };
            Parallel.For(0, positions.Length, options,
                index => generated[index] = generator.GenerateChunkData(positions[index]));
            return generated;
        });
    }

    private bool StreamTargetChanged(Vector3Int center) =>
        pendingCrossing.HasValue || ChunkOrigin(player.transform.position) != center;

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

    [ContextMenu("Update Lokarion")]
    public void ReSpawnChunk()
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
