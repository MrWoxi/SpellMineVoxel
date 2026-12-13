using System;
using UnityEngine;

namespace SpellMineVoxel.Enemies
{
    public sealed class PlayerCombatTarget : MonoBehaviour, IDamageable
    {
        private Collider body;
        private PlayerStats stats;
        public Faction Faction => Faction.Player;
        public int HitCount { get; private set; }
        public float LastHitTime { get; private set; } = -100;
        public event Action<DamageInfo> HitReceived;
        internal event Action<Vector3, float> BlastNearby;
        public bool CanBeAttacked => isActiveAndEnabled && (stats == null || stats.Hp > 0f);
        public Vector3 AimPoint => body != null ? body.bounds.center : transform.position;
        public Vector3 Feet => body != null
            ? new Vector3(body.bounds.center.x, body.bounds.min.y, body.bounds.center.z)
            : transform.position;

        internal Vector3 GetBodyPointAtHeight(float height)
        {
            if (body == null) return transform.position;

            Bounds bounds = body.bounds;
            Vector3 point = bounds.center;
            float halfHeight = Mathf.Max(0f, bounds.extents.y - 0.05f);
            point.y += Mathf.Clamp(height - point.y, -halfHeight, halfHeight);
            return point;
        }

        internal Vector3 ClosestBodyPoint(Vector3 point) =>
            body != null && body.enabled ? body.ClosestPoint(point) : AimPoint;

        private void Awake()
        {
            body = GetComponent<Collider>();
            stats = GetComponent<PlayerStats>();
        }

        public void TakeDamage(DamageInfo damage)
        {
            if (damage.Source != Faction) ReceiveHit(damage);
        }

        internal void TakeSelfDamage(float amount, Vector3 point) =>
            ReceiveHit(new DamageInfo(amount, Faction.Player, point));

        internal void NotifyBlast(Vector3 point, float radius)
        {
            if (CanBeAttacked) BlastNearby?.Invoke(point, radius);
        }

        private void ReceiveHit(DamageInfo damage)
        {
            if (!CanBeAttacked || !float.IsFinite(damage.Amount) || damage.Amount <= 0) return;
            HitCount++;
            LastHitTime = Time.time;
            HitReceived?.Invoke(damage);
        }
    }
}
