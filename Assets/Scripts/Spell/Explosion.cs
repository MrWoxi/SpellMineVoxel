using UnityEngine;

public class Explosion : MonoBehaviour
{
    public FireBallData data;
    public ChunkManager MainChunkManager;

    protected virtual void Awake()
    {
        data = GetComponent<FireBallData>();
        if (MainChunkManager != null) return;

        GameObject rootObject = GameObject.Find("/ChunkManagerObject");
        if (rootObject != null) MainChunkManager = rootObject.GetComponent<ChunkManager>();
    }
    public virtual void Explode()
    {
    }
    public virtual void Explode(Vector3 point) => Explode();
    internal virtual bool TryExplodeForRicochet(Vector3 point) => false;
    private void OnDrawGizmosSelected()
    {
        if (data != null) Gizmos.DrawWireSphere(transform.position, data.Radius);
    }
}
