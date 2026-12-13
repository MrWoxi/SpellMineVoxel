using System.Collections.Generic;
using SpellMineVoxel.Enemies.Navigation;
using UnityEngine;

namespace SpellMineVoxel.Enemies
{
    public sealed class EnemyFactory
    {
        private readonly Transform root;
        private readonly PlayerCombatTarget target;
        private readonly EnemyPathService paths;
        private readonly EnemyProjectilePool arrows;
        private readonly IEnemyAttack melee = new MeleeEnemyAttack();
        private readonly IEnemyAttack arrowsAttack;
        private readonly int mask, capacity;
        private readonly List<Entry> enemies = new List<Entry>();
        public int Count => enemies.Count;
        public bool IsFull => Count >= capacity;
        internal event System.Action<Vector3, int> GuardLost;

        private sealed class Entry
        {
            public readonly EnemyAgent Agent;
            public readonly Vector3 Home;
            public readonly int Floor;
            public float RemoveAt = float.PositiveInfinity;
            public Entry(EnemyAgent agent)
            {
                Agent = agent;
                Home = agent.transform.position;
                Floor = CaveSpawn.Floor(Home);
            }
        }

        internal int GuardsOn(int floor)
        {
            int count = 0;
            foreach (var entry in enemies)
                if (entry.Floor == floor) count++;
            return count;
        }

        internal bool NearGuard(Vector3 point, float spacing)
        {
            foreach (var entry in enemies)
                if ((entry.Home - point).sqrMagnitude < spacing * spacing) return true;
            return false;
        }

        public EnemyFactory(Transform root, PlayerCombatTarget target, EnemyPathService paths,
            EnemyProjectilePool arrows, int mask, int capacity = 50)
        {
            this.root = root;
            this.target = target;
            this.paths = paths;
            this.arrows = arrows;
            this.mask = mask;
            this.capacity = Mathf.Max(1, capacity);
            arrowsAttack = new ArrowEnemyAttack(arrows);
        }

        public EnemyAgent Spawn(EnemyAgent prefab, Vector3 feet)
        {
            if (prefab == null || IsFull) return null;
            Vector3 facing = target != null ? Vector3.ProjectOnPlane(target.AimPoint - feet, Vector3.up) : Vector3.zero;
            Quaternion rotation = facing.sqrMagnitude > 0.001f ? Quaternion.LookRotation(facing) : Quaternion.identity;
            EnemyAgent agent = Object.Instantiate(prefab, feet, rotation, root);
            Bind(agent);
            if (agent.IsInitialized) return agent;

            agent.Despawn();
            return null;
        }

        public void Bind(EnemyAgent agent)
        {
            if (agent == null || agent.IsInitialized || IsFull) return;
            if (agent.Definition == null)
            {
                Debug.LogError("Assign an enemy definition on the prefab.", agent);
                return;
            }
            IEnemyAttack attack = agent.Definition.kind switch
            {
                EnemyKind.Archer => arrowsAttack,
                EnemyKind.Bomber => new BomberAttack(),
                _ => melee
            };
            agent.Initialize(target, paths, attack, mask);
            if (!agent.IsInitialized) return;
            enemies.Add(new Entry(agent));
            agent.Removed += Unregister;
        }

        private void Unregister(EnemyAgent enemy)
        {
            enemy.Removed -= Unregister;
            for (int i = enemies.Count - 1; i >= 0; i--)
            {
                if (enemies[i].Agent != enemy) continue;
                var entry = enemies[i];
                enemies.RemoveAt(i);
                // Distance cleanup and encounter reset unsubscribe before despawning.
                GuardLost?.Invoke(entry.Home, entry.Floor);
                break;
            }
        }

        public void Clear()
        {
            if (arrows != null) arrows.Clear();
            for (int i = enemies.Count - 1; i >= 0; i--) DespawnAt(i);
        }

        internal void RemoveExpired(Vector3 center, EnemyPlayerView view, float nearbyDistance,
            float farDistance, float delay, float now)
        {
            float nearbySquared = nearbyDistance * nearbyDistance;
            float farSquared = farDistance * farDistance;
            for (int i = enemies.Count - 1; i >= 0; i--)
            {
                Entry entry = enemies[i];
                EnemyAgent enemy = entry.Agent;
                if (enemy == null)
                {
                    DespawnAt(i);
                    continue;
                }

                Vector3 feet = enemy.transform.position;
                float distanceSquared = (feet - center).sqrMagnitude;
                bool shouldLeave = distanceSquared > farSquared ||
                    (distanceSquared > nearbySquared && view.HasCamera && !view.Intersects(feet));
                if (!shouldLeave)
                {
                    entry.RemoveAt = float.PositiveInfinity;
                    continue;
                }

                if (float.IsPositiveInfinity(entry.RemoveAt)) entry.RemoveAt = now + delay;
                if (now < entry.RemoveAt) continue;
                if (arrows != null) arrows.RemoveOwnedBy(enemy);
                DespawnAt(i);
            }
        }

        private void DespawnAt(int index)
        {
            EnemyAgent enemy = enemies[index].Agent;
            enemies.RemoveAt(index);
            if (enemy == null) return;
            enemy.Removed -= Unregister;
            enemy.Despawn();
        }
    }
}
