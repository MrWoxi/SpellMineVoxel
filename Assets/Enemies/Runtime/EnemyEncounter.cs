using System.Collections.Generic;
using SpellMineVoxel.Enemies.Navigation;
using UnityEngine;

namespace SpellMineVoxel.Enemies
{
    /// <summary>Scene entry point for the player's attackers. Uses scaled game time.</summary>
    [DisallowMultipleComponent]
    public sealed class EnemyEncounter : MonoBehaviour
    {
        [SerializeField] private PlayerStats player;
        [SerializeField] private Camera playerCamera;
        [Tooltip("Enemies appear in this order, then the sequence repeats.")]
        [SerializeField] private EnemyAgent[] spawnOrder;
        [SerializeField] private LayerMask worldMask = 1;

        [Header("Distance from the player (metres)")]
        [SerializeField, Min(2)] private float minimumRadius = 15;
        [SerializeField, Min(3)] private float maximumRadius = 96;
        [SerializeField, Min(4)] private float despawnRadius = 128;
        [Tooltip("An unseen enemy within this distance stays in the encounter.")]
        [SerializeField, Min(0)] private float offscreenDespawnRadius = 105;
        [SerializeField, Min(0)] private float despawnDelay = 8;

        [Header("Pacing")]
        [SerializeField, Min(0.01f)] private float spawnInterval = 10;
        [Tooltip("Spawn rate relative to the base interval. Index zero is the surface.")]
        [SerializeField] private float[] floorMultipliers = { 0, 0.5f, 1, 2, 3.5f, 5 };
        [SerializeField, Min(0)] private float extraPerFloor = 1;
        [SerializeField, Min(0.5f)] private float maximumRate = 5;
        [SerializeField, Min(0.01f)] private float spawnRetryDelay = 0.35f;

        [Header("Cave guards")]
        [SerializeField, Min(1)] private float alertRadius = 36;
        [SerializeField, Min(1)] private float guardSpacing = 5;
        [SerializeField, Min(1)] private int firstFloorLimit = 15;
        [SerializeField, Min(1)] private int guardsPerFloor = 120;
        [SerializeField, Min(1)] private int lowerFloorGuards = 3;
        [SerializeField, Min(1)] private float lowerFloorInterval = 5;
        [SerializeField, Min(1)] private float clearedRadius = 16;
        [SerializeField, Min(1)] private float respawnDelay = 24;

        [Header("Population")]
        [SerializeField, Min(1)] private int maximumEnemies = 1000;
        [SerializeField, Min(1)] private int miningStep = 100;
        [Tooltip("X = blocks mined this session, Y = active enemies. Order by increasing X from implicit (0, 0).")]
        [SerializeField] private Vector2Int[] limitMilestones =
            { new(100, 2), new(10000, 100), new(1000000, 1000) };

        private readonly EnemyPlayerView view = new EnemyPlayerView();
        private EnemySpawnPlanner planner;
        private float spawnProgress, retryAt;
        private float nextLowerCheck;
        private readonly List<(Vector3 center, int floor, float until)> cleared = new();
        private int index;
        public PlayerCombatTarget Target { get; private set; }
        public EnemyFactory Factory { get; private set; }

        public float RateMultiplier(int floor)
        {
            if (floor < 0 || floorMultipliers.Length == 0) return 0;
            int i = Mathf.Min(floor, floorMultipliers.Length - 1);
            return Mathf.Clamp(floorMultipliers[i] + (floor - i) * extraPerFloor, 0, maximumRate);
        }

        private const float CavePopulationScale = 7.5f;
        public float SpawnIntervalFor(int floor)
        {
            float rate = RateMultiplier(floor) * (floor > 0 ? CavePopulationScale : 1);
            return rate > 0 ? spawnInterval / rate : float.PositiveInfinity;
        }

        public int FloorLimit(int floor) => floor <= 0 ? 0 : Mathf.Min(guardsPerFloor, firstFloorLimit + ExtraGuards(floor));

        private static int ExtraGuards(int floor) => floor switch
        {
            1 => 0, 2 => 15, 3 => 38, 4 => 68, _ => 105
        };

        public int PopulationLimit(long mined)
        {
            if (mined <= 0) return 0;
            long blocks = mined / miningStep * miningStep;
            Vector2Int previous = Vector2Int.zero;
            foreach (var next in limitMilestones)
            {
                if (next.x <= previous.x || next.y < previous.y) continue;
                if (blocks <= next.x)
                {
                    long rise = (blocks - previous.x) * (next.y - previous.y);
                    return Mathf.Min(maximumEnemies, previous.y + (int)(rise / (next.x - previous.x)));
                }
                previous = next;
            }
            return Mathf.Min(maximumEnemies, previous.y);
        }

        private void OnValidate()
        {
            maximumRadius = Mathf.Max(maximumRadius, minimumRadius + 1);
            despawnRadius = Mathf.Max(despawnRadius, maximumRadius + 1);
            offscreenDespawnRadius = Mathf.Min(offscreenDespawnRadius, despawnRadius);
        }

        private void Awake()
        {
            if (player == null || LayerMask.NameToLayer("Enemy") != CombatLayers.Enemy ||
                spawnOrder == null || spawnOrder.Length == 0 ||
                System.Array.Exists(spawnOrder, p => p == null || p.Definition == null || p.gameObject.layer != CombatLayers.Enemy))
            {
                Debug.LogError("Check the player, enemy prefabs and the Enemy layer (12) in EnemyEncounter.", this);
                enabled = false;
                return;
            }

            Target = player.GetComponent<PlayerCombatTarget>();
            if (Target == null)
            {
                Debug.LogError("Assign PlayerCombatTarget to the player in EnemyEncounter.", this);
                enabled = false;
                return;
            }
            if (playerCamera == null) playerCamera = player.GetComponentInChildren<Camera>();

            var paths = gameObject.AddComponent<EnemyPathService>();
            paths.Initialize(worldMask);
            planner = new EnemySpawnPlanner(paths.World, worldMask);
            Factory = new EnemyFactory(transform, Target, paths,
                gameObject.AddComponent<EnemyProjectilePool>(), worldMask, maximumEnemies);
            Factory.GuardLost += RememberLoss;
        }

        private void OnEnable()
        {
            if (Factory == null) return;
            player.Died += Factory.Clear;
            ResetSpawnSchedule();
        }

        private void Start()
        {
            // Optional level-authored guards are children of this encounter.
            foreach (var guard in GetComponentsInChildren<EnemyAgent>())
            {
                if (Factory.IsFull) guard.Despawn();
                else Factory.Bind(guard);
            }
        }

        private void LateUpdate()
        {
            if (Time.timeScale <= 0 || player == null || Target == null || !Target.isActiveAndEnabled ||
                player.Hp <= 0) return;

            float now = Time.time;
            view.Capture(playerCamera);
            Factory.RemoveExpired(Target.Feet, view, offscreenDespawnRadius, despawnRadius, despawnDelay, now);

            int limit = Mathf.Min(maximumEnemies, Mathf.RoundToInt(CavePopulationScale * PopulationLimit(player.TotalBlocksMined)));
            if (Factory.IsFull || Factory.Count >= limit) return;
            int floor = CaveSpawn.Floor(Target.Feet);
            float interval = SpawnIntervalFor(floor);
            if (float.IsPositiveInfinity(interval))
            {
                ResetSpawnSchedule();
                return;
            }
            if (floor > 0 && floor < 5 && now >= nextLowerCheck)
            {
                nextLowerCheck = now + lowerFloorInterval;
                int reserve = Mathf.Min(lowerFloorGuards, FloorLimit(floor + 1), Mathf.Max(0, limit - FloorLimit(floor)));
                if (Factory.GuardsOn(floor + 1) < reserve && TryGuard(floor + 1, minimumRadius, maximumRadius))
                    return;
            }

            spawnProgress = Mathf.Min(1, spawnProgress + Time.deltaTime / interval);
            if (spawnProgress < 1 || now < retryAt) return;

            if (floor > 0)
            {
                int count = Factory.GuardsOn(floor);
                if (count >= FloorLimit(floor) ||
                    !(count % 2 == 0 && TryGuard(floor, minimumRadius, Mathf.Min(alertRadius, maximumRadius)) ||
                      TryGuard(floor, minimumRadius, maximumRadius)))
                {
                    retryAt = now + spawnRetryDelay;
                    return;
                }
                spawnProgress = 0;
                return;
            }

            // Optional surface encounters (disabled in the mine).
            EnemyAgent prefab = spawnOrder[index];
            if (!planner.TryFind(Target, minimumRadius, maximumRadius, view, prefab.Definition, out var feet) ||
                Factory.Spawn(prefab, feet) == null)
            {
                retryAt = now + spawnRetryDelay;
                return;
            }

            index = (index + 1) % spawnOrder.Length;
            spawnProgress = 0;
        }

        private void RememberLoss(Vector3 home, int floor)
        {
            if (floor <= 0) return;
            float until = Time.time + respawnDelay;
            cleared.Add((home, floor, until));
            if (Target != null && CaveSpawn.Floor(Target.Feet) == floor)
                cleared.Add((Target.Feet, floor, until));
        }

        private bool TryGuard(int floor, float min, float max)
        {
            for (int i = cleared.Count - 1; i >= 0; --i)
                if (Time.time >= cleared[i].until) cleared.RemoveAt(i);
            if (!planner.TryFindGuard(Target.Feet, floor, min, max, CanPlaceGuard, out var feet)) return false;
            var guard = Factory.Spawn(spawnOrder[index], feet);
            if (guard == null) return false;
            guard.StandGuard(alertRadius);
            index = (index + 1) % spawnOrder.Length;
            return true;
        }

        private bool CanPlaceGuard(Vector3 point)
        {
            if (view.Intersects(point) || Factory.NearGuard(point, guardSpacing)) return false;
            int floor = CaveSpawn.Floor(point);
            float radius = clearedRadius * (1f - 0.1f * Mathf.Clamp(floor - 1, 0, 4));
            foreach (var zone in cleared)
                if ((point - zone.center).sqrMagnitude <= radius * radius &&
                    floor == zone.floor) return false;
            return true;
        }

        private void ResetSpawnSchedule()
        {
            spawnProgress = 0;
            retryAt = 0;
            nextLowerCheck = Time.time + lowerFloorInterval;
        }

        private void OnDisable()
        {
            if (player != null && Factory != null) player.Died -= Factory.Clear;
            Factory?.Clear();
        }
    }
}
