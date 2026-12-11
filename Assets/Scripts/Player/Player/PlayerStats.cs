using System;
using System.Collections.Generic;
using UnityEngine;

[DefaultExecutionOrder(-200)]
public class PlayerStats : MonoBehaviour
{

    public static Transform PlayerTransform;
    public static PlayerStats MainPlayerStats;

    public event Action<float, float> HpUpdate;
    public event Action IsDied;
    public event Action UpdateCost;

    public event Action<int> CountCoinsUpdate;

    private Dictionary<StatTypes, (Func<float>get, Action<float> set)> Stats = new();
    private Dictionary<StatTypes, int> CostStats = new();


    [SerializeField] private float currentHp = 100;
    [SerializeField] private float maxHp = 100;
    [SerializeField] private float magicArmor = 0;
    [SerializeField] private float physicArmor = 0;
    [SerializeField] private float damage = 10;
    [SerializeField] private float speedAttackInSecond = 1;
    [SerializeField] private float radiusAttack = 3;
    [SerializeField] private float speedBulletInSecond = 5;
    [SerializeField] private float multiplierShot = 1;
    [SerializeField] private float chanceMultiShot = 1;
    [SerializeField] private int sumCoins = 0;

    public int SumCoins
    {
        get => sumCoins; set
        {

            sumCoins = value; CountCoinsUpdate?.Invoke(SumCoins);
        }
    }

    public float Hp { get => currentHp; set
        {
            if (value <= 0)
            {
                currentHp = 0;
                IsDied?.Invoke();
            }
            else if (value >= MaxHp)
            {
                currentHp = MaxHp;
            }
            else
            {
                currentHp = value;
            }
            HpUpdate?.Invoke(Hp, MaxHp);
        }
    }
    public float MaxHp { get => maxHp; set { maxHp = value; HpUpdate?.Invoke(Hp, MaxHp); }}
    public float MagicArmor { get => magicArmor; set => magicArmor = value; }
    public float PhysicArmor { get => physicArmor; set => physicArmor = value; }
    public float Damage { get => damage; set => damage = value; }
    public float SpeedAttackInSecond { get => speedAttackInSecond; set => speedAttackInSecond = value; }
    public float RadiusAttack { get => radiusAttack; set => radiusAttack = value; }
    public float SpeedBulletInSecond { get => speedBulletInSecond; set => speedBulletInSecond = value; }
    public float MultiShot{ get => multiplierShot; set => multiplierShot = value; }
    public float ChanceMultiShot { get => chanceMultiShot; set => chanceMultiShot = value; }



    private void OnEnable()
    {
        ChunkManager.Main.DestroedBlocks += AddCoins;
    }
    private void OnDisable()
    {
        ChunkManager.Main.DestroedBlocks -= AddCoins;
    }

    private void Awake()
    {
        PlayerTransform = transform;
        MainPlayerStats = this;
    }

    private void Start()
    {
        Stats[StatTypes.MaxHp] = (() => MaxHp, v => MaxHp = v);
        Stats[StatTypes.MagicArmor] = (() => MagicArmor, v => MagicArmor = v);
        Stats[StatTypes.PhysicArmor] = (() => PhysicArmor, v => PhysicArmor = v);
        Stats[StatTypes.Damage] = (() => Damage, v => Damage = v);
        Stats[StatTypes.SpeedAttackInSecond] = (() => SpeedAttackInSecond, v => SpeedAttackInSecond = v);
        Stats[StatTypes.RadiusAttack] = (() => RadiusAttack, v => RadiusAttack = v);
        Stats[StatTypes.SpeedBulletInSecond] = (() => SpeedBulletInSecond, v => SpeedBulletInSecond = v);
        Stats[StatTypes.MultiShot] = (() => MultiShot, v => MultiShot = v);
        Stats[StatTypes.ChanceMultiShot] = (() => ChanceMultiShot, v => ChanceMultiShot = v);

        foreach(StatTypes t in  Stats.Keys)
        {
            CostStats[t] = 1;
        }

        CountCoinsUpdate?.Invoke(SumCoins);
        HpUpdate?.Invoke(Hp, MaxHp);
    }

    private void OnDrawGizmos()
    {
        Gizmos.color = Color.white;
        Gizmos.DrawWireSphere(Vector3.zero,RadiusAttack);
    }

    private void AddCoins(int count) 
    {
        SumCoins += count;
    }


}

