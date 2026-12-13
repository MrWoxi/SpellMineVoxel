using System;
using UnityEngine;

internal static class PlayerSpawn
{
    internal static Vector3 StartPoint(Vector3 entry, TerrainGenerator terrain)
    {
        // Start at a voxel centre, away from seams between colliders.
        var start = new Vector3(Mathf.Floor(entry.x) + .5f, 0, Mathf.Floor(entry.z) + .5f);
        start.y = terrain.GetSurfaceHeight(start.x, start.z);
        return start;
    }

    internal static void Place(Rigidbody body, Vector3 start, int layer)
    {
        Physics.SyncTransforms();
        if (!TryFindSpawnFloor(start, layer, out var floor))
            throw new InvalidOperationException($"No voxel floor near spawn {start}.");
        var capsule = body.GetComponent<CapsuleCollider>();
        float feetOffset = (capsule.height * .5f - capsule.center.y) * body.transform.lossyScale.y;
        body.transform.position = floor.point + Vector3.up * (feetOffset + .02f);
        body.position = body.transform.position;
        body.linearVelocity = Vector3.zero;
        body.angularVelocity = Vector3.zero;
    }

    private static bool TryFindSpawnFloor(Vector3 start, int layer, out RaycastHit floor)
    {
        floor = default;
        for (int ring = 0; ring <= 4; ring++)
        for (int x = -ring; x <= ring; x++)
        for (int z = -ring; z <= ring; z++)
        {
            if (Mathf.Max(Mathf.Abs(x), Mathf.Abs(z)) != ring) continue;
            var top = start + new Vector3(x, ChunkData.ChunkSize, z);
            var hits = Physics.RaycastAll(top, Vector3.down, 2 * ChunkData.ChunkSize,
                1 << layer, QueryTriggerInteraction.Ignore);
            foreach (var hit in hits)
            {
                if (hit.normal.y < .65f || !hit.collider.GetComponentInParent<ChunkRendererAsync>()) continue;
                if (floor.collider == null || hit.distance < floor.distance) floor = hit;
            }
            if (floor.collider != null) return true;
        }
        return false;
    }
}
