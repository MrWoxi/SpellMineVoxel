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
        private readonly int mask;
        private readonly List<EnemyAgent> enemies = new List<EnemyAgent>();
        public int Count
        {
            get
            {
                enemies.RemoveAll(enemy => enemy == null);
                return enemies.Count;
            }
        }

        public EnemyFactory(Transform root, PlayerCombatTarget target, EnemyPathService paths,
            EnemyProjectilePool arrows, int mask)
        {
            this.root = root;
            this.target = target;
            this.paths = paths;
            this.arrows = arrows;
            this.mask = mask;
            arrowsAttack = new ArrowEnemyAttack(arrows);
        }

        public EnemyAgent Spawn(EnemyAgent prefab, Vector3 feet)
        {
            if (prefab == null) return null;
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
            if (agent == null || agent.IsInitialized) return;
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
            enemies.Add(agent);
            agent.Removed += Unregister;
        }

        private void Unregister(EnemyAgent enemy)
        {
            enemy.Removed -= Unregister;
            enemies.Remove(enemy);
        }

        public void Clear()
        {
            if (arrows != null) arrows.Clear();
            for (int i = enemies.Count - 1; i >= 0; i--) DespawnAt(i);
        }

        public void RemoveFar(Vector3 center, float distance)
        {
            float radius = Mathf.Max(0, distance);
            for (int i = enemies.Count - 1; i >= 0; i--)
            {
                EnemyAgent enemy = enemies[i];
                if (enemy == null || (enemy.transform.position - center).sqrMagnitude > radius * radius)
                {
                    if (enemy != null && arrows != null) arrows.RemoveOwnedBy(enemy);
                    DespawnAt(i);
                }
            }
        }

        private void DespawnAt(int index)
        {
            EnemyAgent enemy = enemies[index];
            enemies.RemoveAt(index);
            if (enemy == null) return;
            enemy.Removed -= Unregister;
            enemy.Despawn();
        }
    }
}
