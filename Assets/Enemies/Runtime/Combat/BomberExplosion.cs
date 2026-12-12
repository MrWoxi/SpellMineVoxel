using UnityEngine;

namespace SpellMineVoxel.Enemies
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(FireBallData), typeof(FireBallEffect), typeof(ExplosionParticles))]
    public sealed class BomberExplosion : Explosion
    {
        private FireBallEffect fireball;
        private EnemyAgent owner;
        private PlayerCombatTarget target;
        private Vector3 origin;
        private bool detonated;

        protected override void Awake()
        {
            data = GetComponent<FireBallData>();
            fireball = GetComponent<FireBallEffect>();
        }

        internal void Detonate(EnemyAgent owner, PlayerCombatTarget target)
        {
            if (detonated) return;

            this.owner = owner;
            this.target = target;
            origin = owner.Eye;
            data.Radius = owner.Definition.bomberBlastRadius;
            fireball.ExplodeAndDestroy(origin, false);
        }

        public override void Explode()
        {
            if (detonated || owner == null) return;
            detonated = true;

            bool hit = CanReachTarget(target, origin, data.Radius, owner.WorldMask);
            owner.LastAttackSucceeded = hit;
            if (hit)
                target.TakeDamage(new DamageInfo(owner.Definition.damage, Faction.Enemy, origin));
        }

        internal static bool CanReachTarget(PlayerCombatTarget target, Vector3 origin, float range, int worldMask)
        {
            if (target == null || !target.CanBeAttacked) return false;
            Vector3 aimPoint = target.AimPoint;
            return (aimPoint - origin).sqrMagnitude <= range * range &&
                !Physics.Linecast(origin, aimPoint, worldMask, QueryTriggerInteraction.Ignore);
        }
    }
}
