using UnityEngine;

namespace SpellMineVoxel.Enemies
{
    public sealed class EnemyArrow : MonoBehaviour
    {
        private EnemyProjectilePool pool;
        private PlayerCombatTarget target;
        [SerializeField, Min(0.01f)] private float hitRadius = 0.08f;
        internal float HitRadius => hitRadius;
        private Vector3 velocity, gravity;
        private float remaining, damage;
        private int mask;
        internal EnemyArrow SourcePrefab { get; private set; }
        internal EnemyAgent Owner { get; private set; }

        internal void Launch(EnemyProjectilePool pool, EnemyArrow sourcePrefab, Vector3 position,
            Vector3 velocity, Vector3 gravity, float lifetime, float damage,
            PlayerCombatTarget target, int worldMask, EnemyAgent owner)
        {
            SourcePrefab = sourcePrefab;
            Owner = owner;
            this.pool = pool; this.target = target; this.velocity = velocity; this.gravity = gravity;
            remaining = lifetime; this.damage = damage;
            mask = worldMask | (1 << target.gameObject.layer);
            transform.SetPositionAndRotation(position, Quaternion.LookRotation(velocity));
            gameObject.SetActive(true);
        }

        internal void Deactivate()
        {
            pool = null;
            Owner = null;
            target = null;
            gameObject.SetActive(false);
        }

        private void FixedUpdate()
        {
            if (pool == null) return;
            if (target == null || !target.CanBeAttacked)
            {
                pool.Return(this);
                return;
            }
            float dt = Mathf.Min(Time.fixedDeltaTime, remaining);
            Vector3 step = (velocity + gravity * (0.5f * dt)) * dt;
            float distance = step.magnitude;
            if (distance > 0 && Physics.SphereCast(transform.position, hitRadius, step / distance, out var hit, distance,
                mask, QueryTriggerInteraction.Ignore))
            {
                PlayerCombatTarget victim = hit.collider.GetComponentInParent<PlayerCombatTarget>();
                bool hitTarget = victim == target;
                var impact = new DamageInfo(damage, Faction.Enemy, hit.point);
                // A fatal hit may synchronously clear the entire pool.
                pool.Return(this);
                if (hitTarget) victim.TakeDamage(impact);
                return;
            }
            velocity += gravity * dt;
            transform.position += step;
            if (velocity.sqrMagnitude > 0.0001f) transform.rotation = Quaternion.LookRotation(velocity);
            remaining -= dt;
            if (remaining <= 0) pool.Return(this);
        }
    }
}
