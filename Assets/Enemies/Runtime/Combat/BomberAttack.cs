using UnityEngine;

namespace SpellMineVoxel.Enemies
{
    internal sealed class BomberAttack : IEnemyAttack
    {
        private float detonateAt = float.PositiveInfinity;
        public bool TriggersOnContact => true;
        public bool UseBodyCenter => true;
        public bool IsArmed => !float.IsPositiveInfinity(detonateAt);

        public bool CanAttack(EnemyAgent owner, PlayerCombatTarget target) =>
            !IsArmed && BomberExplosion.CanReachTarget(target, owner.Eye, owner.Definition.attackRange, owner.WorldMask);

        public bool TryAttack(EnemyAgent owner, PlayerCombatTarget target)
        {
            if (!CanAttack(owner, target)) return false;

            owner.HoldPositionForAttack();
            float duration = owner.Definition.bomberFuseSeconds;
            detonateAt = Time.time + duration;
            owner.GetComponent<BomberVisual>()?.Arm(duration);
            return true;
        }

        public bool TryFinish(EnemyAgent owner, PlayerCombatTarget target)
        {
            if (!IsArmed || Time.time < detonateAt) return false;

            Cancel();
            owner.LastAttackSucceeded = false;
            owner.GetComponent<BomberVisual>()?.Detonate();
            BomberExplosion explosion = owner.GetComponentInChildren<BomberExplosion>();
            if (explosion != null) explosion.Detonate(owner, target);
            else Debug.LogError("Assign BomberExplosion to the active fireball child.", owner);

            // A fatal hit may already have removed this bomber through the factory.
            if (owner != null && owner.gameObject.activeSelf) owner.Despawn();
            return true;
        }

        public void Cancel() => detonateAt = float.PositiveInfinity;
    }
}
