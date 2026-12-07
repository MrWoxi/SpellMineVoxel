using System.Collections.Generic;
using UnityEngine;

public class WandEffectDestroyed : WandEffect
{
    [SerializeField] GameObject fireBallPrefab;
    [SerializeField] float forwardOffset = 1f;

    FireBallData fireBallData;
    readonly List<FireBallEffect> activeFireBalls = new List<FireBallEffect>();

    public override void EffectLeft()
    {
        Ray ray = mainCamera.ScreenPointToRay(new Vector3(Screen.width / 2, Screen.height / 2, 0));

        Vector3 aimPoint = ray.origin + ray.direction * 100f;
        if (Physics.Raycast(ray, out RaycastHit hit, 100f))
            aimPoint = hit.point;

        Vector3 spawnPosition = muzzle.position + muzzle.forward * forwardOffset;
        Vector3 shootDirection = (aimPoint - spawnPosition).normalized;

        GameObject fireBall = Instantiate(fireBallPrefab, spawnPosition, Quaternion.LookRotation(shootDirection));
        fireBallData = fireBall.GetComponent<FireBallData>();
        activeFireBalls.Add(fireBall.GetComponent<FireBallEffect>());

        Vector3 direction = ray.direction.normalized;
        fireBall.GetComponent<Rigidbody>().linearVelocity = direction * fireBallData.Speed;
    }

    public override void EffectRight()
    {
        for (int i = 0; i < activeFireBalls.Count; i++)
        {
            if (activeFireBalls[i] != null)
            {
                activeFireBalls[i].ExplodeAndDestroy(activeFireBalls[i].transform.position, false);
            }
        }
        activeFireBalls.Clear();
    }
}
