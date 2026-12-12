using SpellMineVoxel.Enemies.Navigation;
using UnityEngine;

namespace SpellMineVoxel.Enemies
{
    /// <summary>Scene entry point for the player's attackers. Uses scaled game time.</summary>
    [DisallowMultipleComponent]
    public sealed class EnemyEncounter : MonoBehaviour
    {
        [SerializeField] private PlayerStats player;
        [Tooltip("Enemies appear in this order, then the sequence repeats.")]
        [SerializeField] private EnemyAgent[] spawnOrder;
        [SerializeField] private LayerMask worldMask = 1;

        [Header("Distance from the player (metres)")]
        [SerializeField, Min(2)] private float minimumRadius = 9;
        [SerializeField, Min(3)] private float maximumRadius = 16;
        [SerializeField, Min(4)] private float despawnRadius = 36;

        [Header("Pacing")]
        [SerializeField, Min(1)] private int maximumEnemies = 20;
        [SerializeField, Min(0)] private float firstSpawnDelay = 7;
        [SerializeField, Min(1)] private float spawnInterval = 9;

        private PlayerCombat playerCombat;
        private EnemySpawnPlanner planner;
        private float nextSpawn, nextCleanup;
        private int index;
        public PlayerCombatTarget Target { get; private set; }
        public EnemyFactory Factory { get; private set; }

        private void OnValidate()
        {
            maximumRadius = Mathf.Max(maximumRadius, minimumRadius + 1);
            despawnRadius = Mathf.Max(despawnRadius, maximumRadius + 1);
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
            playerCombat = player.GetComponent<PlayerCombat>();
            if (playerCombat == null) playerCombat = player.gameObject.AddComponent<PlayerCombat>();
            playerCombat.Initialize(Target, player);

            var paths = gameObject.AddComponent<EnemyPathService>();
            paths.Initialize(worldMask);
            planner = new EnemySpawnPlanner(paths.World, worldMask);
            Factory = new EnemyFactory(transform, Target, paths,
                gameObject.AddComponent<EnemyProjectilePool>(), worldMask);
        }

        private void OnEnable()
        {
            if (Factory == null) return;
            player.IsDied += ResetEncounter;
            nextSpawn = Time.time + firstSpawnDelay;
        }

        private void Start()
        {
            // Optional level-authored guards are children of this encounter.
            foreach (var guard in GetComponentsInChildren<EnemyAgent>())
                Factory.Bind(guard);
        }

        private void Update()
        {
            if (Time.timeScale <= 0 || player == null || Target == null || !Target.isActiveAndEnabled ||
                player.Hp <= 0 || playerCombat.IsProtected) return;

            if (Time.time >= nextCleanup)
            {
                nextCleanup = Time.time + 1;
                Factory.RemoveFar(Target.Feet, despawnRadius);
            }

            if (Time.time < nextSpawn || Factory.Count >= maximumEnemies) return;

            // Give unloaded or obstructed areas time to change. Never force a spawn.
            nextSpawn = Time.time + 1;
            if (!planner.TryFind(Target, minimumRadius, maximumRadius, out var feet)) return;
            Factory.Spawn(spawnOrder[index], feet);
            index = (index + 1) % spawnOrder.Length;
            nextSpawn = Time.time + spawnInterval;
        }

        private void ResetEncounter()
        {
            Factory.Clear();
            index = 0;
            nextSpawn = Time.time + firstSpawnDelay;
        }

        private void OnDisable()
        {
            if (player != null) player.IsDied -= ResetEncounter;
            Factory?.Clear();
        }
    }
}
