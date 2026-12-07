using UnityEngine;

public class BuildFireBallEffect : MonoBehaviour
{
    public float Lifetime = 10f;

    [SerializeField] private LayerMask destroyableLayers;

    ExplosionBuild explosion;
    ExplosionParticles explosionParticles;

    private bool isExploding = false;

    private void Awake()
    {
        explosionParticles = GetComponent<ExplosionParticles>();
        explosion = GetComponent<ExplosionBuild>();
    }
    private void OnCollisionEnter(Collision collision)
    {
        if (((1 << collision.gameObject.layer) & destroyableLayers) == 0) return;
        ExplodeAndDestroy(collision.contacts[0].point, true);
    }
    private void FixedUpdate()
    {
        Lifetime -= Time.fixedDeltaTime;
        if (Lifetime < 0)
        {
            ExplodeAndDestroy(transform.position, true);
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
