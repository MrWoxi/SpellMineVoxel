using System;
using System.Collections.Generic;
using UnityEngine;

[DefaultExecutionOrder(-200)]
public partial class PlayerStats : MonoBehaviour
{
    private const float DefaultMaxHp = 100f;
    private const float DefaultMaxMana = 100f;
    private const float DefaultManaRegenPerSecond = 8f;
    private const float DefaultManaRegenDelay = 0.75f;
    private const float DefaultFlightSpeed = 11f;
    private const float DefaultMaxFlightStamina = 40f;
    private const float DefaultFlightStaminaDrainPerSecond = 25f;
    private const float DefaultFlightStaminaRegenPerSecond = 24f;
    private const float DefaultSpeedAttackInSecond = 2f;
    private const float DefaultRadiusAttack = 2f;
    private const float DefaultSpeedBulletInSecond = 24f;
    private const float DefaultMoveSpeedMultiplier = 1f;

    public static Transform PlayerTransform;
    public static PlayerStats MainPlayerStats;

    public event Action<float, float> HealthChanged;
    public event Action<float, float> ManaChanged;
    public event Action<float, float> FlightStaminaChanged;
    public event Action Died;
    public event Action<int> CoinsChanged;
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
    private readonly PlayerInventory inventory = new();

    public int GetBlockCount(BlockType type) => inventory.GetBlockCount(type);

    public int SumCoins
    {
        get => sumCoins;
        set
        {
            sumCoins = value;
            CoinsChanged?.Invoke(sumCoins);
        }
    }

    internal bool TrySellBlocks(BlockType type, int amount, int earned)
    {
        if (!inventory.TrySell(ref sumCoins, type, amount, earned)) return false;
        BlockCountsChanged?.Invoke();
        CoinsChanged?.Invoke(sumCoins);
        return true;
    }

    internal bool TrySpendResources(int coins, IReadOnlyDictionary<BlockType, int> materials, Action onCommitted)
    {
        if (!inventory.TrySpendResources(ref sumCoins, coins, materials, out bool materialsChanged)) return false;

        onCommitted?.Invoke();
        if (materialsChanged) BlockCountsChanged?.Invoke();
        if (coins > 0) CoinsChanged?.Invoke(sumCoins);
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
            HealthChanged?.Invoke(currentHp, maxHp);
            if (died) Died?.Invoke();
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
            HealthChanged?.Invoke(currentHp, maxHp);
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
            ManaChanged?.Invoke(currentMana, maxMana);
        }
    }

    public float ManaRegenPerSecond
    {
        get => manaRegenPerSecond;
        set { if (IsNonNegative(value)) manaRegenPerSecond = value; }
    }

    public float AscentSpeed => FlightSpeed * 0.5f;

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
            FlightStaminaChanged?.Invoke(currentFlightStamina, maxFlightStamina);
        }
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
        if (MainPlayerStats != this) return;

        MainPlayerStats = null;
        PlayerTransform = null;
    }

    private void PostponeManaRegen() => manaRegenResumesAt = Time.timeAsDouble + manaRegenDelay;

    private void SetMana(float value)
    {
        if (value == currentMana) return;

        currentMana = value;
        ManaChanged?.Invoke(currentMana, maxMana);
    }

    private void SetFlightStamina(float value)
    {
        if (value == currentFlightStamina) return;
        currentFlightStamina = value;
        FlightStaminaChanged?.Invoke(currentFlightStamina, maxFlightStamina);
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
