using System;
using UnityEngine;

[CreateAssetMenu(fileName = "UpgradeData", menuName = "Scriptable Objects/UpgradeData")]
public class UpgradeData : ScriptableObject
{
    public string Id;
    public string Title;
    [TextArea] public string Description;
    public int SortOrder;
    [Min(0)] public int CoinCost;
    public UpgradeResourceCost[] Resources = Array.Empty<UpgradeResourceCost>();
    public UpgradeData[] Prerequisites = Array.Empty<UpgradeData>();

    public StatTypes StatType;
    public float AddUpgrade = 0;
    public float MultiplierUpgrade = 1;
    [HideInInspector] public float AddCost = 0;
    [HideInInspector] public float MultiplierCost = 1;
}

[Serializable]
public struct UpgradeResourceCost
{
    public BlockType Type;
    [Min(1)] public int Amount;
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
    ManaRegenPerSecond,
    MoveSpeedMultiplier,
}
