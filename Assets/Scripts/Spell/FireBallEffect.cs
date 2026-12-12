using SpellMineVoxel.Enemies;
using UnityEngine;

public class FireBallEffect : MonoBehaviour
{
    public float Lifetime = 10f;

    [SerializeField] private LayerMask destroyableLayers;
    [SerializeField] private bool manualDetonation;

    Explosion explosion;
    ExplosionParticles explosionParticles;
    private Rigidbody body;
    private SphereCollider projectileCollider;

    private bool isExploding = false;

    private void Awake()
    {
        destroyableLayers |= 1 << CombatLayers.Enemy;
        explosionParticles = GetComponent<ExplosionParticles>();
        explosion = GetComponent<Explosion>();
        body = GetComponent<Rigidbody>();
        projectileCollider = GetComponent<SphereCollider>();
    }
    private void OnCollisionEnter(Collision collision)
    {
        if (manualDetonation || ((1 << collision.gameObject.layer) & destroyableLayers) == 0 || collision.contactCount == 0) return;

        ExplodeAndDestroy(collision.GetContact(0).point, true);
    }
    private void FixedUpdate()
    {
        if (manualDetonation || isExploding) return;

        Lifetime -= Time.fixedDeltaTime;
        if (Lifetime < 0)
        {
            ExplodeAndDestroy(transform.position, false);
            return;
        }

        if (body == null || body.isKinematic || projectileCollider == null) return;

        float timestep = Time.fixedDeltaTime;
        Vector3 velocity = body.linearVelocity;
        if (body.useGravity)
            velocity += Physics.gravity * timestep;
        velocity *= Mathf.Max(0f, 1f - body.linearDamping * timestep);
        Vector3 travel = Vector3.ClampMagnitude(velocity, body.maxLinearVelocity) * timestep;
        Vector3 center = body.position + body.rotation * Vector3.Scale(projectileCollider.center, transform.lossyScale);
        if (TrySweep(center, travel, out var hit))
            ExplodeAndDestroy(hit.point, true);
    }

    internal bool TryGetLaunchImpact(Vector3 launchOrigin, out RaycastHit hit)
    {
        hit = default;
        if (manualDetonation || projectileCollider == null) return false;

        Vector3 travel = transform.TransformPoint(projectileCollider.center) - launchOrigin;
        bool swept = TrySweep(launchOrigin, travel, out hit);

        // A sphere cast skips a collider that already overlaps its start sphere.
        float rayDistance = swept ? hit.distance : travel.magnitude;
        if (Physics.Raycast(launchOrigin, travel.normalized, out var directHit, rayDistance, destroyableLayers, QueryTriggerInteraction.Ignore))
        {
            hit = directHit;
            return true;
        }

        return swept;
    }

    private bool TrySweep(Vector3 center, Vector3 travel, out RaycastHit hit)
    {
        hit = default;
        float distance = travel.magnitude;
        if (!projectileCollider.enabled || distance <= Mathf.Epsilon) return false;

        Vector3 scale = transform.lossyScale;
        float maxScale = Mathf.Max(Mathf.Abs(scale.x), Mathf.Max(Mathf.Abs(scale.y), Mathf.Abs(scale.z)));
        float radius = projectileCollider.radius * maxScale;
        return Physics.SphereCast(center, radius, travel / distance, out hit, distance, destroyableLayers, QueryTriggerInteraction.Ignore);
    }

    public void ExplodeAndDestroy(Vector3 point, bool emitShards)
    {
        if (isExploding) return;
        isExploding = true;

        explosion.ExplodeAt(point);
        explosionParticles.CreateBoomParticle(point, emitShards);
        Destroy(gameObject);
    }
}
