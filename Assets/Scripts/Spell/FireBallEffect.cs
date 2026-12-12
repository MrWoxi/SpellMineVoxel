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

    private bool isExploding = false;

    private void Awake()
    {
        explosionParticles = GetComponent<ExplosionParticles>();
        explosion = GetComponent<Explosion>();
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
        if (manualDetonation) return;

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

        explosion.Explode(point);
        explosionParticles.CreateBoomParticle(point, emitShards);
        Destroy(gameObject);
    }
}
