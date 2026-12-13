using SpellMineVoxel.Enemies;
using UnityEngine;

public sealed class RockBall : MonoBehaviour
{
    [SerializeField, Min(0.01f)] private float speed = 60f;
    [SerializeField, Min(0.01f)] private float lifetime = 5f;
    [SerializeField, Min(0f)] private float damage = 1f;
    [SerializeField] private LayerMask impactLayers;

    private Vector3 direction;
    private float remainingTime;
    private bool spent;

    internal int ImpactMask => impactLayers.value;

    internal float WorldRadius
    {
        get
        {
            // The prefab uses a unit-diameter sphere, scaled to the projectile diameter.
            Vector3 scale = transform.lossyScale;
            return 0.5f * Mathf.Max(Mathf.Abs(scale.x), Mathf.Max(Mathf.Abs(scale.y), Mathf.Abs(scale.z)));
        }
    }

    internal bool CanLaunch => enabled && gameObject.activeSelf
        && float.IsFinite(speed) && speed > 0f && float.IsFinite(lifetime) && lifetime > 0f
        && float.IsFinite(damage) && damage >= 0f && float.IsFinite(WorldRadius) && WorldRadius > 0f;

    internal void Launch(Vector3 travelDirection)
    {
        direction = travelDirection;
        remainingTime = lifetime;
    }

    private void Update()
    {
        float stepTime = Mathf.Min(Time.deltaTime, remainingTime);
        if (spent || stepTime <= 0f) return;

        float distance = speed * stepTime;
        if (Physics.SphereCast(transform.position, WorldRadius, direction, out RaycastHit hit, distance,
                ImpactMask, QueryTriggerInteraction.Ignore))
        {
            Hit(hit.collider, hit.point);
            return;
        }

        transform.position += direction * distance;
        remainingTime -= stepTime;
        if (remainingTime <= 0f)
            Destroy(gameObject);
    }

    internal bool TryHitOverlap(Vector3 origin)
    {
        // A sweep skips colliders already intersecting its starting sphere.
        Collider closest = null;
        Vector3 point = origin;
        float closestDistance = float.PositiveInfinity;
        foreach (Collider candidate in Physics.OverlapSphere(origin, WorldRadius, ImpactMask, QueryTriggerInteraction.Ignore))
        {
            // Voxel terrain uses non-convex mesh colliders, which do not support ClosestPoint.
            Vector3 candidatePoint = candidate is MeshCollider mesh && !mesh.convex
                ? origin : candidate.ClosestPoint(origin);
            float distance = (candidatePoint - origin).sqrMagnitude;
            if (distance >= closestDistance) continue;
            closest = candidate;
            point = candidatePoint;
            closestDistance = distance;
        }

        if (closest == null) return false;
        Hit(closest, point);
        return true;
    }

    internal void Hit(Collider collider, Vector3 point)
    {
        if (spent) return;
        spent = true;
        Destroy(gameObject);

        EnemyHealth enemy = collider.GetComponentInParent<EnemyHealth>();
        if (enemy != null)
            enemy.TakeDamage(new DamageInfo(damage, Faction.Player, point));
    }
}
