using UnityEngine;

namespace SpellMineVoxel.Enemies
{
    public sealed class ArrowEnemyAttack : IEnemyAttack
    {
        private readonly EnemyProjectilePool arrows;
        public float StandOffDistance => 2.8f;
        public ArrowEnemyAttack(EnemyProjectilePool arrows) => this.arrows = arrows;

        private static bool TryAim(EnemyAgent owner, PlayerCombatTarget target, Vector3 gravity,
            out Vector3 from, out Vector3 velocity, out float flightTime)
        {
            from = owner.ArrowLaunchPosition;
            velocity = default;
            flightTime = 0;
            if (target == null || !target.CanBeAttacked || owner.ArrowPrefab == null) return false;

            Vector3 eye = owner.Eye;
            Vector3 aimPoint = target.AimPoint;
            float range = owner.Definition.attackRange;
            if ((aimPoint - eye).sqrMagnitude > range * range) return false;

            // In a narrow tunnel the enlarged bow can overlap a wall. Start inside the gameplay
            // capsule in that case, since a ray starting inside rock won't detect that obstacle.
            if (Physics.Linecast(eye, from, owner.WorldMask, QueryTriggerInteraction.Ignore) ||
                Physics.CheckSphere(from, owner.ArrowPrefab.HitRadius, owner.WorldMask, QueryTriggerInteraction.Ignore))
                from = eye;

            return
                ArrowBallistics.TrySolve(aimPoint - from, gravity, owner.Definition.projectileSpeed, out velocity, out flightTime) &&
                !Physics.Linecast(from, aimPoint, owner.WorldMask, QueryTriggerInteraction.Ignore);
        }

        public bool CanAttack(EnemyAgent owner, PlayerCombatTarget target) =>
            arrows != null && TryAim(owner, target, Physics.gravity, out _, out _, out _);

        public bool TryAttack(EnemyAgent owner, PlayerCombatTarget target)
        {
            Vector3 gravity = Physics.gravity;
            if (arrows == null || !TryAim(owner, target, gravity, out Vector3 from, out var velocity, out float flightTime))
                return false;
            velocity = ArrowBallistics.ApplySpread(velocity, Random.insideUnitCircle, owner.Definition.arrowSpreadDegrees);
            bool fired = arrows.Fire(owner.ArrowPrefab, from, velocity, gravity, flightTime + 0.5f,
                owner.Definition.damage, target, owner.WorldMask, owner);
            if (fired) AudioManager.Instance?.PlayEnemyRelease(true, from);
            return fired;
        }
    }
}
