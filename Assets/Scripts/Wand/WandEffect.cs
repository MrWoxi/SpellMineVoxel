using UnityEngine;

public class WandEffect : MonoBehaviour
{
    public Camera mainCamera;
    public Transform muzzle;

    protected virtual void Awake()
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
    public virtual bool CanUseLeft() => true;

    public virtual bool TryEffectLeft()
    {
        EffectLeft();
        return true;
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
