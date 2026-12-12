using SpellMineVoxel.Enemies;
using UnityEngine;

public class FireBallEffect : MonoBehaviour
{
    public float Lifetime = 10f;

    [SerializeField] private LayerMask destroyableLayers;
    [SerializeField] private bool manualDetonation;

    Explosion explosion;
    ExplosionParticles explosionParticles;

    private bool isExploding = false;

    private void Awake()
    {
        destroyableLayers |= 1 << CombatLayers.Enemy;
        explosionParticles = GetComponent<ExplosionParticles>();
        explosion = GetComponent<Explosion>();
    }
    private void OnCollisionEnter(Collision collision)
    {
        if (manualDetonation || ((1 << collision.gameObject.layer) & destroyableLayers) == 0) return;

        ExplodeAndDestroy(collision.contacts[0].point, true);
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

        explosion.Explode();
        explosionParticles.CreateBoomParticle(point, emitShards);
        Destroy(gameObject);
    }
}
