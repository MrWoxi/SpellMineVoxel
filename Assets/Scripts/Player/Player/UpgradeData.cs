using UnityEngine;

[CreateAssetMenu(fileName = "UpgradeData", menuName = "Scriptable Objects/UpgradeData")]
public class UpgradeData : ScriptableObject
{
    public StatTypes StatType;
    public float AddUpgrade = 0;
    public float MultiplierUpgrade = 1;
    public float AddCost = 0;
    public float MultiplierCost = 1;
}


public enum StatTypes
{
    MaxHp,
    MagicArmor,
    PhysicArmor,
    Damage,
    SpeedAttackInSecond,
    RadiusAttack,
    SpeedBulletInSecond,
    MultiShot,
    ChanceMultiShot,
    coinsForWave,
    MultiplierCoinsForWave,
    MultiplierCoinsForEnemy,
    CoinsForWave,
}