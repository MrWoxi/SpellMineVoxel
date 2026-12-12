using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

public class ChunkSpawner : Singleton<ChunkSpawner>
{
    [SerializeField] int ChunkViewRadiusY = 10;
    [SerializeField] int ChunkViewRadiusXZ = 4;
    [SerializeField] GameObject player;
    [SerializeField] ChunkManager chunkManager;
    [SerializeField] TerrainGenerator terrainGenerator;

    public bool IsWorldReady { get; private set; }

    readonly HashSet<Vector3Int> readyChunks = new HashSet<Vector3Int>();
    Rigidbody playerBody;
    Vector3 savedVelocity;
    Vector3Int? pendingCrossing;
    bool spawning;
    bool rebuildRequested;
    bool failed;
    Vector3 entry;
    Vector3Int? streamedCenter;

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
        if (player == null || spawning || failed) return;
        var center = ChunkOrigin(player.transform.position);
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
                readyChunks.Clear();
            }

            if (!IsWorldReady)
            {
                // Spawn at the centre of a voxel rather than a seam between four colliders.
                var start = new Vector3(Mathf.Floor(entry.x) + .5f, 0, Mathf.Floor(entry.z) + .5f);
                start.y = terrainGenerator.GetSurfaceHeight(start.x, start.z);
                await Populate(ChunkOrigin(start), 1, 1, true);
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
                IsWorldReady = true;
                player.SetActive(true);
                return;
            }

            if (pendingCrossing.HasValue)
            {
                await Populate(pendingCrossing.Value, 1, 1, true);
                if (this == null || rebuildRequested) return;
                Physics.SyncTransforms();
                player.SetActive(true);
                playerBody.linearVelocity = savedVelocity;
                pendingCrossing = null;
                streamedCenter = null;
                return;
            }

            await Populate(center, Mathf.Max(1, ChunkViewRadiusXZ), Mathf.Max(1, ChunkViewRadiusY), false);
            if (this != null && !rebuildRequested && !pendingCrossing.HasValue && ChunkOrigin(player.transform.position) == center) streamedCenter = center;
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

    public void SpawnChunk(Vector3Int position)
    {
        if (!chunkManager.ChunksData.ContainsKey(position))
            SpawnChunk(terrainGenerator.GenerateChunkData(position));
    }

    public void SpawnChunk(ChunkData data)
    {
        var obj = Instantiate(chunkManager.ChunkPrefab, data.ChunkPosition, Quaternion.identity, transform);
        obj.GetComponent<ChunkRendererAsync>().chunkData = data;
        chunkManager.ChunksData.Add(data.ChunkPosition, data);
        chunkManager.ChunksGameObject.Add(data.ChunkPosition, obj);
        chunkManager.ChunksIsActive.Add(data.ChunkPosition, false);
    }

    private async Task Populate(Vector3Int center, int horizontal, int vertical, bool spawnArea)
    {
        var missing = new List<Vector3Int>();
        int extra = spawnArea ? 1 : 0;
        for (int x = -horizontal; x < horizontal + extra; x++)
        for (int y = -vertical; y < vertical + extra; y++)
        for (int z = -horizontal; z < horizontal + extra; z++)
        {
            var position = center + new Vector3Int(x, y, z) * ChunkData.ChunkSize;
            if (!readyChunks.Contains(position)) missing.Add(position);
        }
        missing.Sort((a,b) => (a-center).sqrMagnitude.CompareTo((b-center).sqrMagnitude));
        for (int i = 0; i < missing.Count; i += 32)
        {
            var batch = missing.GetRange(i, Math.Min(32, missing.Count - i));
            var generated = await Task.Run(() => batch.ConvertAll(terrainGenerator.GenerateChunkData));
            if (this == null || rebuildRequested) return;
            var render = new HashSet<ChunkRendererAsync>();
            foreach (var data in generated)
            {
                var pos = data.ChunkPosition;
                if (chunkManager.ChunksGameObject.TryGetValue(pos, out var existing))
                {
                    render.Add(existing.GetComponent<ChunkRendererAsync>());
                    continue;
                }
                SpawnChunk(data);
                render.Add(chunkManager.ChunksGameObject[pos].GetComponent<ChunkRendererAsync>());
                foreach (var offset in Neighbours)
                    if (chunkManager.ChunksGameObject.TryGetValue(pos + offset * ChunkData.ChunkSize, out var neighbor))
                        render.Add(neighbor.GetComponent<ChunkRendererAsync>());
            }
            var tasks = new List<Task>(render.Count);
            foreach (var chunk in render) tasks.Add(chunk.RenderingMeshAsync());
            await Task.WhenAll(tasks);
            if (this == null || rebuildRequested) return;
            foreach (var chunk in render) readyChunks.Add(chunk.chunkData.ChunkPosition);
            if (!spawnArea && (pendingCrossing.HasValue || ChunkOrigin(player.transform.position) != center)) return;
        }
    }

    static readonly Vector3Int[] Neighbours = {Vector3Int.up, Vector3Int.down, Vector3Int.left,
        Vector3Int.right, Vector3Int.forward, Vector3Int.back};

    [ContextMenu("Update Lokarion")]
    public void ReSpawnChunk()
    {
        if (!Application.isPlaying || player == null) return;
        player.SetActive(false);
        IsWorldReady = false;
        pendingCrossing = null;
        failed = false;
        rebuildRequested = true;
    }
}
