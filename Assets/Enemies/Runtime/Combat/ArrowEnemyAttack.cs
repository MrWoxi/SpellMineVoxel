using UnityEngine;

namespace SpellMineVoxel.Enemies
{
    public sealed class ArrowEnemyAttack : IEnemyAttack
    {
        private readonly EnemyProjectilePool arrows;
        public ArrowEnemyAttack(EnemyProjectilePool arrows) => this.arrows = arrows;

        private static bool TryAim(EnemyAgent owner, PlayerCombatTarget target, Vector3 from, Vector3 gravity,
            out Vector3 velocity, out float flightTime)
        {
            Vector3 aimPoint = target.AimPoint;
            float range = owner.Definition.attackRange;
            velocity = default;
            flightTime = 0;
            return target.CanBeAttacked && owner.ArrowPrefab != null && (aimPoint - owner.Eye).sqrMagnitude <= range * range &&
                ArrowBallistics.TrySolve(aimPoint - from, gravity, owner.Definition.projectileSpeed, out velocity, out flightTime) &&
                !Physics.Linecast(from, aimPoint, owner.WorldMask, QueryTriggerInteraction.Ignore);
        }

        public bool CanAttack(EnemyAgent owner, PlayerCombatTarget target) =>
            arrows != null && TryAim(owner, target, owner.ArrowLaunchPosition, Physics.gravity, out _, out _);

        public bool TryAttack(EnemyAgent owner, PlayerCombatTarget target)
        {
            Vector3 from = owner.ArrowLaunchPosition;
            Vector3 gravity = Physics.gravity;
            if (arrows == null || !TryAim(owner, target, from, gravity, out var velocity, out float flightTime)) return false;
            velocity = ArrowBallistics.ApplySpread(velocity, Random.insideUnitCircle, owner.Definition.arrowSpreadDegrees);
            return arrows.Fire(owner.ArrowPrefab, from, velocity, gravity, flightTime + 0.5f,
                owner.Definition.damage, target, owner.WorldMask, owner);
        }
    }
}
