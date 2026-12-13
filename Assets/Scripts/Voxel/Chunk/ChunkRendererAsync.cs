using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using static Index;
using static BlockTypeExtensions;
[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer), typeof(MeshCollider))]
public class ChunkRendererAsync : MonoBehaviour
{
    internal static readonly int WorkerCount = Math.Clamp(Environment.ProcessorCount - 1, 1, 4);
    private static readonly SemaphoreSlim _semaphore = new SemaphoreSlim(WorkerCount);
    private readonly SemaphoreSlim chunkOperations = new SemaphoreSlim(1);

    [NonSerialized]
    public ChunkData chunkData = new ChunkData();

    Mesh chunkMesh;
    private Task renderTask = Task.CompletedTask;
    private BlockType[] renderedBlocks;
    private BlockType[][] renderedNeighbors;


    private MeshFilter meshFilter;
    private MeshRenderer meshRenderer;
    private MeshCollider meshCollider;
    private ChunkManager parentChunks;


    // Статические направления (без аллокаций)
    private static readonly Vector3Int Right = Vector3Int.right;
    private static readonly Vector3Int Left = Vector3Int.left;
    private static readonly Vector3Int Up = Vector3Int.up;
    private static readonly Vector3Int Down = Vector3Int.down;
    private static readonly Vector3Int Forward = Vector3Int.forward;
    private static readonly Vector3Int Back = Vector3Int.back;

    private void Awake()
    {
        meshFilter = GetComponent<MeshFilter>();
        meshRenderer = GetComponent<MeshRenderer>();
        meshCollider = GetComponent<MeshCollider>();
        parentChunks = GetComponentInParent<ChunkManager>();
        DisableChunk();
    }

    private void OnDestroy()
    {
        if (chunkMesh != null) Destroy(chunkMesh);
    }

    private BlockType[] GetNeighborBlocks(Vector3Int direction)
    {
        var origin = chunkData.ChunkPosition + direction * ChunkData.ChunkSize;
        return parentChunks.ChunksData.TryGetValue(origin, out var neighbor)
            ? Volatile.Read(ref neighbor.Blocks) : null;
    }

    private void CountActiveBlocks()
    {
        if(chunkData.ActiveBlockCount != -1) return;
        

        chunkData.ActiveBlockCount = 0;
        for (int i = 0; i < ChunkData.CountBloks; i++)
        {
            if (chunkData.Blocks[i] != BlockType.Air)
            {
                chunkData.ActiveBlockCount++;
            }
        }

    }

    

    private T EditBlocks<T>(Func<BlockType[], (T result, bool changed)> edit)
    {
        lock (chunkData)
        {
            CountActiveBlocks();
            // Mesh workers can keep reading the previous array after an edit is published.
            var blocks = (BlockType[])chunkData.Blocks.Clone();
            var (result, changed) = edit(blocks);
            if (changed)
            {
                chunkData.UpdateSolidFaces(blocks);
                Volatile.Write(ref chunkData.Blocks, blocks);
            }
            return result;
        }
    }

    public Task RenderingMeshAsync()
    {
        if (renderTask.IsCompleted) renderTask = RenderLatestMeshAsync();
        return renderTask;
    }

    private async Task RenderLatestMeshAsync()
    {
        while (this != null)
        {
            await _semaphore.WaitAsync();
            try
            {
                if (this == null) return;
                BlockType[] blocks;
                int activeBlocks;
                lock (chunkData)
                {
                    CountActiveBlocks();
                    blocks = chunkData.Blocks;
                    activeBlocks = chunkData.ActiveBlockCount;
                }

                var directions = ChunkManager.NeighborDirections;
                var neighbors = new BlockType[directions.Length][];
                for (int i = 0; i < directions.Length; i++) neighbors[i] = GetNeighborBlocks(directions[i]);

                if (ReferenceEquals(blocks, renderedBlocks) && SameNeighborFaces(blocks, renderedNeighbors, neighbors))
                {
                    renderedNeighbors = neighbors;
                    return;
                }

                var data = activeBlocks == 0 ? default : await Task.Run(() => GenerateMeshData(blocks, neighbors, activeBlocks));
                if (this == null) return;

                bool writesMesh = meshCollider.sharedMesh != null || data.Triangles?.Length > 0;
                if (writesMesh)
                {
                    while (!ChunkSpawner.TryStartChunkWork())
                    {
                        await Awaitable.NextFrameAsync();
                        if (this == null) return;
                    }
                }

                if (!ReferenceEquals(blocks, Volatile.Read(ref chunkData.Blocks))) continue;

                bool neighborsChanged = false;
                for (int i = 0; i < directions.Length; i++)
                {
                    var current = GetNeighborBlocks(directions[i]);
                    neighborsChanged |= !SameNeighborFace(blocks, neighbors[i], current, i);
                    neighbors[i] = current;
                }
                if (neighborsChanged) continue;

                if (writesMesh) ApplyMeshData(data);
                renderedBlocks = blocks;
                renderedNeighbors = neighbors;
                return;
            }
            finally
            {
                _semaphore.Release();
            }
        }
    }

    private static bool SameNeighborFaces(BlockType[] blocks, BlockType[][] previous, BlockType[][] current)
    {
        for (int face = 0; face < current.Length; face++)
            if (!SameNeighborFace(blocks, previous[face], current[face], face))
                return false;
        return true;
    }

    private static bool SameNeighborFace(BlockType[] blocks, BlockType[] previous, BlockType[] current, int face)
    {
        if (ReferenceEquals(previous, current)) return true;
        for (int cell = 0; cell < ChunkData.ChunkSize * ChunkData.ChunkSize; cell++)
        {
            if (blocks[ChunkData.FaceIndex(face, cell)] == BlockType.Air) continue;
            int index = ChunkData.FaceIndex(face ^ 1, cell);
            bool wasAir = (previous?[index] ?? BlockType.Stone) == BlockType.Air;
            bool isAir = (current?[index] ?? BlockType.Stone) == BlockType.Air;
            if (wasAir != isAir) return false;
        }
        return true;
    }

    private ChunkMeshData GenerateMeshData(BlockType[] blocks, BlockType[][] neighbors, int activeBlocks)
    {

        List<Vector4> uv3s = new List<Vector4>();
        var verts = new List<Vector3>();
        var tris = new List<int>();
        var uvs = new List<Vector2>();
        if (activeBlocks == ChunkData.CountBloks)
        {
            for (int face = 0; face < neighbors.Length; face++)
            {
                for (int cell = 0; cell < ChunkData.ChunkSize * ChunkData.ChunkSize; cell++)
                {
                    if ((neighbors[face]?[ChunkData.FaceIndex(face ^ 1, cell)] ?? BlockType.Stone) != BlockType.Air)
                        continue;
                    int index = ChunkData.FaceIndex(face, cell);
                    XYZ(index, out int x, out int y, out int z);
                    var position = new Vector3Int(x, y, z);
                    var type = blocks[index];
                    switch (face)
                    {
                        case 0: GenerateSideX_Right(position, verts, tris, uvs, uv3s, type); break;
                        case 1: GenerateSideX_Left(position, verts, tris, uvs, uv3s, type); break;
                        case 2: GenerateSideY_Up(position, verts, tris, uvs, uv3s, type); break;
                        case 3: GenerateSideY_Down(position, verts, tris, uvs, uv3s, type); break;
                        case 4: GenerateSideZ_Forward(position, verts, tris, uvs, uv3s, type); break;
                        case 5: GenerateSideZ_Back(position, verts, tris, uvs, uv3s, type); break;
                    }
                }
            }
        }
        else
        {
            for (int index = 0; index < blocks.Length; index++)
            {
                var type = blocks[index];
                if (type == BlockType.Air) continue;

                XYZ(index, out int x, out int y, out int z);
                var position = new Vector3Int(x, y, z);
                if (GetBlocksAtPosition(position + Right, blocks, neighbors) == BlockType.Air) GenerateSideX_Right(position, verts, tris, uvs, uv3s, type);
                if (GetBlocksAtPosition(position + Left, blocks, neighbors) == BlockType.Air) GenerateSideX_Left(position, verts, tris, uvs, uv3s, type);
                if (GetBlocksAtPosition(position + Up, blocks, neighbors) == BlockType.Air) GenerateSideY_Up(position, verts, tris, uvs, uv3s, type);
                if (GetBlocksAtPosition(position + Down, blocks, neighbors) == BlockType.Air) GenerateSideY_Down(position, verts, tris, uvs, uv3s, type);
                if (GetBlocksAtPosition(position + Forward, blocks, neighbors) == BlockType.Air) GenerateSideZ_Forward(position, verts, tris, uvs, uv3s, type);
                if (GetBlocksAtPosition(position + Back, blocks, neighbors) == BlockType.Air) GenerateSideZ_Back(position, verts, tris, uvs, uv3s, type);
            }
        }
        ChunkMeshData chunkMeshData = new ChunkMeshData();
        chunkMeshData.Vertices = verts.ToArray();
        chunkMeshData.Triangles = tris.ToArray();
        chunkMeshData.UVs = uvs.ToArray();
        chunkMeshData.ActiveBlockCount = activeBlocks;
        chunkMeshData.UV3s = uv3s.ToArray();
        chunkMeshData.Normals = new Vector3[verts.Count];
        for (int i = 0; i < verts.Count; i += 4)
        {
            Vector3 normal = Vector3.Cross(verts[i + 1] - verts[i], verts[i + 2] - verts[i]);
            for (int vertex = i; vertex < i + 4; vertex++) chunkMeshData.Normals[vertex] = normal;
        }

        return chunkMeshData;
    }

    public void DisableChunk()
    {
        meshRenderer.enabled = false;
        meshCollider.enabled = false;
    }
    public void EnableChunk()
    {
        meshRenderer.enabled = true;
        meshCollider.enabled = true;
    }
    private void ApplyMeshData(ChunkMeshData data)
    {
        if (chunkMesh != null)
        {
            meshCollider.sharedMesh = null;
            chunkMesh.Clear();
        }

        if (data.Triangles == null || data.Triangles.Length == 0)
        {
            DisableChunk();
            return;
        }

        if (chunkMesh == null) chunkMesh = new Mesh();
        chunkMesh.indexFormat = data.Vertices.Length > ushort.MaxValue
            ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
        chunkMesh.vertices = data.Vertices;
        chunkMesh.SetTriangles(data.Triangles, 0, false);
        chunkMesh.uv = data.UVs;
        chunkMesh.SetUVs(2, data.UV3s);
        chunkMesh.normals = data.Normals;
        chunkMesh.bounds = new Bounds(
            ChunkData.ChunkSizeVector / 2,
            ChunkData.ChunkSizeVector);
        meshCollider.sharedMesh = chunkMesh;
        meshFilter.sharedMesh = chunkMesh;
        EnableChunk();

    }



    private static BlockType GetBlocksAtPosition(Vector3Int position, BlockType[] blocks, BlockType[][] neighbors)
    {
        const int size = ChunkData.ChunkSize;
        const int mask = size - 1;
        if (position.x >= size) blocks = neighbors[0];
        else if (position.x < 0) blocks = neighbors[1];
        else if (position.y >= size) blocks = neighbors[2];
        else if (position.y < 0) blocks = neighbors[3];
        else if (position.z >= size) blocks = neighbors[4];
        else if (position.z < 0) blocks = neighbors[5];

        return blocks?[GetIndex(position.x & mask, position.y & mask, position.z & mask)] ?? BlockType.Stone;
    }


    private void AddMaterialData(List<Vector4> uv3s, BlockType type, Vector3Int localPosition)
    {
        Vector4 data = type.GetMaterialData(chunkData.ChunkPosition + localPosition);
        for (int i = 0; i < 4; i++) uv3s.Add(data);
    }

    private void GenerateSideZ_Back(Vector3Int BlocksPosition, List<Vector3> verts, List<int> tris, List<Vector2> uvs, List<Vector4> uv3s, BlockType blockType)
    {
        AddMaterialData(uv3s, blockType, BlocksPosition);

        verts.Add((new Vector3(0, 0, 0) + BlocksPosition));
        verts.Add((new Vector3(0, 1, 0) + BlocksPosition));
        verts.Add((new Vector3(1, 0, 0) + BlocksPosition));
        verts.Add((new Vector3(1, 1, 0) + BlocksPosition));

        AddQuadTriangles(verts, tris, uvs);
    }
    private void GenerateSideZ_Forward(Vector3Int BlocksPosition, List<Vector3> verts, List<int> tris, List<Vector2> uvs, List<Vector4> uv3s, BlockType blockType)
    {
        AddMaterialData(uv3s, blockType, BlocksPosition);

        verts.Add((new Vector3(0, 0, 1) + BlocksPosition) );
        verts.Add((new Vector3(1, 0, 1) + BlocksPosition) );
        verts.Add((new Vector3(0, 1, 1) + BlocksPosition) );
        verts.Add((new Vector3(1, 1, 1) + BlocksPosition) );
        AddQuadTriangles(verts, tris, uvs);
    }

    private void GenerateSideX_Left(Vector3Int BlocksPosition, List<Vector3> verts, List<int> tris, List<Vector2> uvs, List<Vector4> uv3s, BlockType blockType)
    {
        AddMaterialData(uv3s, blockType, BlocksPosition);
        verts.Add((new Vector3(0, 0, 0) + BlocksPosition) );
        verts.Add((new Vector3(0, 0, 1) + BlocksPosition) );
        verts.Add((new Vector3(0, 1, 0) + BlocksPosition) );
        verts.Add((new Vector3(0, 1, 1) + BlocksPosition) );

        AddQuadTriangles(verts, tris, uvs);
    }
    private void GenerateSideX_Right(Vector3Int BlocksPosition, List<Vector3> verts, List<int> tris, List<Vector2> uvs, List<Vector4> uv3s, BlockType blockType)
    {
        AddMaterialData(uv3s, blockType, BlocksPosition);
        verts.Add((new Vector3(1, 0, 0) + BlocksPosition) );
        verts.Add((new Vector3(1, 1, 0) + BlocksPosition) );
        verts.Add((new Vector3(1, 0, 1) + BlocksPosition) );
        verts.Add((new Vector3(1, 1, 1) + BlocksPosition) );

        AddQuadTriangles(verts, tris, uvs);
    }

    private void GenerateSideY_Down(Vector3Int BlocksPosition, List<Vector3> verts, List<int> tris, List<Vector2> uvs, List<Vector4> uv3s, BlockType blockType)
    {
        AddMaterialData(uv3s, blockType, BlocksPosition);
        verts.Add((new Vector3(0, 0, 0) + BlocksPosition) );
        verts.Add((new Vector3(1, 0, 0) + BlocksPosition) );
        verts.Add((new Vector3(0, 0, 1) + BlocksPosition) );
        verts.Add((new Vector3(1, 0, 1) + BlocksPosition) );

        AddQuadTriangles(verts, tris, uvs);
    }
    private void GenerateSideY_Up(Vector3Int BlocksPosition, List<Vector3> verts, List<int> tris, List<Vector2> uvs, List<Vector4> uv3s, BlockType blockType)
    {
        AddMaterialData(uv3s, blockType, BlocksPosition);
        verts.Add((new Vector3(0, 1, 0) + BlocksPosition) );
        verts.Add((new Vector3(0, 1, 1) + BlocksPosition) );
        verts.Add((new Vector3(1, 1, 0) + BlocksPosition) );
        verts.Add((new Vector3(1, 1, 1) + BlocksPosition) );

        AddQuadTriangles(verts, tris, uvs);
    }
    private void AddQuadTriangles(List<Vector3> verts, List<int> tris, List<Vector2> uvs)
    {
        
        uvs.Add(new Vector2(0, 0));
        uvs.Add(new Vector2(0, 1));
        uvs.Add(new Vector2(1, 0));
        uvs.Add(new Vector2(1, 1));


        int vertexCount = verts.Count;
        tris.Add(vertexCount - 4);
        tris.Add(vertexCount - 3);
        tris.Add(vertexCount - 2);

        tris.Add(vertexCount - 3);
        tris.Add(vertexCount - 1);
        tris.Add(vertexCount - 2);
    }
    [ThreadStatic] private static System.Random breakRolls;

    internal async Task<(Vector3[] positions, Vector4[] materialData, int deleted, Dictionary<BlockType, int> blockCounts)>
        DeleteBlocksAsync(Vector3 worldHitPoint, float worldRadius, int firstY, float[] maxChances)
    {
        Vector3Int chunkPosition = chunkData.ChunkPosition;
        Vector3 localHitPoint = worldHitPoint - (Vector3)chunkPosition;
        Vector3Int centerBlocksIndex = Vector3Int.FloorToInt(localHitPoint);
        int radius = Mathf.CeilToInt(worldRadius);
        float sqrRadius = worldRadius * worldRadius;
        await chunkOperations.WaitAsync();
        await _semaphore.WaitAsync();
        try
        {
            return await Task.Run(() => EditBlocks<(Vector3[], Vector4[], int, Dictionary<BlockType, int>)>(blocks =>
            {
                if (chunkData.ActiveBlockCount == 0)
                    return ((Array.Empty<Vector3>(), Array.Empty<Vector4>(), 0, null), false);

                int minX = System.Math.Max(0, centerBlocksIndex.x - radius);
                int maxX = System.Math.Min(ChunkData.ChunkSize - 1, centerBlocksIndex.x + radius);

                int minY = System.Math.Max(0, centerBlocksIndex.y - radius);
                int maxY = System.Math.Min(ChunkData.ChunkSize - 1, centerBlocksIndex.y + radius);

                int minZ = System.Math.Max(0, centerBlocksIndex.z - radius);
                int maxZ = System.Math.Min(ChunkData.ChunkSize - 1, centerBlocksIndex.z + radius);

                if (minX > maxX || minY > maxY || minZ > maxZ)
                    return ((Array.Empty<Vector3>(), Array.Empty<Vector4>(), 0, null), false);

                int deleted = 0;
                int capacity = (maxX - minX + 1) * (maxY - minY + 1) * (maxZ - minZ + 1);
                var positions = new Vector3[capacity];
                var materialData = new Vector4[capacity];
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
                            BlockType type = blocks[index];
                            if (type == BlockType.Air || type == BlockType.Bedrock || type == BlockType.Error)
                                continue;

                            if (maxChance < 1f)
                            {
                                float chance = ChunkManager.BreakChanceAtDistance(maxChance, Mathf.Sqrt(sqrDistance), worldRadius);
                                if (chance <= 0f || (breakRolls ??= new System.Random(Guid.NewGuid().GetHashCode())).NextDouble() >= chance)
                                    continue;
                            }

                            var worldPosition = new Vector3Int(x, y, z) + chunkPosition;
                            positions[deleted] = (Vector3)worldPosition + blockCenterOffset;
                            materialData[deleted] = type.GetMaterialData(worldPosition);
                            blocks[index] = BlockType.Air;

                            deleted++;
                            blockCounts ??= new Dictionary<BlockType, int>();
                            blockCounts.TryGetValue(type, out int count);
                            blockCounts[type] = count + 1;
                        }
                    }
                }
                chunkData.ActiveBlockCount -= deleted;
                return ((positions, materialData, deleted, blockCounts), deleted > 0);
            }));
        }
        finally
        {
            _semaphore.Release();
            chunkOperations.Release();
        }
    }

    public async Task BuildBlocksAsync(Vector3 worldHitPoint, float worldRadius)
    {
        Vector3 localPoint = transform.InverseTransformPoint(worldHitPoint);
        await chunkOperations.WaitAsync();
        await _semaphore.WaitAsync();
        try
        {
            await Task.Run(() => EditBlocks(blocks =>
            {
                if (chunkData.ActiveBlockCount == ChunkData.CountBloks) return (0, false);

                Vector3Int centerBlocksIndex = Vector3Int.FloorToInt(localPoint);
                int radius = Mathf.CeilToInt(worldRadius);

                float sqrRadius = radius * radius;


                int minX = System.Math.Max(0, centerBlocksIndex.x - radius);
                int maxX = System.Math.Min(ChunkData.ChunkSize - 1, centerBlocksIndex.x + radius);

                int minY = System.Math.Max(0, centerBlocksIndex.y - radius);
                int maxY = System.Math.Min(ChunkData.ChunkSize - 1, centerBlocksIndex.y + radius);

                int minZ = System.Math.Max(0, centerBlocksIndex.z - radius);
                int maxZ = System.Math.Min(ChunkData.ChunkSize - 1, centerBlocksIndex.z + radius);

                int addBlocksCount = 0;
                int index;

                for (int z = minZ; z <= maxZ; z++)
                {
                    for (int y = minY; y <= maxY; y++)
                    {

                        for (int x = minX; x <= maxX; x++)
                        {
                            if (x < 0 || x >= ChunkData.ChunkSize ||
                                y < 0 || y >= ChunkData.ChunkSize ||
                                z < 0 || z >= ChunkData.ChunkSize)
                            {
                                continue;
                            }

                            int dx = x - centerBlocksIndex.x;
                            int dy = y - centerBlocksIndex.y;
                            int dz = z - centerBlocksIndex.z;

                            if (dx * dx + dy * dy + dz * dz <= sqrRadius)
                            {
                                index = GetIndex(x, y, z);

                                if (blocks[index] == BlockType.Air)
                                {
                                    blocks[index] = BlockType.Stone;
                                    addBlocksCount += 1;
                                }

                            }

                        }
                    }
                }
                chunkData.ActiveBlockCount += addBlocksCount;
                return (addBlocksCount, addBlocksCount > 0);
            }));
        }
        finally
        {
            _semaphore.Release();
            chunkOperations.Release();
        }
    }

    public void SpawnOre(Vector3Int StartPositionStructure, OreData oreData) => EditBlocks(blocks =>
    {
        Vector3Int ChankWorldPosition = chunkData.ChunkPosition;

        int minX = System.Math.Max(0, StartPositionStructure.x - ChankWorldPosition.x);
        int maxX = System.Math.Min(ChunkData.ChunkSize, StartPositionStructure.x + oreData.Size_X - ChankWorldPosition.x);

        int minY = System.Math.Max(0, StartPositionStructure.y - ChankWorldPosition.y);
        int maxY = System.Math.Min(ChunkData.ChunkSize, StartPositionStructure.y + oreData.Size_Y - ChankWorldPosition.y);

        int minZ = System.Math.Max(0, StartPositionStructure.z - ChankWorldPosition.z);
        int maxZ = System.Math.Min(ChunkData.ChunkSize, StartPositionStructure.z + oreData.Size_Z - ChankWorldPosition.z);


        bool changed = false;
        int index_1;
        int index_2;
        for (int z = minZ; z < maxZ; z++)
        {
            for (int y = minY; y < maxY; y++)
            {
                for (int x = minX; x < maxX; x++)
                {
                    index_1 = GetIndex(x, y, z);
                    index_2 = (ChankWorldPosition.x + x - StartPositionStructure.x) + (ChankWorldPosition.y + y - StartPositionStructure.y) * oreData.Size_X + (ChankWorldPosition.z + z - StartPositionStructure.z) * oreData.Size_X * oreData.Size_Y;
                    if (oreData.Blocks[index_2] != BlockType.Air && blocks[index_1] == BlockType.Stone)
                    {
                        blocks[index_1] = oreData.Blocks[index_2];
                        changed = true;
                    }

                }
            }
        }
        return (changed, changed);
    });

    public void ReplaceOnStructure(Vector3Int StartPositionStructure, ChunkDataObject ChunkDataObject) => EditBlocks(blocks =>
    {



        Vector3Int ChankWorldPosition = chunkData.ChunkPosition;

        int minX = System.Math.Max(0, StartPositionStructure.x - ChankWorldPosition.x);
        int maxX = System.Math.Min(ChunkData.ChunkSize, StartPositionStructure.x + ChunkDataObject.Size_X - ChankWorldPosition.x);

        int minY = System.Math.Max(0, StartPositionStructure.y - ChankWorldPosition.y);
        int maxY = System.Math.Min(ChunkData.ChunkSize, StartPositionStructure.y + ChunkDataObject.Size_Y - ChankWorldPosition.y);

        int minZ = System.Math.Max(0, StartPositionStructure.z - ChankWorldPosition.z);
        int maxZ = System.Math.Min(ChunkData.ChunkSize, StartPositionStructure.z + ChunkDataObject.Size_Z - ChankWorldPosition.z);


        int index_1;
        int index_2;
        int addBlocksCount = 0;
        bool changed = false;
        for (int z = minZ; z < maxZ; z++)
        {
            for (int y = minY; y < maxY; y++)
            {
                for (int x = minX; x < maxX; x++)
                {
                    index_1 = GetIndex(x, y, z);
                    index_2 = (ChankWorldPosition.x + x - StartPositionStructure.x) + (ChankWorldPosition.y + y - StartPositionStructure.y) * ChunkDataObject.Size_X + (ChankWorldPosition.z + z - StartPositionStructure.z) * ChunkDataObject.Size_X * ChunkDataObject.Size_Y;
                    if (ChunkDataObject.Blocks[index_2] != BlockType.Air && blocks[index_1] != BlockType.Bedrock)
                    {
                        if (blocks[index_1] == BlockType.Air) addBlocksCount++;
                        blocks[index_1] = ChunkDataObject.Blocks[index_2];
                        changed = true;
                    }

                }
            }
        }
        chunkData.ActiveBlockCount += addBlocksCount;
        return (addBlocksCount, changed);

    });

    public void AddStructure(Vector3Int StartPositionStructure, ChunkDataObject ChunkDataObject) => EditBlocks(blocks =>
    {



        Vector3Int ChankWorldPosition = chunkData.ChunkPosition;

        int minX = System.Math.Max(0, StartPositionStructure.x - ChankWorldPosition.x);
        int maxX = System.Math.Min(ChunkData.ChunkSize, StartPositionStructure.x + ChunkDataObject.Size_X - ChankWorldPosition.x);

        int minY = System.Math.Max(0, StartPositionStructure.y - ChankWorldPosition.y);
        int maxY = System.Math.Min(ChunkData.ChunkSize, StartPositionStructure.y + ChunkDataObject.Size_Y - ChankWorldPosition.y);

        int minZ = System.Math.Max(0, StartPositionStructure.z - ChankWorldPosition.z);
        int maxZ = System.Math.Min(ChunkData.ChunkSize, StartPositionStructure.z + ChunkDataObject.Size_Z - ChankWorldPosition.z);

        int index_1;
        int index_2;
        int addBlocksCount = 0;

        for (int z = minZ; z < maxZ; z++)
        {
            for (int y = minY; y < maxY; y++)
            {
                for (int x = minX; x < maxX; x++)
                {
                    index_1 = GetIndex(x, y, z);


                    index_2 = (ChankWorldPosition.x + x - StartPositionStructure.x) + (ChankWorldPosition.y + y - StartPositionStructure.y) * ChunkDataObject.Size_X + (ChankWorldPosition.z + z - StartPositionStructure.z) * ChunkDataObject.Size_X * ChunkDataObject.Size_Y;
                    var type = ChunkDataObject.Blocks[index_2];
                    if (blocks[index_1] == BlockType.Air && type != BlockType.Air)
                    {
                        blocks[index_1] = type;
                        addBlocksCount++;
                    }

                }
            }
        }
        chunkData.ActiveBlockCount += addBlocksCount;
        return (addBlocksCount, addBlocksCount > 0);

    });

    [ContextMenu("Test TestIsIsolait()")]

    public void TestIsIsolaitBloks()
    {

        int sum = EditBlocks(blocks =>
        {
            bool[] isolated = TestIsIsolait.TestIsIsolate(chunkData);
            int changed = 0;
            for (int i = 0; i < isolated.Length; i++)
            {
                if (!isolated[i]) continue;
                blocks[i] = BlockType.Snow;
                changed++;
            }
            return (changed, changed > 0);
        });

        if(sum == 0) { return; }

        RenderingMeshAsync();
    }

}
