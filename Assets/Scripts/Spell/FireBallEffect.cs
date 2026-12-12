using System;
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
    private FireBallData data;
    private Rigidbody body;
    private SphereCollider projectileCollider;

    private bool isExploding;
    private float baseRadius;
    private float accelerationStep;
    private float distanceTravelled;
    private Vector3 previousPosition;
    private Vector3 incomingVelocity;
    private int bouncesRemaining;
    private double lastRicochetTime = double.NegativeInfinity;
    private Action<Vector3, Vector3, float> firstImpact;
    private PlayerStats caster;
    private int castingLife;

    private void Awake()
    {
        explosionParticles = GetComponent<ExplosionParticles>();
        explosion = GetComponent<Explosion>();
        data = GetComponent<FireBallData>();
        body = GetComponent<Rigidbody>();
        projectileCollider = GetComponent<SphereCollider>();
    }

    internal void ConfigureAstral(float accelerationStep, int ricochets, Vector3 velocity,
        PlayerStats owner, Action<Vector3, Vector3, float> onFirstImpact)
    {
        baseRadius = data.Radius;
        this.accelerationStep = accelerationStep;
        bouncesRemaining = ricochets;
        incomingVelocity = velocity;
        previousPosition = body.position;
        caster = owner;
        castingLife = owner != null ? owner.LifeVersion : 0;
        firstImpact = onFirstImpact;
    }

    private void OnCollisionEnter(Collision collision)
    {
        if (manualDetonation || Time.fixedTimeAsDouble == lastRicochetTime ||
            ((1 << collision.gameObject.layer) & ImpactMask) == 0 ||
            collision.contactCount == 0) return;

        ContactPoint contact = collision.GetContact(0);
        HitSurface(contact.point, contact.normal);
    }

    internal void HitSurface(Vector3 surface, Vector3 normal)
    {
        if (isExploding) return;
        TrackDistance();
        float impactRadius = data.Radius;
        Vector3 point = surface + normal * ContactOffset;
        var onImpact = firstImpact;
        firstImpact = null;
        if (bouncesRemaining > 0 && caster != null && caster.Hp > 0f && caster.LifeVersion == castingLife &&
            explosion is ExplosionDestroyed blast && normal.sqrMagnitude > 0.5f &&
            Vector3.Dot(incomingVelocity, normal) < -0.01f)
        {
            bouncesRemaining--;
            lastRicochetTime = Time.fixedTimeAsDouble;
            Vector3 reflected = Vector3.Reflect(incomingVelocity, normal);
            blast.Explode(point);
            explosionParticles.CreateBoomParticle(point, true);
            blast.PrepareNextBounce();
            float radius = projectileCollider.bounds.extents.x;
            body.position = surface + normal * (radius + 2f * ContactOffset);
            body.rotation = Quaternion.LookRotation(reflected);
            body.linearVelocity = reflected;
            incomingVelocity = reflected;
            previousPosition = body.position;
        }
        else
        {
            ExplodeAndDestroy(point, true);
        }
        onImpact?.Invoke(point, normal, impactRadius);
    }

    private void FixedUpdate()
    {
        if (manualDetonation || isExploding) return;

        if (bouncesRemaining > 0) incomingVelocity = body.linearVelocity;
        TrackDistance();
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
            HitSurface(hit.point, hit.normal);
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
        TrackDistance();
        firstImpact = null;
        if (projectileCollider != null) projectileCollider.enabled = false;

        explosion.Explode(point);
        explosionParticles.CreateBoomParticle(point, emitShards);
        Destroy(gameObject);
    }

    private void TrackDistance()
    {
        if (accelerationStep <= 0f) return;
        distanceTravelled += Vector3.Distance(previousPosition, body.position);
        previousPosition = body.position;
        data.Radius = baseRadius + Mathf.Min(5, Mathf.FloorToInt(distanceTravelled / accelerationStep));
    }
}
