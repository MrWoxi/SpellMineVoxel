using System;
using System.Collections.Generic;
using UnityEngine;

[DefaultExecutionOrder(-200)]
public partial class PlayerStats : MonoBehaviour
{
    private const float DefaultMaxHp = 100f;
    private const float DefaultMaxMana = 100f;
    private const float DefaultManaRegenPerSecond = 5f;
    private const float DefaultManaRegenDelay = 1f;
    private const float DefaultFlightSpeed = 6f;
    private const float DefaultMaxFlightStamina = 100f;
    private const float DefaultFlightStaminaDrainPerSecond = 25f;
    private const float DefaultFlightStaminaRegenPerSecond = 10f;
    private const float DefaultSpeedAttackInSecond = 1f;
    private const float DefaultRadiusAttack = 2f;
    private const float DefaultSpeedBulletInSecond = 15f;
    private const float DefaultMoveSpeedMultiplier = 1f;

    public static Transform PlayerTransform;
    public static PlayerStats MainPlayerStats;

    public event Action<float, float> HpUpdate;
    public event Action<float, float> ManaUpdate;
    public event Action<float, float> FlightStaminaUpdate;
    public event Action IsDied;
    public event Action<int> CountCoinsUpdate;
    public event Action BlockCountsChanged;

    [SerializeField] private float currentHp = DefaultMaxHp;
    [SerializeField] private float maxHp = DefaultMaxHp;
    [SerializeField] private float currentMana = DefaultMaxMana;
    [SerializeField] private float maxMana = DefaultMaxMana;
    [SerializeField, Min(0f)] private float manaRegenPerSecond = DefaultManaRegenPerSecond;
    [SerializeField, Min(0f)] private float manaRegenDelay = DefaultManaRegenDelay;
    [SerializeField, Min(0f)] private float flightSpeed = DefaultFlightSpeed;
    [SerializeField, Min(0f)] private float currentFlightStamina = DefaultMaxFlightStamina;
    [SerializeField, Min(0f)] private float maxFlightStamina = DefaultMaxFlightStamina;
    [SerializeField, Min(0f)] private float flightStaminaDrainPerSecond = DefaultFlightStaminaDrainPerSecond;
    [SerializeField, Min(0f)] private float flightStaminaRegenPerSecond = DefaultFlightStaminaRegenPerSecond;
    [SerializeField] private float speedAttackInSecond = DefaultSpeedAttackInSecond;
    [SerializeField] private float radiusAttack = DefaultRadiusAttack;
    [SerializeField] private float speedBulletInSecond = DefaultSpeedBulletInSecond;
    [SerializeField, Min(0f)] private float moveSpeedMultiplier = DefaultMoveSpeedMultiplier;
    [SerializeField] private int sumCoins;

    private double manaRegenResumesAt;
    private readonly Dictionary<BlockType, int> blockCounts = new Dictionary<BlockType, int>();
    private readonly List<PlayerGrave> graves = new();
    internal int LifeVersion { get; private set; }

    public int GetBlockCount(BlockType type) => blockCounts.TryGetValue(type, out int count) ? count : 0;

    public int SumCoins
    {
        get => sumCoins;
        set
        {
            sumCoins = value;
            CountCoinsUpdate?.Invoke(sumCoins);
        }
    }

    internal bool TryGetSaleBalance(BlockType type, int amount, out int balance)
    {
        balance = sumCoins;
        int price = Workshop.GetUnitPrice(type);
        if (!isActiveAndEnabled || currentHp <= 0f || sumCoins < 0 || price <= 0 ||
            amount <= 0 || amount > GetBlockCount(type)) return false;

        long nextCoins = sumCoins + (long)amount * price;
        if (nextCoins > int.MaxValue) return false;
        balance = (int)nextCoins;
        return true;
    }

    internal bool TrySellBlocks(BlockType type, int amount)
    {
        if (!TryGetSaleBalance(type, amount, out int balance)) return false;

        blockCounts[type] = GetBlockCount(type) - amount;
        sumCoins = balance;
        BlockCountsChanged?.Invoke();
        CountCoinsUpdate?.Invoke(sumCoins);
        return true;
    }

    internal bool CanSpendResources(int coins, IReadOnlyDictionary<BlockType, int> materials)
    {
        if (coins < 0 || coins > sumCoins) return false;
        if (materials == null) return true;

        foreach (var entry in materials)
        {
            if (entry.Value < 0 || entry.Value > GetBlockCount(entry.Key)) return false;
        }

        return true;
    }

    internal bool TrySpendResources(int coins, IReadOnlyDictionary<BlockType, int> materials, Action onCommitted)
    {
        if (!CanSpendResources(coins, materials)) return false;

        bool materialsChanged = false;
        if (materials != null)
        {
            foreach (var entry in materials)
            {
                if (entry.Value == 0) continue;

                blockCounts[entry.Key] = GetBlockCount(entry.Key) - entry.Value;
                materialsChanged = true;
            }
        }

        sumCoins -= coins;
        onCommitted?.Invoke();
        if (materialsChanged) BlockCountsChanged?.Invoke();
        if (coins > 0) CountCoinsUpdate?.Invoke(sumCoins);
        return true;
    }

    public float Hp
    {
        get => currentHp;
        set
        {
            if (!float.IsFinite(value)) return;

            float nextHp = Mathf.Clamp(value, 0f, maxHp);
            if (nextHp == currentHp) return;

            bool died = currentHp > 0f && nextHp == 0f;
            currentHp = nextHp;
            if (died) DropCarriedOreAndCoins();
            HpUpdate?.Invoke(currentHp, maxHp);
            if (died) IsDied?.Invoke();
        }
    }

    public float MaxHp
    {
        get => maxHp;
        set
        {
            if (!IsPositive(value) || value == maxHp) return;

            maxHp = value;
            currentHp = Mathf.Min(currentHp, maxHp);
            HpUpdate?.Invoke(currentHp, maxHp);
        }
    }

    public float Mana
    {
        get => currentMana;
        set
        {
            if (!float.IsFinite(value)) return;

            float nextMana = Mathf.Clamp(value, 0f, maxMana);
            if (nextMana < currentMana) PostponeManaRegen();
            SetMana(nextMana);
        }
    }

    public float MaxMana
    {
        get => maxMana;
        set
        {
            if (!IsPositive(value) || value == maxMana) return;

            maxMana = value;
            currentMana = Mathf.Min(currentMana, maxMana);
            ManaUpdate?.Invoke(currentMana, maxMana);
        }
    }

    public float ManaRegenPerSecond
    {
        get => manaRegenPerSecond;
        set { if (IsNonNegative(value)) manaRegenPerSecond = value; }
    }

    public float ManaRegenDelay
    {
        get => manaRegenDelay;
        set { if (IsNonNegative(value)) manaRegenDelay = value; }
    }

    public float FlightSpeed
    {
        get => flightSpeed;
        set { if (IsPositive(value)) flightSpeed = value; }
    }

    public float FlightStamina => currentFlightStamina;

    public float MaxFlightStamina
    {
        get => maxFlightStamina;
        set
        {
            if (!IsPositive(value) || value == maxFlightStamina) return;

            maxFlightStamina = value;
            currentFlightStamina = Mathf.Min(currentFlightStamina, maxFlightStamina);
            FlightStaminaUpdate?.Invoke(currentFlightStamina, maxFlightStamina);
        }
    }

    public float FlightStaminaDrainPerSecond
    {
        get => flightStaminaDrainPerSecond;
        set { if (IsPositive(value)) flightStaminaDrainPerSecond = value; }
    }

    public float FlightStaminaRegenPerSecond
    {
        get => flightStaminaRegenPerSecond;
        set { if (IsNonNegative(value)) flightStaminaRegenPerSecond = value; }
    }

    internal float ConsumeFlightStamina(float seconds)
    {
        if (!IsPositive(seconds) || currentFlightStamina <= 0f) return 0f;

        float spent = Mathf.Min(currentFlightStamina, flightStaminaDrainPerSecond * seconds);
        SetFlightStamina(currentFlightStamina - spent);
        return spent / flightStaminaDrainPerSecond;
    }

    internal void RecoverFlightStamina(float seconds)
    {
        if (!IsPositive(seconds)) return;
        SetFlightStamina(Mathf.Min(maxFlightStamina, currentFlightStamina + flightStaminaRegenPerSecond * seconds));
    }

    public float SpeedAttackInSecond
    {
        get => speedAttackInSecond;
        set { if (IsPositive(value)) speedAttackInSecond = value; }
    }

    public float RadiusAttack
    {
        get => radiusAttack;
        set { if (IsPositive(value)) radiusAttack = value; }
    }

    public float SpeedBulletInSecond
    {
        get => speedBulletInSecond;
        set { if (IsPositive(value)) speedBulletInSecond = value; }
    }

    public float MoveSpeedMultiplier
    {
        get => moveSpeedMultiplier;
        set { if (IsNonNegative(value)) moveSpeedMultiplier = value; }
    }

    public bool CanSpendMana(float amount) => IsNonNegative(amount) && amount <= currentMana;

    public bool TrySpendMana(float amount)
    {
        if (!CanSpendMana(amount)) return false;
        if (amount == 0f) return true;

        PostponeManaRegen();
        SetMana(currentMana - amount);
        return true;
    }

    public void RestoreMana(float amount)
    {
        if (IsPositive(amount)) SetMana(Mathf.Min(maxMana, currentMana + amount));
    }

    private void Awake()
    {
        InitializeResource(ref currentHp, ref maxHp, DefaultMaxHp);
        InitializeResource(ref currentMana, ref maxMana, DefaultMaxMana);
        InitializeResource(ref currentFlightStamina, ref maxFlightStamina, DefaultMaxFlightStamina);
        if (!IsNonNegative(manaRegenPerSecond)) manaRegenPerSecond = DefaultManaRegenPerSecond;
        if (!IsNonNegative(manaRegenDelay)) manaRegenDelay = DefaultManaRegenDelay;
        if (!IsPositive(flightSpeed)) flightSpeed = DefaultFlightSpeed;
        if (!IsPositive(flightStaminaDrainPerSecond)) flightStaminaDrainPerSecond = DefaultFlightStaminaDrainPerSecond;
        if (!IsNonNegative(flightStaminaRegenPerSecond)) flightStaminaRegenPerSecond = DefaultFlightStaminaRegenPerSecond;
        if (!IsPositive(speedAttackInSecond)) speedAttackInSecond = DefaultSpeedAttackInSecond;
        if (!IsPositive(radiusAttack)) radiusAttack = DefaultRadiusAttack;
        if (!IsPositive(speedBulletInSecond)) speedBulletInSecond = DefaultSpeedBulletInSecond;
        if (!IsNonNegative(moveSpeedMultiplier)) moveSpeedMultiplier = DefaultMoveSpeedMultiplier;

        MainPlayerStats = this;
        PlayerTransform = transform;
    }

    private void Update()
    {
        if (currentMana >= maxMana || manaRegenPerSecond == 0f) return;

        // A frame that crosses the delay contributes only the time after it.
        double regenTime = Math.Min(Time.deltaTime, Time.timeAsDouble - manaRegenResumesAt);
        if (regenTime > 0d)
        {
            float recovery = (float)Math.Min(maxMana, manaRegenPerSecond * regenTime);
            RestoreMana(recovery);
        }
    }

    private void OnDestroy()
    {
        foreach (var grave in graves)
            if (grave != null) Destroy(grave.gameObject);
        if (MainPlayerStats != this) return;

        MainPlayerStats = null;
        PlayerTransform = null;
    }

    private void DropCarriedOreAndCoins()
    {
        LifeVersion++;
        var ores = new Dictionary<BlockType, int>();
        foreach (BlockType type in Workshop.OreTypes)
            if (blockCounts.Remove(type, out int count) && count > 0)
                ores.Add(type, count);
        int coins = sumCoins;
        sumCoins = 0;
        if (ores.Count > 0 || coins > 0)
            graves.Add(PlayerGrave.Create(transform.position, transform.rotation, ores, coins));
        if (ores.Count > 0) BlockCountsChanged?.Invoke();
        if (coins != 0) CountCoinsUpdate?.Invoke(sumCoins);
    }

    internal PlayerGrave NearestGrave()
    {
        if (!isActiveAndEnabled || currentHp <= 0f || Time.timeScale <= 0f) return null;
        PlayerGrave nearest = null;
        float best = 3f * 3f;
        Vector3 origin = transform.position;
        foreach (var grave in graves)
        {
            if (grave == null || !grave.isActiveAndEnabled) continue;
            Vector3 center = grave.transform.position + Vector3.up * 0.6f;
            float distance = (center - origin).sqrMagnitude;
            if (distance > best || Physics.Linecast(origin, center, 1, QueryTriggerInteraction.Ignore)) continue;
            nearest = grave;
            best = distance;
        }
        return nearest;
    }

    public bool TryRecoverGrave()
    {
        var grave = NearestGrave();
        if (grave == null || sumCoins > int.MaxValue - grave.Coins) return false;
        foreach (var entry in grave.Ores)
            if (GetBlockCount(entry.Key) > int.MaxValue - entry.Value) return false;

        // Consume the grave before notifying listeners. Recovery must not reroll mining bonuses.
        graves.Remove(grave);
        grave.gameObject.SetActive(false);
        Destroy(grave.gameObject);
        foreach (var entry in grave.Ores)
            blockCounts[entry.Key] = GetBlockCount(entry.Key) + entry.Value;
        sumCoins += grave.Coins;
        if (grave.Ores.Count > 0) BlockCountsChanged?.Invoke();
        if (grave.Coins > 0) CountCoinsUpdate?.Invoke(sumCoins);
        return true;
    }

    internal bool CanReceiveMiningRewards(int lifeVersion) =>
        isActiveAndEnabled && currentHp > 0f && lifeVersion == LifeVersion;

    internal void AddMinedBlocks(IReadOnlyDictionary<BlockType, int> minedBlocks, int lifeVersion, float impactY)
    {
        if (!CanReceiveMiningRewards(lifeVersion)) return;

        ApplyAstralMiningRewards(minedBlocks, impactY);
        BlockCountsChanged?.Invoke();
    }

    private void PostponeManaRegen() => manaRegenResumesAt = Time.timeAsDouble + manaRegenDelay;

    private void SetMana(float value)
    {
        if (value == currentMana) return;

        currentMana = value;
        ManaUpdate?.Invoke(currentMana, maxMana);
    }

    private void SetFlightStamina(float value)
    {
        if (value == currentFlightStamina) return;
        currentFlightStamina = value;
        FlightStaminaUpdate?.Invoke(currentFlightStamina, maxFlightStamina);
    }

    private static void InitializeResource(ref float current, ref float maximum, float defaultMaximum)
    {
        if (!IsPositive(maximum))
        {
            maximum = defaultMaximum;
            // The original scene stored zero for both health values.
            if (current == 0f) current = maximum;
        }

        current = float.IsFinite(current) ? Mathf.Clamp(current, 0f, maximum) : maximum;
    }

    private static bool IsPositive(float value) => float.IsFinite(value) && value > 0f;

    private static bool IsNonNegative(float value) => float.IsFinite(value) && value >= 0f;
}
