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
}
