using UnityEngine;

public class WandEffect : MonoBehaviour
{
    public Camera mainCamera;
    public Transform muzzle;
    [SerializeField] protected PlayerStats playerStats;
    [SerializeField, Min(1f)] private float rightCastRateMultiplier = 1.5f;

    public double NextLeftShotTime { get; protected set; }
    public double NextRightShotTime { get; protected set; }
    public double LeftShotInterval => 1.0 / (playerStats != null ? playerStats.SpeedAttackInSecond : 1f);
    public double RightShotInterval => LeftShotInterval / rightCastRateMultiplier;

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
    public bool CanUseRight() => Time.timeAsDouble >= NextRightShotTime && CanPrepareRight();

    public virtual bool CanPrepareLeft() => isActiveAndEnabled;
    public virtual bool CanPrepareRight() => isActiveAndEnabled;

    public virtual bool TryEffectLeft()
    {
        if (!CanUseLeft()) return false;
        NextLeftShotTime = Time.timeAsDouble + LeftShotInterval;
        EffectLeft();
        return true;
    }

    public virtual bool TryEffectRight()
    {
        if (!CanUseRight()) return false;
        NextRightShotTime = Time.timeAsDouble + RightShotInterval;
        EffectRight();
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
