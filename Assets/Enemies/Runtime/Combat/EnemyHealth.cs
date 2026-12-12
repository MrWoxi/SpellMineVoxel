using System;
using UnityEngine;

namespace SpellMineVoxel.Enemies
{
    public sealed class EnemyHealth : MonoBehaviour, IDamageable
    {
        public Faction Faction => Faction.Enemy;
        public float Current { get; private set; }
        public event Action Died;

        public void Initialize(float health) => Current = Mathf.Max(1, health);

        public void TakeDamage(DamageInfo damage)
        {
            if (damage.Source == Faction || damage.Amount <= 0 || Current <= 0) return;
            Current = Mathf.Max(0, Current - damage.Amount);
            if (Current > 0) return;
            Died?.Invoke();
            gameObject.SetActive(false);
            Destroy(gameObject);
        }
    }
}
