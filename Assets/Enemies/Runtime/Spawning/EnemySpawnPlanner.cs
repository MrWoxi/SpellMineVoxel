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
        private static readonly Vector3[] CardinalDirections =
            { Vector3.right, Vector3.forward, Vector3.left, Vector3.back };

        private readonly PhysicsNavigationWorld world;
        private readonly int worldMask;

        public EnemySpawnPlanner(PhysicsNavigationWorld world, int worldMask)
        {
            this.world = world;
            this.worldMask = worldMask;
        }

        public bool TryFind(PlayerCombatTarget target, float minRadius, float maxRadius, out Vector3 feet)
        {
            feet = default;
            if (target == null || !target.CanBeAttacked || minRadius < 0 || !(maxRadius >= minRadius) ||
                float.IsInfinity(maxRadius)) return false;

            Vector3 playerFeet = target.Feet;
            Vector3 playerCenter = target.AimPoint;
            int occupants = (1 << CombatLayers.Enemy) | (1 << target.gameObject.layer);
            float minDistanceSquared = minRadius * minRadius;
            float maxDistanceSquared = maxRadius * maxRadius;
            float minHorizontal = Mathf.Sqrt(Mathf.Max(0, minDistanceSquared - MaxHeightDifference * MaxHeightDifference));

            float angleOffset = Random.Range(0, 2 * Mathf.PI);
            for (int i = 0; i < AngledSamples; i++)
            {
                float angle = angleOffset + i * (2 * Mathf.PI / AngledSamples);
                float distance = Random.Range(minHorizontal, maxRadius);
                Vector3 sample = playerFeet + new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * distance;
                if (TryColumn(VoxelCenter(sample), playerFeet, playerCenter, minDistanceSquared,
                    maxDistanceSquared, occupants, out feet)) return true;
            }

            // Cardinal samples follow a one-voxel corridor even when no angled sample lands in it.
            Vector3 origin = VoxelCenter(playerFeet);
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
                    if (TryColumn(sample, playerFeet, playerCenter, minDistanceSquared,
                        maxDistanceSquared, occupants, out feet)) return true;
                }
            }

            return false;
        }

        private static Vector3 VoxelCenter(Vector3 position) =>
            new Vector3(Mathf.Floor(position.x) + 0.5f, position.y, Mathf.Floor(position.z) + 0.5f);

        private bool TryColumn(Vector3 sample, Vector3 playerFeet, Vector3 playerCenter,
            float minDistanceSquared, float maxDistanceSquared, int occupants, out Vector3 feet)
        {
            feet = default;
            float horizontalDistanceSquared = (sample - playerFeet).sqrMagnitude;
            if (horizontalDistanceSquared > maxDistanceSquared ||
                horizontalDistanceSquared + MaxHeightDifference * MaxHeightDifference < minDistanceSquared) return false;

            for (float height = FirstProbeHeight; height <= MaxHeightDifference + FirstProbeHeight; height += 1)
            {
                Vector3 probe = sample + Vector3.up * height;
                // Only cast down from a point the player can see, so the ray starts in open space.
                if (Physics.Linecast(playerCenter, probe, worldMask, QueryTriggerInteraction.Ignore) ||
                    !world.TryGround(probe, 0, height + MaxHeightDifference, out var candidate)) continue;

                float distanceSquared = (candidate - playerFeet).sqrMagnitude;
                if (distanceSquared < minDistanceSquared || distanceSquared > maxDistanceSquared ||
                    Mathf.Abs(candidate.y - playerFeet.y) > MaxHeightDifference) continue;

                Vector3 center = candidate + Vector3.up * (PhysicsNavigationWorld.Height * 0.5f);
                if (Physics.Linecast(playerCenter, center, worldMask, QueryTriggerInteraction.Ignore) ||
                    Physics.CheckCapsule(candidate + Vector3.up * PhysicsNavigationWorld.Radius,
                        candidate + Vector3.up * (PhysicsNavigationWorld.Height - PhysicsNavigationWorld.Radius),
                        PhysicsNavigationWorld.Radius, occupants, QueryTriggerInteraction.Ignore)) continue;

                feet = candidate;
                return true;
            }

            return false;
        }
    }
}
