using UnityEngine;

public struct ChunkMeshData
{
    public Vector3[] Vertices;
    public Vector3[] Normals;
    public int[] Triangles;
    public Vector2[] UVs;
    public Vector4[] UV3s;

    public int ActiveBlockCount;
}
