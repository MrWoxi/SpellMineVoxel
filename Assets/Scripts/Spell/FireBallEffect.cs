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
    FireBallData data;
    Rigidbody body;
    SphereCollider sphere;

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
        sphere = GetComponent<SphereCollider>();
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
            float radius = sphere.bounds.extents.x;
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
        }
    }

    public void ExplodeAndDestroy(Vector3 point, bool emitShards)
    {
        if (isExploding) return;
        isExploding = true;
        TrackDistance();
        firstImpact = null;
        if (sphere != null) sphere.enabled = false;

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
