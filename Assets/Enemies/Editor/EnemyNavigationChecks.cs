using System;
using System.Collections.Generic;
using SpellMineVoxel.Enemies;
using SpellMineVoxel.Enemies.Navigation;
using UnityEngine;
using Object = UnityEngine.Object;

public static class EnemyNavigationChecks
{
    private const int TerrainMask = 1;

    public static void Run()
    {
        foreach (float width in new[] { 1f, 2f })
        foreach (int bend in new[] { 3, 4, 5 })
        foreach (int direction in new[] { -1, 1 })
            WithFixture(root => CheckTurn(root, width, bend, direction));

        WithFixture(CheckLowCeiling);
        WithFixture(CheckJump);
        WithFixture(CheckSpawn);
    }

    private static void CheckTurn(Transform root, float width, int bend, int direction)
    {
        foreach (float center in width == 1 ? new[] { 0.5f, 0f } : new[] { 0f })
        {
            var origin = new Vector3(center, 0, center);
            Transform tunnel = new GameObject("Tunnel").transform;
            tunnel.SetParent(root);
            float halfWidth = width * 0.5f;
            void Wall(float x0, float x1, float y0, float y1, float z0, float z1) => Box(tunnel,
                origin + new Vector3(direction * x0, y0, z0), origin + new Vector3(direction * x1, y1, z1));

            Wall(-2, 8, -1, 0, -2, bend + 2);
            Wall(-2, 8, 2, 3, -2, bend + 2);
            Wall(-2, -halfWidth, 0, 2, -2, bend + 2);
            Wall(halfWidth, 8, 0, 2, -2, bend - halfWidth);
            Wall(-2, 8, 0, 2, bend + halfWidth, bend + 2);
            Wall(-2, 8, 0, 2, -2, -1);
            Wall(7, 8, 0, 2, -2, bend + 2);
            Physics.SyncTransforms();

            var world = new PhysicsNavigationWorld(TerrainMask);
            Vector3 goal = origin + new Vector3(direction * 6, 0.06f, bend);
            foreach (Vector3 offset in new[] { Vector3.zero, new Vector3(direction * 0.1f, 0, 0.21f) })
            {
                Vector3 start = origin + offset + Vector3.up * 0.06f;
                PathSearch path = Solve(world, start, goal, 1);
                string scenario = $"tunnel {width}m, bend {bend}m, direction {direction}, center {center}, offset {offset}";
                Require(path.Status == PathStatus.Complete, $"{scenario}: {path.Status}");
                var route = new List<NavigationWaypoint>();
                path.CopyRoute(route);
                Require(route.Count > 1 && (route[0].Position - start).sqrMagnitude < 0.001f, $"{scenario}: missing actual start");
                for (int i = 1; i < route.Count; i++)
                    Require(!route[i].RequiresJump && world.CanTraverse(route[i - 1].Position, route[i].Position),
                        $"{scenario}: blocked walking segment {i}");
            }

            Object.DestroyImmediate(tunnel.gameObject);
        }
    }

    private static void CheckLowCeiling(Transform root)
    {
        Box(root, new Vector3(0, -1, 0), new Vector3(2, 0, 8));
        Box(root, new Vector3(0, 1.65f, 0), new Vector3(2, 2.65f, 8));
        Physics.SyncTransforms();
        var world = new PhysicsNavigationWorld(TerrainMask);
        Require(Solve(world, new Vector3(0.5f, 0, 0.5f), new Vector3(0.5f, 0, 6.5f), 1).Status == PathStatus.Unreachable,
            "Low ceiling must block navigation");
    }

    private static void CheckJump(Transform root)
    {
        Box(root, new Vector3(-5, -1, -3), new Vector3(-0.5f, 0, 3));
        Box(root, new Vector3(0.5f, -1, -3), new Vector3(5, 0, 3));
        Physics.SyncTransforms();
        var world = new PhysicsNavigationWorld(TerrainMask);
        PathSearch path = Solve(world, new Vector3(-2.5f, 0, 0), new Vector3(2.5f, 0, 0), 0.3f);
        var route = new List<NavigationWaypoint>();
        path.CopyRoute(route);
        Require(path.Status == PathStatus.Complete && route.Exists(point => point.RequiresJump), "Route must jump across the gap");
    }

    private static void CheckSpawn(Transform root)
    {
        GameObject floor = Box(root, new Vector3(0, -1, -1), new Vector3(1, 0, 19));
        Box(root, new Vector3(-1, -1, -1), new Vector3(0, 3, 19));
        Box(root, new Vector3(1, -1, -1), new Vector3(2, 3, 19));
        Box(root, new Vector3(0, 2, -1), new Vector3(1, 3, 19));
        Box(root, new Vector3(0, -1, -2), new Vector3(1, 3, -1));
        Box(root, new Vector3(0, -1, 18), new Vector3(1, 3, 19));

        var player = new GameObject("Player target") { layer = 11 };
        player.transform.SetParent(root);
        player.transform.position = new Vector3(0.5f, 0, 0.5f);
        var body = player.AddComponent<CapsuleCollider>();
        body.center = new Vector3(0, 0.9f, 0);
        body.height = 1.8f;
        body.radius = 0.35f;
        var target = player.AddComponent<PlayerCombatTarget>();
        var planner = new EnemySpawnPlanner(new PhysicsNavigationWorld(TerrainMask), TerrainMask);
        Physics.SyncTransforms();
        Require(planner.TryFind(target, 9, 16, out Vector3 feet), "One-voxel corridor must offer a spawn point");
        float distance = Vector3.Distance(feet, target.Feet);
        Require(distance >= 9 && distance <= 16, $"Spawn distance out of range: {distance}");

        var view = new GameObject("Spawn test camera");
        view.transform.SetParent(player.transform);
        view.transform.localPosition = Vector3.up;
        var camera = view.AddComponent<Camera>();
        camera.aspect = 16f / 9f;
        Require(!planner.TryFind(target, 9, 16, camera, out _),
            "The corridor is fully visible when the player looks down it");
        view.transform.localRotation = Quaternion.Euler(0, 180, 0);
        Require(planner.TryFind(target, 9, 16, camera, out _),
            "Turning away must open the same corridor to offscreen spawns");

        GameObject wall = Box(root, new Vector3(0, 0, 5), new Vector3(1, 2, 6));
        Physics.SyncTransforms();
        Require(!planner.TryFind(target, 9, 16, out _), "Spawn point must be visible from the player");
        var world = new PhysicsNavigationWorld(TerrainMask);
        var path = Solve(world, target.Feet, feet, 1);
        var route = new List<NavigationWaypoint>();
        Require(path.Status == PathStatus.Unreachable && path.TryCopyPartialRoute(route) &&
            route.Count > 1 && route[^1].Position.z > 3 && route[^1].Position.z < 5,
            "A sealed corridor must offer a safe approach to the wall");
        path.CopyRoute(route);
        Require(route.Count == 0, "A partial route must not be reported as complete");
        Object.DestroyImmediate(wall);
        Physics.SyncTransforms();
        path.Reset(target.Feet, feet, 1);
        for (int i = 0; i < 1000 && path.Status == PathStatus.Searching; i++) path.Step();
        Require(path.Status == PathStatus.Complete && !path.TryCopyPartialRoute(route),
            "Reopened tunnel must yield a complete path instead of the previous partial path");

        GameObject occupant = Box(root, new Vector3(0, 0, 9), new Vector3(1, 1.8f, 17));
        occupant.layer = 12;
        Physics.SyncTransforms();
        Require(!planner.TryFind(target, 9, 16, out _), "Spawn capsule must avoid enemies");
        Object.DestroyImmediate(occupant);

        floor.SetActive(false);
        Physics.SyncTransforms();
        Require(!planner.TryFind(target, 9, 16, out _), "Spawn point needs floor support");
    }

    private static PathSearch Solve(PhysicsNavigationWorld world, Vector3 start, Vector3 goal, float goalRadius)
    {
        var path = new PathSearch(world, start, goal, goalRadius, 1.6f, 3.5f, 3.5f);
        for (int i = 0; i < 1000 && path.Status == PathStatus.Searching; i++) path.Step();
        return path;
    }

    private static void WithFixture(Action<Transform> check)
    {
        var root = new GameObject("Enemy navigation fixture");
        try { check(root.transform); }
        finally { Object.DestroyImmediate(root); }
    }

    private static GameObject Box(Transform root, Vector3 a, Vector3 b)
    {
        var box = new GameObject("Fixture collider");
        box.transform.SetParent(root);
        box.transform.position = (a + b) * 0.5f;
        Vector3 size = b - a;
        box.AddComponent<BoxCollider>().size = new Vector3(Mathf.Abs(size.x), Mathf.Abs(size.y), Mathf.Abs(size.z));
        return box;
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
