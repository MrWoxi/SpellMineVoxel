using UnityEngine;

public class DestroyAfterTime : MonoBehaviour
{
    public float Lifetime = 10;

    private float elapsed = 0;

    private void FixedUpdate()
    {
        elapsed += Time.fixedDeltaTime;
        if (elapsed > Lifetime) { Destroy(gameObject); }
    }
}
