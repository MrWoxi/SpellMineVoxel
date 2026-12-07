using UnityEngine;

public class WandEffect : MonoBehaviour
{
    public Camera mainCamera;
    public Transform muzzle;

    private void Awake()
    {
        if (mainCamera == null)
        {
            mainCamera = Camera.main;
        }

        if (muzzle == null)
        {
            muzzle = transform;
        }
    }
    public virtual void EffectLeft()
    {
        Debug.Log("Базовый эффект ЛКМ");
    }

    public virtual void EffectRight()
    {
        Debug.Log("Базовый эффект ПКМ");
    }
}
