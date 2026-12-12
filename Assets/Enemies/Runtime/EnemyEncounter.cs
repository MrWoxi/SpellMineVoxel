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
        [SerializeField, Min(2)] private float minimumRadius = 9;
        [SerializeField, Min(3)] private float maximumRadius = 20;
        [SerializeField, Min(4)] private float despawnRadius = 42;
        [Tooltip("An unseen enemy within this distance stays in the encounter.")]
        [SerializeField, Min(0)] private float offscreenDespawnRadius = 7;
        [SerializeField, Min(0)] private float despawnDelay = 20;

        [Header("Pacing")]
        [SerializeField, Min(1)] private int maximumEnemies = 50;
        [SerializeField, Min(0)] private float firstSpawnDelay = 4;
        [SerializeField, Min(0.01f)] private float spawnInterval = 3;
        [SerializeField, Min(1)] private int enemiesPerWave = 3;
        [SerializeField, Min(0.01f)] private float spawnSpacing = 0.25f;
        [SerializeField, Min(0.01f)] private float spawnRetryDelay = 1;

        private readonly EnemyPlayerView view = new EnemyPlayerView();
        private PlayerCombat playerCombat;
        private EnemySpawnPlanner planner;
        private float nextSpawn;
        private int remainingInWave;
        private int index;
        public PlayerCombatTarget Target { get; private set; }
        public EnemyFactory Factory { get; private set; }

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
            if (Target == null) Target = player.gameObject.AddComponent<PlayerCombatTarget>();
            if (playerCamera == null) playerCamera = player.GetComponentInChildren<Camera>();
            playerCombat = player.GetComponent<PlayerCombat>();
            if (playerCombat == null) playerCombat = player.gameObject.AddComponent<PlayerCombat>();
            playerCombat.Initialize(Target, player);

            var paths = gameObject.AddComponent<EnemyPathService>();
            paths.Initialize(worldMask);
            planner = new EnemySpawnPlanner(paths.World, worldMask);
            Factory = new EnemyFactory(transform, Target, paths,
                gameObject.AddComponent<EnemyProjectilePool>(), worldMask, maximumEnemies);
        }

        private void OnEnable()
        {
            if (Factory == null) return;
            player.IsDied += ResetEncounter;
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
                player.Hp <= 0 || playerCombat.IsProtected) return;

            float now = Time.time;
            view.Capture(playerCamera);
            Factory.RemoveExpired(Target.Feet, view, offscreenDespawnRadius, despawnRadius, despawnDelay, now);

            if (now < nextSpawn || Factory.IsFull) return;

            EnemyAgent prefab = spawnOrder[index];
            if (!planner.TryFind(Target, minimumRadius, maximumRadius, view, prefab.Definition, out var feet) ||
                Factory.Spawn(prefab, feet) == null)
            {
                remainingInWave = 0;
                nextSpawn = now + spawnRetryDelay;
                return;
            }

            index = (index + 1) % spawnOrder.Length;
            if (remainingInWave <= 0) remainingInWave = enemiesPerWave;
            remainingInWave--;
            nextSpawn = now + (remainingInWave > 0 ? spawnSpacing : spawnInterval);
        }

        private void ResetEncounter()
        {
            Factory.Clear();
            index = 0;
            ResetSpawnSchedule();
        }

        private void ResetSpawnSchedule()
        {
            remainingInWave = 0;
            nextSpawn = Time.time + firstSpawnDelay;
        }

        private void OnDisable()
        {
            if (player != null) player.IsDied -= ResetEncounter;
            Factory?.Clear();
        }
    }
}
