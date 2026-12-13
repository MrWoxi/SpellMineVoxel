using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using static VoxelIndex;
using static BlockTypeExtensions;
[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer), typeof(MeshCollider))]
public class ChunkRendererAsync : MonoBehaviour
{
    [NonSerialized]
    public ChunkData chunkData = new ChunkData();

    Mesh chunkMesh;
    private Task renderTask = Task.CompletedTask;
    private BlockType[] renderedBlocks;
    private BlockType[][] renderedNeighbors;


    private MeshFilter meshFilter;
    private MeshRenderer meshRenderer;
    private MeshCollider meshCollider;
    private IChunkLookup parentChunks;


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
        parentChunks = GetComponentInParent<IChunkLookup>();
        DisableChunk();
    }

    private void OnDestroy()
    {
        if (chunkMesh != null) Destroy(chunkMesh);
    }

    private BlockType[] GetNeighborBlocks(Vector3Int direction)
    {
        var origin = chunkData.ChunkPosition + direction * ChunkData.ChunkSize;
        return parentChunks?.GetBlocks(origin);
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
            await ChunkWork.Workers.WaitAsync();
            try
            {
                if (this == null) return;
                var (blocks, activeBlocks) = chunkData.Snapshot();
                var directions = ChunkData.NeighborDirections;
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
                    while (!ChunkWork.TryStartMainThreadWork())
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
                ChunkWork.Workers.Release();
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
        if (activeBlocks == ChunkData.BlockCount)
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
}
