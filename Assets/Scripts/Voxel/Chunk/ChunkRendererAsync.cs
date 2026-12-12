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
    private static readonly SemaphoreSlim _semaphore = new SemaphoreSlim(Environment.ProcessorCount);
    private readonly SemaphoreSlim chunkOperations = new SemaphoreSlim(1);

    [NonSerialized]
    public ChunkData chunkData = new ChunkData();

    ChunkData[,,] neighborChunkDatas = new ChunkData[3, 3, 3];

    Mesh chunkMesh;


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
        chunkMesh = new Mesh();
        meshFilter = GetComponent<MeshFilter>();
        meshRenderer = GetComponent<MeshRenderer>();
        meshCollider = GetComponent<MeshCollider>();
        parentChunks = GetComponentInParent<ChunkManager>();
    }
    private void Start()
    {
        CacheNeighborChunks();
        CountActiveBlocks();
    }
    private static readonly Vector3Int[] Directions = {
    new Vector3Int( 1, 0, 0), new Vector3Int(-1, 0, 0),
    new Vector3Int( 0, 1, 0), new Vector3Int( 0,-1, 0),
    new Vector3Int( 0, 0, 1), new Vector3Int( 0, 0,-1)
};
    private void CacheNeighborChunks()
    {
        Vector3Int center = new Vector3Int(1, 1, 1);
        foreach (Vector3Int position in Directions)
        {
            Vector3Int neighborOffset = center + position;
            Vector3Int worldChunkPosition = chunkData.ChunkPosition + position * ChunkData.ChunkSize;

            if (parentChunks.ChunksData.TryGetValue(worldChunkPosition, out ChunkData neighborChunkData))
            {
                neighborChunkDatas[neighborOffset.x, neighborOffset.y, neighborOffset.z] = neighborChunkData;
            }
            else
            {
                neighborChunkDatas[neighborOffset.x, neighborOffset.y, neighborOffset.z] = null;
            }
        }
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

    

    public async Task RenderingMeshAsync()
    {
        await chunkOperations.WaitAsync();
        await _semaphore.WaitAsync();
        try
        {
            if (this == null) return;
            CacheNeighborChunks();
            ChunkMeshData data = await Task.Run(() => GenerateMeshData());
            if (this != null) ApplyMeshData(data);
        }
        finally
        {
            _semaphore.Release();
            chunkOperations.Release();
        }

    }
    private ChunkMeshData GenerateMeshData()
    {

        List<Vector4> uv3s = new List<Vector4>();
        var verts = new List<Vector3>();
        var tris = new List<int>();
        var uvs = new List<Vector2>();
        int activeBlocks = 0;

        if (chunkData.ActiveBlockCount == 0)
        {
            return new ChunkMeshData();
        }
        int index = -1;
        for (int z = 0; z < ChunkData.ChunkSize; z++)
        {
            for (int y = 0; y < ChunkData.ChunkSize; y++)
            {
                for (int x = 0; x < ChunkData.ChunkSize; x++)
                {
                    index++;
                    if (chunkData.Blocks[index] == BlockType.Air) { continue; }

                    Vector3Int position = new Vector3Int(x, y, z);
                    if (GetBlocksAtPosition(position + Right) == BlockType.Air) GenerateSideX_Right(position, verts, tris, uvs, uv3s, chunkData.Blocks[index]);
                    if (GetBlocksAtPosition(position + Left) == BlockType.Air) GenerateSideX_Left(position, verts, tris, uvs, uv3s, chunkData.Blocks[index]);
                    if (GetBlocksAtPosition(position + Up) == BlockType.Air) GenerateSideY_Up(position, verts, tris, uvs, uv3s, chunkData.Blocks[index]);
                    if (GetBlocksAtPosition(position + Down) == BlockType.Air) GenerateSideY_Down(position, verts, tris, uvs, uv3s, chunkData.Blocks[index]);
                    if (GetBlocksAtPosition(position + Forward) == BlockType.Air) GenerateSideZ_Forward(position, verts, tris, uvs, uv3s, chunkData.Blocks[index]);
                    if (GetBlocksAtPosition(position + Back) == BlockType.Air) GenerateSideZ_Back(position, verts, tris, uvs, uv3s, chunkData.Blocks[index]);

                    activeBlocks++;

                }
            }
        }
        ChunkMeshData chunkMeshData = new ChunkMeshData();
        chunkMeshData.Vertices = verts.ToArray();
        chunkMeshData.Triangles = tris.ToArray();
        chunkMeshData.UVs = uvs.ToArray();
        chunkMeshData.ActiveBlockCount = activeBlocks;
        chunkMeshData.UV3s = uv3s.ToArray();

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

        if (data.ActiveBlockCount <= 0 || data.Triangles.Length <= 0)
        {
            DisableChunk();
            return;
        }

        meshRenderer.enabled = true;
        meshCollider.enabled = true;

        chunkMesh.Clear();
        chunkMesh.indexFormat = data.Vertices.Length > ushort.MaxValue
            ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
        chunkMesh.vertices = data.Vertices;
        chunkMesh.triangles = data.Triangles;
        chunkMesh.uv = data.UVs;
        chunkMesh.SetUVs(2, data.UV3s);
        chunkMesh.RecalculateNormals();
        chunkMesh.bounds = new Bounds(
            ChunkData.ChunkSizeVector / 2,
            ChunkData.ChunkSizeVector);
        meshCollider.sharedMesh = chunkMesh;
        meshFilter.mesh = chunkMesh;

    }



    private BlockType GetBlocksAtPosition(Vector3Int BlocksPosition)
    {
        int index = GetIndex(BlocksPosition);

        if (BlocksPosition.x >= 0 && BlocksPosition.x < ChunkData.ChunkSize &&
           BlocksPosition.y >= 0 && BlocksPosition.y < ChunkData.ChunkSize &&
           BlocksPosition.z >= 0 && BlocksPosition.z < ChunkData.ChunkSize)
        {

            return chunkData.Blocks[index];
        }
        else
        {
            Vector3Int neighborOffset = new Vector3Int(1, 1, 1);
            if (BlocksPosition.x < 0)
            {
                neighborOffset.x--;
                BlocksPosition.x += ChunkData.ChunkSize;
            }
            else if (BlocksPosition.x >= ChunkData.ChunkSize)
            {
                neighborOffset.x++;
                BlocksPosition.x -= ChunkData.ChunkSize;
            }
            else if (BlocksPosition.y < 0)
            {
                neighborOffset.y--;
                BlocksPosition.y += ChunkData.ChunkSize;
            }
            else if (BlocksPosition.y >= ChunkData.ChunkSize)
            {
                neighborOffset.y++;
                BlocksPosition.y -= ChunkData.ChunkSize;
            }
            else if (BlocksPosition.z < 0)
            {
                neighborOffset.z--;
                BlocksPosition.z += ChunkData.ChunkSize;

            }
            else if (BlocksPosition.z >= ChunkData.ChunkSize)
            {
                neighborOffset.z++;
                BlocksPosition.z -= ChunkData.ChunkSize;
            }
            var neighbor = neighborChunkDatas[neighborOffset.x, neighborOffset.y, neighborOffset.z];
            int neighborIndex = GetIndex(BlocksPosition);

            if (neighbor != null)
            {
                return neighbor.Blocks[neighborIndex];
            }
         

            return BlockType.Grass;
        }
    }


    private void GenerateSideZ_Back(Vector3Int BlocksPosition, List<Vector3> verts, List<int> tris, List<Vector2> uvs, List<Vector4> uv3s, BlockType blockType)
    {
        float index = (float)blockType;  Vector4 color = BlockTypeExtensions.GetColor(blockType);
        uv3s.Add(color);
        uv3s.Add(color);
        uv3s.Add(color);
        uv3s.Add(color);

        verts.Add((new Vector3(0, 0, 0) + BlocksPosition));
        verts.Add((new Vector3(0, 1, 0) + BlocksPosition));
        verts.Add((new Vector3(1, 0, 0) + BlocksPosition));
        verts.Add((new Vector3(1, 1, 0) + BlocksPosition));

        AddQuadTriangles(verts, tris, uvs);
    }
    private void GenerateSideZ_Forward(Vector3Int BlocksPosition, List<Vector3> verts, List<int> tris, List<Vector2> uvs, List<Vector4> uv3s, BlockType blockType)
    {
        float index = (float)blockType; Vector4 color = BlockTypeExtensions.GetColor(blockType);
        uv3s.Add(color);
        uv3s.Add(color);
        uv3s.Add(color);
        uv3s.Add(color);

        verts.Add((new Vector3(0, 0, 1) + BlocksPosition) );
        verts.Add((new Vector3(1, 0, 1) + BlocksPosition) );
        verts.Add((new Vector3(0, 1, 1) + BlocksPosition) );
        verts.Add((new Vector3(1, 1, 1) + BlocksPosition) );
        AddQuadTriangles(verts, tris, uvs);
    }

    private void GenerateSideX_Left(Vector3Int BlocksPosition, List<Vector3> verts, List<int> tris, List<Vector2> uvs, List<Vector4> uv3s, BlockType blockType)
    {
        float index = (float)blockType; Vector4 color = BlockTypeExtensions.GetColor(blockType);
        uv3s.Add(color);
        uv3s.Add(color);
        uv3s.Add(color);
        uv3s.Add(color);
        verts.Add((new Vector3(0, 0, 0) + BlocksPosition) );
        verts.Add((new Vector3(0, 0, 1) + BlocksPosition) );
        verts.Add((new Vector3(0, 1, 0) + BlocksPosition) );
        verts.Add((new Vector3(0, 1, 1) + BlocksPosition) );

        AddQuadTriangles(verts, tris, uvs);
    }
    private void GenerateSideX_Right(Vector3Int BlocksPosition, List<Vector3> verts, List<int> tris, List<Vector2> uvs, List<Vector4> uv3s, BlockType blockType)
    {
        float index = (float)blockType; Vector4 color = BlockTypeExtensions.GetColor(blockType);
        uv3s.Add(color);
        uv3s.Add(color);
        uv3s.Add(color);
        uv3s.Add(color);
        verts.Add((new Vector3(1, 0, 0) + BlocksPosition) );
        verts.Add((new Vector3(1, 1, 0) + BlocksPosition) );
        verts.Add((new Vector3(1, 0, 1) + BlocksPosition) );
        verts.Add((new Vector3(1, 1, 1) + BlocksPosition) );

        AddQuadTriangles(verts, tris, uvs);
    }

    private void GenerateSideY_Down(Vector3Int BlocksPosition, List<Vector3> verts, List<int> tris, List<Vector2> uvs, List<Vector4> uv3s, BlockType blockType)
    {
        float index = (float)blockType; Vector4 color = BlockTypeExtensions.GetColor(blockType);
        uv3s.Add(color);
        uv3s.Add(color);
        uv3s.Add(color);
        uv3s.Add(color);
        verts.Add((new Vector3(0, 0, 0) + BlocksPosition) );
        verts.Add((new Vector3(1, 0, 0) + BlocksPosition) );
        verts.Add((new Vector3(0, 0, 1) + BlocksPosition) );
        verts.Add((new Vector3(1, 0, 1) + BlocksPosition) );

        AddQuadTriangles(verts, tris, uvs);
    }
    private void GenerateSideY_Up(Vector3Int BlocksPosition, List<Vector3> verts, List<int> tris, List<Vector2> uvs, List<Vector4> uv3s, BlockType blockType)
    {
        float index = (float)blockType; Vector4 color = BlockTypeExtensions.GetColor(blockType);
        uv3s.Add(color);
        uv3s.Add(color);
        uv3s.Add(color);
        uv3s.Add(color);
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
    public async Task<(Vector3[] positions, Vector4[] colors, int deleted, Dictionary<BlockType, int> blockCounts)>
        DeleteBlocksAsync(Vector3 worldHitPoint, float worldRadius)
    {
        Vector3 localPoint = transform.InverseTransformPoint(worldHitPoint);
        await chunkOperations.WaitAsync();
        await _semaphore.WaitAsync();
        try
        {
            if (chunkData.ActiveBlockCount == 0)
                return (Array.Empty<Vector3>(), Array.Empty<Vector4>(), 0, null);

            return await Task.Run<(Vector3[], Vector4[], int, Dictionary<BlockType, int>)>(() =>
            {
                Vector3Int centerBlocksIndex = Vector3Int.FloorToInt(localPoint);
                int radius = Mathf.CeilToInt(worldRadius);

                int minX = System.Math.Max(0, centerBlocksIndex.x - radius);
                int maxX = System.Math.Min(ChunkData.ChunkSize - 1, centerBlocksIndex.x + radius);

                int minY = System.Math.Max(0, centerBlocksIndex.y - radius);
                int maxY = System.Math.Min(ChunkData.ChunkSize - 1, centerBlocksIndex.y + radius);

                int minZ = System.Math.Max(0, centerBlocksIndex.z - radius);
                int maxZ = System.Math.Min(ChunkData.ChunkSize - 1, centerBlocksIndex.z + radius);

                int deleted = 0;
                int index;
                int SizeResult = (maxX - minX + 1) * (maxY - minY + 1) * (maxZ - minZ + 1);
                var positions = new Vector3[SizeResult];
                var colors = new Vector4[SizeResult];
                Dictionary<BlockType, int> blockCounts = null;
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

                            if (IntersectionFigure.IsIntersectionShereAndBlock(new Vector3Int(x, y, z) + chunkData.ChunkPosition, worldHitPoint, worldRadius))
                            {
                                index = GetIndex(x, y, z);

                                BlockType type = chunkData.Blocks[index];
                                if (type != BlockType.Air && type != BlockType.Bedrock)
                                {

                                    positions[deleted] = new Vector3(x, y, z) + chunkData.ChunkPosition + new Vector3(0.5f, 0.5f, 0.5f);
                                    colors[deleted] = type.GetColor() / 255f;
                                    chunkData.Blocks[index] = BlockType.Air;

                                    deleted++;
                                    if (type != BlockType.Error)
                                    {
                                        blockCounts ??= new Dictionary<BlockType, int>();
                                        blockCounts.TryGetValue(type, out int count);
                                        blockCounts[type] = count + 1;
                                    }
                                }

                            }

                        }
                    }
                }
                chunkData.ActiveBlockCount -= deleted;
                return (positions, colors, deleted, blockCounts);
            });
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
            if (chunkData.ActiveBlockCount == ChunkData.CountBloks) return;

            await Task.Run(() =>{
                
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

                                if (chunkData.Blocks[index] == BlockType.Air)
                                {
                                    chunkData.Blocks[index] = BlockType.Stone;
                                    addBlocksCount += 1;
                                }

                            }

                        }
                    }
                }
                chunkData.ActiveBlockCount += addBlocksCount;
            });
            return;
        }
        finally
        {
            _semaphore.Release();
            chunkOperations.Release();
        }
    }

    public void SpawnOre(Vector3Int StartPositionStructure, OreData oreData)
    {
        Vector3Int ChankWorldPosition = chunkData.ChunkPosition;

        int minX = System.Math.Max(0, StartPositionStructure.x - ChankWorldPosition.x);
        int maxX = System.Math.Min(ChunkData.ChunkSize, StartPositionStructure.x + oreData.Size_X - ChankWorldPosition.x);

        int minY = System.Math.Max(0, StartPositionStructure.y - ChankWorldPosition.y);
        int maxY = System.Math.Min(ChunkData.ChunkSize, StartPositionStructure.y + oreData.Size_Y - ChankWorldPosition.y);

        int minZ = System.Math.Max(0, StartPositionStructure.z - ChankWorldPosition.z);
        int maxZ = System.Math.Min(ChunkData.ChunkSize, StartPositionStructure.z + oreData.Size_Z - ChankWorldPosition.z);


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
                    if (oreData.Blocks[index_2] != BlockType.Air && chunkData.Blocks[index_1] == BlockType.Stone)
                    {
                        chunkData.Blocks[index_1] = oreData.Blocks[index_2];
                    }

                }
            }
        }
    }
    public void ReplaceOnStructure(Vector3Int StartPositionStructure, ChunkDataObject ChunkDataObject)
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
                    if (ChunkDataObject.Blocks[index_2] != BlockType.Air && chunkData.Blocks[index_1] != BlockType.Bedrock)
                    {
                        chunkData.Blocks[index_1] = ChunkDataObject.Blocks[index_2];


                        if(chunkData.Blocks[index_1] == BlockType.Air)
                        {
                            addBlocksCount++;
                        }
                    }

                }
            }
        }
        chunkData.ActiveBlockCount += addBlocksCount;

    }

    public void AddStructure(Vector3Int StartPositionStructure, ChunkDataObject ChunkDataObject)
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
                    if (chunkData.Blocks[index_1] == BlockType.Air)
                    {
                        chunkData.Blocks[index_1] = ChunkDataObject.Blocks[index_2];
                        addBlocksCount++;
                    }

                }
            }
        }
        chunkData.ActiveBlockCount += addBlocksCount;

    }

    [ContextMenu("Test TestIsIsolait()")]

    public void TestIsIsolaitBloks()
    {

        bool[] IsIsolit = TestIsIsolait.TestIsIsolate(chunkData);
        int sum = 0;
        for (int i = 0; i < IsIsolit.Length; i++) 
        {
            if (IsIsolit[i])
            {
                chunkData.Blocks[i] = BlockType.Snow;
                sum++;
            }
        }

        if(sum == 0) { return; }

        RenderingMeshAsync();
    }

}
