using System;
using UnityEngine;

namespace SpellMineVoxel.Enemies
{
    public sealed class EnemyHealth : MonoBehaviour, IDamageable
    {
        public Faction Faction => Faction.Enemy;
        public float Current { get; private set; }
        public event Action Died;

        private EnemyLocomotionVisual visual;
        private EnemyAudioCue audioCue;

        private void Awake()
        {
            visual = GetComponent<EnemyLocomotionVisual>();
            audioCue = GetComponent<EnemyAudioCue>();
        }

        public void Initialize(float health) => Current = float.IsFinite(health) ? Mathf.Max(1f, health) : 1f;

        public void TakeDamage(DamageInfo damage)
        {
            if (!isActiveAndEnabled || damage.Source == Faction || !float.IsFinite(damage.Amount) ||
                damage.Amount <= 0f || Current <= 0f) return;

            Current = Mathf.Max(0, Current - damage.Amount);
            if (Current > 0)
            {
                visual?.PlayHit(damage.Point);
                audioCue?.PlayHit();
                return;
            }

            visual?.DetachForDeath(damage.Point, audioCue != null ? audioCue.DeathClip : null);
            gameObject.SetActive(false);
            Destroy(gameObject);
            Died?.Invoke();
        }
    }
}
