using SpellMineVoxel.Enemies;
using UnityEngine;

public class FireBallEffect : MonoBehaviour
{
    internal const float ContactOffset = 0.02f;
    public float Lifetime = 10f;

    [SerializeField] private LayerMask destroyableLayers;
    [SerializeField] private bool manualDetonation;
    internal int ImpactMask => destroyableLayers.value | (1 << CombatLayers.Enemy);

    Explosion explosion;
    ExplosionParticles explosionParticles;
    private Rigidbody body;
    private SphereCollider projectileCollider;

    private bool isExploding = false;

    private void Awake()
    {
        explosionParticles = GetComponent<ExplosionParticles>();
        explosion = GetComponent<Explosion>();
        body = GetComponent<Rigidbody>();
        projectileCollider = GetComponent<SphereCollider>();
    }
    private void OnCollisionEnter(Collision collision)
    {
        if (manualDetonation || ((1 << collision.gameObject.layer) & ImpactMask) == 0 ||
            collision.contactCount == 0) return;

        ContactPoint contact = collision.GetContact(0);
        ExplodeAndDestroy(contact.point + contact.normal * ContactOffset, true);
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
            ExplodeAndDestroy(hit.point + hit.normal * ContactOffset, true);
    }

    private bool TrySweep(Vector3 center, Vector3 travel, out RaycastHit hit)
    {
        hit = default;
        float distance = travel.magnitude;
        if (!projectileCollider.enabled || distance <= Mathf.Epsilon) return false;

        Vector3 scale = transform.lossyScale;
        float maxScale = Mathf.Max(Mathf.Abs(scale.x), Mathf.Max(Mathf.Abs(scale.y), Mathf.Abs(scale.z)));
        float radius = projectileCollider.radius * maxScale;
        return Physics.SphereCast(center, radius, travel / distance, out hit, distance, ImpactMask, QueryTriggerInteraction.Ignore);
    }

    public void ExplodeAndDestroy(Vector3 point, bool emitShards)
    {
        if (isExploding) return;
        isExploding = true;

        explosion.Explode(point);
        explosionParticles.CreateBoomParticle(point, emitShards);
        Destroy(gameObject);
    }
}
