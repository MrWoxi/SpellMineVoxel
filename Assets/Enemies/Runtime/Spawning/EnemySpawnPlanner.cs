using SpellMineVoxel.Enemies.Navigation;
using UnityEngine;

namespace SpellMineVoxel.Enemies
{
    public sealed class EnemySpawnPlanner
    {
        private const int AngledSamples = 16;
        private const int CardinalSteps = 12;
        private const float MaxHeightDifference = 5.1f;
        private const float FirstProbeHeight = 1.4f;
        private const int VerificationSteps = 28;
        private const double VerificationSeconds = 0.001;
        private static readonly Vector3[] CardinalDirections =
            { Vector3.right, Vector3.forward, Vector3.left, Vector3.back };

        private readonly PhysicsNavigationWorld world;
        private readonly int worldMask;
        private readonly EnemyPlayerView cameraView = new EnemyPlayerView();
        private PathSearch verification;

        private struct SearchArea
        {
            public Vector3 PlayerFeet, PlayerCenter, OccludedFeet;
            public float MinimumSquared, MaximumSquared, OccludedDistanceSquared;
            public int Occupants, Floor;
            public EnemyPlayerView View;
        }

        public EnemySpawnPlanner(PhysicsNavigationWorld world, int worldMask)
        {
            this.world = world;
            this.worldMask = worldMask;
        }

        // Raycast from inside the rock below the current hall to skip its floor.
        // A second pass starts near the player for ramps crossing the depth boundary.
        public bool TryFindGuard(Vector3 center, int floor, float min, float max,
            System.Predicate<Vector3> allowed, out Vector3 feet)
        {
            feet = default;
            int current = CaveSpawn.Floor(center);
            if (floor < 1 || floor < current || floor > current + 1 || !(max > min && min >= 0)) return false;
            bool lower = floor > current;
            const int samples = 48;
            float offset = Random.value * Mathf.PI * 2;
            for (int i = 0; i < samples; i++)
            {
                float angle = offset + i * 2.399963f; // golden angle
                float radius = lower && i == 0 ? 0 : Random.Range(lower ? 0 : min, max);
                Vector3 sample = VoxelCenter(center + new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * radius);
                float remaining = max * max - (sample - center).sqrMagnitude;
                if (remaining <= 0) continue;
                float depth = Mathf.Sqrt(remaining);
                float start = lower ? -Mathf.Min(12, depth * 0.5f) : Mathf.Min(24, depth);
                for (int pass = 0; pass < 2; pass++, start = 2)
                {
                    if (!world.TryGround(sample + Vector3.up * start, 0, start + depth, out var point) ||
                        (point - center).sqrMagnitude < min * min || (point - center).sqrMagnitude > max * max ||
                        CaveSpawn.Floor(point) != floor ||
                        Physics.CheckCapsule(point + Vector3.up * PhysicsNavigationWorld.Radius,
                            point + Vector3.up * (PhysicsNavigationWorld.Height - PhysicsNavigationWorld.Radius),
                            PhysicsNavigationWorld.Radius, Physics.AllLayers, QueryTriggerInteraction.Ignore) ||
                        (allowed != null && !allowed(point))) continue;
                    feet = point;
                    return true;
                }
            }
            return false;
        }

        public bool TryFind(PlayerCombatTarget target, float minRadius, float maxRadius, out Vector3 feet) =>
            TryFind(target, minRadius, maxRadius, null, null, out feet);

        public bool TryFind(PlayerCombatTarget target, float minRadius, float maxRadius, Camera camera, out Vector3 feet)
        {
            cameraView.Capture(camera);
            return TryFind(target, minRadius, maxRadius, cameraView, null, out feet);
        }

        internal bool TryFind(PlayerCombatTarget target, float minRadius, float maxRadius,
            EnemyPlayerView view, EnemyDefinition definition, out Vector3 feet)
        {
            feet = default;
            if (target == null || !target.CanBeAttacked || minRadius < 0 || !(maxRadius >= minRadius) ||
                float.IsInfinity(maxRadius)) return false;

            var area = new SearchArea
            {
                PlayerFeet = target.Feet,
                Floor = CaveSpawn.Floor(target.Feet),
                PlayerCenter = target.AimPoint,
                MinimumSquared = minRadius * minRadius,
                MaximumSquared = maxRadius * maxRadius,
                Occupants = (1 << CombatLayers.Enemy) | (1 << target.gameObject.layer),
                View = view,
                OccludedDistanceSquared = float.PositiveInfinity
            };
            float minHorizontal = Mathf.Sqrt(Mathf.Max(0, area.MinimumSquared - MaxHeightDifference * MaxHeightDifference));

            float angleOffset = Random.Range(0, 2 * Mathf.PI);
            for (int i = 0; i < AngledSamples; i++)
            {
                float angle = angleOffset + i * (2 * Mathf.PI / AngledSamples);
                float distance = Random.Range(minHorizontal, maxRadius);
                Vector3 sample = area.PlayerFeet + new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * distance;
                if (TryColumn(VoxelCenter(sample), ref area, out feet)) return true;
            }

            // Cardinal samples follow a one-voxel corridor even when no angled sample lands in it.
            Vector3 origin = VoxelCenter(area.PlayerFeet);
            int firstDirection = Random.Range(0, CardinalDirections.Length);
            float firstDistance = Mathf.Ceil(minHorizontal);
            float stride = Mathf.Max(1, Mathf.Ceil((maxRadius + 1 - firstDistance) / CardinalSteps));
            for (int step = 0; step < CardinalSteps; step++)
            {
                float distance = firstDistance + step * stride;
                if (distance > maxRadius + 1) break;
                for (int i = 0; i < CardinalDirections.Length; i++)
                {
                    Vector3 direction = CardinalDirections[(firstDirection + i) % CardinalDirections.Length];
                    Vector3 sample = origin + direction * distance;
                    if (TryColumn(sample, ref area, out feet)) return true;
                }
            }

            if (float.IsPositiveInfinity(area.OccludedDistanceSquared) ||
                !CanReachPlayer(area.OccludedFeet, area.PlayerFeet, definition)) return false;

            feet = area.OccludedFeet;
            return true;
        }

        private static Vector3 VoxelCenter(Vector3 position) =>
            new Vector3(Mathf.Floor(position.x) + 0.5f, position.y, Mathf.Floor(position.z) + 0.5f);

        private bool TryColumn(Vector3 sample, ref SearchArea area, out Vector3 feet)
        {
            feet = default;
            float horizontalDistanceSquared = (sample - area.PlayerFeet).sqrMagnitude;
            if (horizontalDistanceSquared > area.MaximumSquared ||
                horizontalDistanceSquared + MaxHeightDifference * MaxHeightDifference < area.MinimumSquared) return false;

            bool useView = area.View != null && area.View.HasCamera;
            float lastFloor = float.NegativeInfinity;
            for (float height = FirstProbeHeight; height <= MaxHeightDifference + FirstProbeHeight; height += 1)
            {
                Vector3 probe = sample + Vector3.up * height;
                if ((!useView && Physics.Linecast(area.PlayerCenter, probe, worldMask, QueryTriggerInteraction.Ignore)) ||
                    !world.TryGround(probe, 0, height + MaxHeightDifference, out var candidate)) continue;

                if (Mathf.Approximately(candidate.y, lastFloor)) continue;
                lastFloor = candidate.y;
                float distanceSquared = (candidate - area.PlayerFeet).sqrMagnitude;
                if (distanceSquared < area.MinimumSquared || distanceSquared > area.MaximumSquared ||
                    Mathf.Abs(candidate.y - area.PlayerFeet.y) > MaxHeightDifference ||
                    (useView && area.View.Intersects(candidate)) ||
                    CaveSpawn.Floor(candidate) != area.Floor) continue;

                Vector3 center = candidate + Vector3.up * (PhysicsNavigationWorld.Height * 0.5f);
                if (Physics.CheckCapsule(candidate + Vector3.up * PhysicsNavigationWorld.Radius,
                        candidate + Vector3.up * (PhysicsNavigationWorld.Height - PhysicsNavigationWorld.Radius),
                        PhysicsNavigationWorld.Radius, area.Occupants, QueryTriggerInteraction.Ignore)) continue;

                if (Physics.Linecast(area.PlayerCenter, center, worldMask, QueryTriggerInteraction.Ignore))
                {
                    if (useView && distanceSquared < area.OccludedDistanceSquared)
                    {
                        area.OccludedFeet = candidate;
                        area.OccludedDistanceSquared = distanceSquared;
                    }
                    continue;
                }

                feet = candidate;
                return true;
            }

            return false;
        }

        private bool CanReachPlayer(Vector3 from, Vector3 targetFeet, EnemyDefinition definition)
        {
            // Confirm one obstructed candidate after rejecting the cheaper direct approaches.
            if (!world.TryGround(targetFeet, 0.2f, MaxHeightDifference, out Vector3 goal)) return false;
            float jumpHeight = definition != null ? definition.jumpHeight : 0;
            float jumpDistance = definition != null ? definition.jumpDistance : 0;
            float speed = definition != null ? definition.moveSpeed : 3;
            if (verification == null)
                verification = new PathSearch(world, from, goal, PathSearch.CellSize, jumpHeight, jumpDistance, speed);
            else
                verification.Reset(from, goal, PathSearch.CellSize, jumpHeight, jumpDistance, speed);

            double deadline = Time.realtimeSinceStartupAsDouble + VerificationSeconds;
            for (int step = 0; step < VerificationSteps && verification.Status == PathStatus.Searching; step++)
            {
                verification.Step();
                if (Time.realtimeSinceStartupAsDouble >= deadline) break;
            }
            return verification.Status == PathStatus.Complete;
        }
    }
}
