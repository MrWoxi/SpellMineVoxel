using UnityEngine;

public class Explosion : MonoBehaviour
{
    public FireBallData data;
    public ChunkManager MainChunkManager;

    private void Awake()
    {
        data = GetComponent<FireBallData>();
        GameObject rootObject = GameObject.Find("/ChunkManagerObject");
        MainChunkManager = rootObject.GetComponent<ChunkManager>();
    }
    public virtual void Explode()
    {
    }
    private void OnDrawGizmosSelected()
    {
        Gizmos.DrawWireSphere(transform.position, data.Radius);
    }
}
