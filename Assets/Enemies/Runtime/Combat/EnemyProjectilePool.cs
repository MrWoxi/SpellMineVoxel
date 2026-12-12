using System.Collections.Generic;
using UnityEngine;

namespace SpellMineVoxel.Enemies
{
    // Arrows have no terrain-destruction dependency. Swept sphere tests avoid tunnelling.
    public sealed class EnemyProjectilePool : MonoBehaviour
    {
        private readonly Dictionary<EnemyArrow, Stack<EnemyArrow>> freeByPrefab = new();
        private readonly List<EnemyArrow> inFlight = new();

        public bool Fire(EnemyArrow prefab, Vector3 from, Vector3 velocity, Vector3 gravity, float lifetime, float damage,
            PlayerCombatTarget target, int worldMask, EnemyAgent owner = null)
        {
            if (prefab == null || target == null || !target.CanBeAttacked || inFlight.Count >= 64) return false;
            if (!freeByPrefab.TryGetValue(prefab, out var free))
            {
                free = new Stack<EnemyArrow>();
                freeByPrefab.Add(prefab, free);
            }
            EnemyArrow arrow = free.Count > 0 ? free.Pop() : Instantiate(prefab, transform);
            inFlight.Add(arrow);
            arrow.Launch(this, prefab, from, velocity, gravity, lifetime, damage, target, worldMask, owner);
            return true;
        }

        internal void Return(EnemyArrow arrow)
        {
            if (!inFlight.Remove(arrow) || arrow == null) return;
            arrow.Deactivate();
            var free = freeByPrefab[arrow.SourcePrefab];
            if (free.Count < 16) free.Push(arrow);
            else Destroy(arrow.gameObject);
        }

        internal void RemoveOwnedBy(EnemyAgent owner)
        {
            for (int i = inFlight.Count - 1; i >= 0; i--)
            {
                EnemyArrow arrow = inFlight[i];
                if (arrow == null || arrow.Owner == owner) Return(arrow);
            }
        }

        public void Clear()
        {
            while (inFlight.Count > 0) Return(inFlight[^1]);
        }
    }
}
