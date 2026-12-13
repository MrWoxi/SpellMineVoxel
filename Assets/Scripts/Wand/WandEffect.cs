using UnityEngine;

public class WandEffect : MonoBehaviour
{
    public Camera mainCamera;
    public Transform muzzle;
    [SerializeField] protected PlayerStats playerStats;

    public double NextLeftShotTime { get; protected set; }
    public double LeftShotInterval => 1.0 / (playerStats != null ? playerStats.SpeedAttackInSecond : 1f);

    protected virtual void Awake()
    {
        if (playerStats == null)
            playerStats = GetComponentInParent<PlayerStats>();

        if (mainCamera == null)
        {
            mainCamera = Camera.main;
        }

        if (muzzle == null)
        {
            muzzle = transform;
        }
    }

    public bool CanUseLeft() => Time.timeAsDouble >= NextLeftShotTime && CanPrepareLeft();

    public virtual bool CanPrepareLeft() => isActiveAndEnabled;

    public virtual bool TryEffectLeft()
    {
        if (!CanUseLeft()) return false;
        NextLeftShotTime = Time.timeAsDouble + LeftShotInterval;
        EffectLeft();
        return true;
    }

    public virtual void EffectLeft()
    {
        Debug.Log("Базовый эффект ЛКМ");
    }
}
