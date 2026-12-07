using System;
using System.Collections;
using System.Drawing;
using UnityEngine;

public static class IntersectionFigure
{

    public static bool IsIntersectionShereAndBlock(Vector3Int worldBlockPosition, Vector3 worldHitPoint, float worldRadius)
    {
        float sqrRadius = worldRadius * worldRadius;

        float dx = worldBlockPosition.x - worldHitPoint.x;
        float dy = worldBlockPosition.y - worldHitPoint.y;
        float dz = worldBlockPosition.z - worldHitPoint.z;

        if (dx * dx + dy * dy + dz * dz <= sqrRadius)
        {
            return true;
        }
        return false;
    }

    public static bool[] IsIntersectionShereAndBlocksOnChank(Vector3Int ChunkPosition, Vector3 worldHitPoint, float worldRadius)
    {
        bool[] IsIntersection = new bool[ChunkData.CountBloks];
        int index = -1;
        Vector3 centerBlock = new Vector3(0.5f, 0.5f, 0.5f);
        Vector3 worldBlockPosition;
        for (int z = 0; z < ChunkData.ChunkSize; z++)
        {
            for (int y = 0; y < ChunkData.ChunkSize; y++)
            {
                for (int x = 0; x < ChunkData.ChunkSize; x++)
                {
                    index++;
                    worldBlockPosition = new Vector3(x, y, z) + centerBlock + ChunkPosition;
                    float sqrRadius = worldRadius * worldRadius;

                    float dx = worldBlockPosition.x - worldHitPoint.x;
                    float dy = worldBlockPosition.y - worldHitPoint.y;
                    float dz = worldBlockPosition.z - worldHitPoint.z;

                    if (dx * dx + dy * dy + dz * dz <= sqrRadius)
                    {
                        IsIntersection[index] = false;
                        continue;
                    }
                    IsIntersection[index] = false;
                }
            }
        }
        return IsIntersection;
    }

    public static bool[] IsIntersectionShereAndBlocksOnStructure(int Size_X, int Size_Y, int Size_Z, Vector3 worldHitPoint, float worldRadius)
    {
        bool[] IsIntersection = new bool[Size_X * Size_Y * Size_Z];
        int index = -1;
        Vector3 centerBlock = new Vector3(0.5f, 0.5f, 0.5f);
        Vector3 worldBlockPosition;
        for (int z = 0; z < Size_Z; z++)
        {
            for (int y = 0; y < Size_Y; y++)
            {
                for (int x = 0; x < Size_X; x++)
                {
                    index++;
                    worldBlockPosition = new Vector3(x, y, z) + centerBlock;
                    float sqrRadius = worldRadius * worldRadius;

                    float dx = worldBlockPosition.x - worldHitPoint.x;
                    float dy = worldBlockPosition.y - worldHitPoint.y;
                    float dz = worldBlockPosition.z - worldHitPoint.z;

                    if (dx * dx + dy * dy + dz * dz <= sqrRadius)
                    {
                        IsIntersection[index] = false;
                        continue;
                    }
                    IsIntersection[index] = false;
                }
            }
        }
        return IsIntersection;
    }

    public static bool IsIntersectionShereAndChunk(Vector3Int worldChunkPosition, Vector3 worldHitPoint, float worldRadius)
    {

        float sqrRadius = worldRadius * worldRadius;
        Vector3 centerWorld = worldChunkPosition * ChunkData.ChunkSize + worldChunkPosition * ChunkData.ChunkSize / 2;

        float h = ChunkData.ChunkSize / 2;

        float dx = worldHitPoint.x - centerWorld.x;
        float dy = worldHitPoint.y - centerWorld.y;
        float dz = worldHitPoint.z - centerWorld.z;

        float ax = Mathf.Abs(dx);
        float ay = Mathf.Abs(dy);
        float az = Mathf.Abs(dz);

        float nx = Mathf.Max(0, ax - h);
        float ny = Mathf.Max(0, ay - h);
        float nz = Mathf.Max(0, az - h);
        float minDist2 = nx * nx + ny * ny + nz * nz;

        float fx = ax + h;
        float fy = ay + h;
        float fz = az + h;
        float maxDist2 = fx * fx + fy * fy + fz * fz;

        if (minDist2 > sqrRadius)
        {
            return false;
        }
        return true;
    }

    public static bool IsIntersectionRayAndBlock(Vector3Int worldBlockPosition, Vector3 worldStartRayPoint, Vector3 worldEndRayPoint, float radius = 0)
    {
        Vector3 center = worldBlockPosition + new Vector3(0.5f, 0.5f, 0.5f);
        Vector3 min = Vector3.Min(worldStartRayPoint, worldEndRayPoint) - Vector3.one * radius;
        Vector3 max = Vector3.Max(worldStartRayPoint, worldEndRayPoint) + Vector3.one * radius;

        if (center.x < min.x || center.x > max.x ||
            center.y < min.y || center.y > max.y ||
            center.z < min.z || center.z > max.z)
            return false;


        Vector3 p = center - worldStartRayPoint;
        Vector3 d = worldEndRayPoint - worldStartRayPoint;

        Vector3 cross = Vector3.Cross(p, d.normalized);

        float threshold = 0.5f + radius;
        if (cross.sqrMagnitude > threshold * threshold)
            return false;


        return true;
    }

    public static bool[] IsIntersectionRayAndAllBlocksOnChunk(Vector3Int ChunkPosition , Vector3 worldStartRayPoint, Vector3 worldEndRayPoint, float radius = 0)
    {
        bool[] IsIntersection = new bool[ChunkData.CountBloks];
        Vector3 centerBlock = new Vector3(0.5f, 0.5f, 0.5f);

        Vector3 min = Vector3.Min(worldStartRayPoint, worldEndRayPoint) - Vector3.one * radius;
        Vector3 max = Vector3.Max(worldStartRayPoint, worldEndRayPoint) + Vector3.one * radius;
        Vector3 d = (worldEndRayPoint - worldStartRayPoint).normalized;
        float threshold = (0.5f + radius)* (0.5f + radius);

        int index = -1;
        Vector3 center;

        for (int z = 0; z < ChunkData.ChunkSize; z++)
        {
            for (int y = 0; y < ChunkData.ChunkSize; y++)
            {
                for (int x = 0; x < ChunkData.ChunkSize; x++)
                {
                    index++;
                    center = new Vector3(x, y, z) + centerBlock + ChunkPosition;


                    if (center.x < min.x || center.x > max.x ||
                        center.y < min.y || center.y > max.y ||
                        center.z < min.z || center.z > max.z)
                    {
                        IsIntersection[index] = false;
                        continue;
                    }

                    Vector3 p = center - worldStartRayPoint;
                    Vector3 cross = Vector3.Cross(p, d);

                    if (cross.sqrMagnitude > threshold)
                    {
                        IsIntersection[index] = false;
                        continue;
                    }
                    IsIntersection[index] = true;
                }
            }
        }
        return IsIntersection;


    }
    public static bool[] IsIntersectionRayAndAllBlocksOnStructure(int Size_X, int Size_Y, int Size_Z, Vector3 worldStartRayPoint, Vector3 worldEndRayPoint, float radius = 0)
    {
        bool[] IsIntersection = new bool[Size_X * Size_Y * Size_Z];
        Vector3 centerBlock = new Vector3(0.5f, 0.5f, 0.5f);
        Vector3 min = Vector3.Min(worldStartRayPoint, worldEndRayPoint) - Vector3.one * radius;
        Vector3 max = Vector3.Max(worldStartRayPoint, worldEndRayPoint) + Vector3.one * radius;
        Vector3 d = (worldEndRayPoint - worldStartRayPoint).normalized;
        float threshold = (0.5f + radius) * (0.5f + radius);

        int index = -1;
        Vector3 center;
        for (int z = 0; z < Size_Z; z++)
        {
            for (int y = 0; y < Size_Y; y++)
            {
                for (int x = 0; x < Size_X; x++)
                {
                    index++;
                    center = new Vector3(x, y, z) + centerBlock;

                    if (center.x < min.x || center.x > max.x ||
                        center.y < min.y || center.y > max.y ||
                        center.z < min.z || center.z > max.z)
                    {
                        IsIntersection[index] = false;
                        continue;
                    }

                    Vector3 p = center - worldStartRayPoint;
                    Vector3 cross = Vector3.Cross(p, d);

                    if (cross.sqrMagnitude > threshold)
                    {
                        IsIntersection[index] = false;
                        continue;
                    }
                    IsIntersection[index] = true;
                }
            }
        }
        return IsIntersection;


    }
    public static bool IsIntersectionRayAndChunk(Vector3Int worldChunkPosition, Vector3 worldStartRayPoint, Vector3 worldEndRayPoint, float radius = 0)
    {
        Vector3 center = worldChunkPosition + ChunkData.ChunkSizeVector / 2;
        Vector3 min = Vector3.Min(worldStartRayPoint, worldEndRayPoint) - Vector3.one * radius;
        Vector3 max = Vector3.Max(worldStartRayPoint, worldEndRayPoint) + Vector3.one * radius;

        if (center.x < min.x || center.x > max.x ||
            center.y < min.y || center.y > max.y ||
            center.z < min.z || center.z > max.z)
            return false;


        Vector3 p = center - worldStartRayPoint;
        Vector3 d = worldEndRayPoint - worldStartRayPoint;

        Vector3 cross = Vector3.Cross(p, d.normalized);

        float threshold = ChunkData.ChunkSize + radius;
        if (cross.sqrMagnitude > threshold * threshold)
            return false;


        return true;
    }
}
