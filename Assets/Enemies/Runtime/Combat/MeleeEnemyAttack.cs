using UnityEngine;

namespace SpellMineVoxel.Enemies
{
    public sealed class MeleeEnemyAttack : IEnemyAttack
    {
        public bool CanAttack(EnemyAgent owner, PlayerCombatTarget target) =>
            TryGetHitPoint(owner, target, out _);

        public bool TryAttack(EnemyAgent owner, PlayerCombatTarget target)
        {
            if (!TryGetHitPoint(owner, target, out Vector3 point)) return false;
            AudioManager.Instance?.PlayEnemyRelease(false, owner.transform.position);
            target.TakeDamage(new DamageInfo(owner.Definition.damage, Faction.Enemy, point));
            return true;
        }

        private static bool TryGetHitPoint(EnemyAgent owner, PlayerCombatTarget target, out Vector3 point)
        {
            point = default;
            if (target == null || !target.CanBeAttacked) return false;

            Vector3 eye = owner.Eye;
            point = target.GetBodyPointAtHeight(eye.y);
            float range = owner.Definition.attackRange;
            return (point - eye).sqrMagnitude <= range * range &&
                !Physics.Linecast(eye, point, owner.WorldMask, QueryTriggerInteraction.Ignore);
        }
    }
}
