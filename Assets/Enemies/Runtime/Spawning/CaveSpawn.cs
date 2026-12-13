using SpellMineVoxel.Enemies.Navigation;
using UnityEngine;

public static class CaveSpawn
{
    private static readonly PhysicsNavigationWorld World = new PhysicsNavigationWorld(1);

    public static int Floor(Vector3 position) =>
        TerrainGenerator.Main != null ? TerrainGenerator.Main.CaveFloor(position) : 0;

    public static bool TryPoint(Vector3 center, float min, float max, out Vector3 point)
    {
        point = default;
        if (!(min >= 0 && max >= min) || float.IsInfinity(max)) return false;
        int floor = Floor(center);
        float offset = Random.value * Mathf.PI * 2;
        const int probes = 24;
        for (int i = 0; i < probes; ++i)
        {
            float angle = offset + i * (2 * Mathf.PI / probes);
            Vector3 sample = center + new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * Random.Range(min, max);
            sample.x = Mathf.Floor(sample.x) + 0.5f;
            sample.z = Mathf.Floor(sample.z) + 0.5f;
            if (!World.TryGround(sample, 5, 5, out var feet)) continue;
            float distance = Vector3.Distance(feet, center);
            if (distance < min || distance > max || Floor(feet) != floor) continue;
            if (Physics.CheckCapsule(feet + Vector3.up * PhysicsNavigationWorld.Radius,
                feet + Vector3.up * (PhysicsNavigationWorld.Height - PhysicsNavigationWorld.Radius),
                PhysicsNavigationWorld.Radius, Physics.AllLayers, QueryTriggerInteraction.Ignore)) continue;
            point = feet;
            return true;
        }
        return false;
    }
}
