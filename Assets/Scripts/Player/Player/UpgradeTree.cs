using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public enum UpgradePurchaseState
{
    Available,
    Owned,
    Locked,
    InsufficientResources,
    Unavailable,
}

public sealed class UpgradeTree
{
    private readonly PlayerStats stats;
    private readonly Dictionary<UpgradeData, Purchase> purchases = new();
    private readonly HashSet<UpgradeData> owned = new();

    public IReadOnlyList<UpgradeData> Definitions { get; }
    public event Action Changed;

    public UpgradeTree(PlayerStats stats) : this(stats, Resources.LoadAll<UpgradeData>("Upgrades"))
    {
    }

    internal UpgradeTree(PlayerStats stats, IEnumerable<UpgradeData> definitions)
    {
        this.stats = stats;
        Definitions = Array.AsReadOnly(definitions
            .Where(definition => definition != null && !string.IsNullOrWhiteSpace(definition.Id))
            .Distinct()
            .GroupBy(definition => definition.Id, StringComparer.Ordinal)
            .Where(group => group.Count() == 1)
            .Select(group => group.First())
            .OrderBy(definition => definition.SortOrder)
            .ThenBy(definition => definition.Id, StringComparer.Ordinal)
            .ToArray());

        var unresolved = new List<(UpgradeData Definition, Purchase Purchase)>();
        foreach (UpgradeData definition in Definitions)
        {
            if (TryReadPurchase(definition, out Purchase purchase))
                unresolved.Add((definition, purchase));
        }

        // Resolve paths from their roots. Cycles and paths to missing or invalid nodes
        // remain unresolved and can never be purchased.
        bool resolved;
        do
        {
            resolved = false;
            for (int i = unresolved.Count - 1; i >= 0; i--)
            {
                var (definition, purchase) = unresolved[i];
                if (!purchase.Prerequisites.All(required => required != null && purchases.ContainsKey(required)))
                    continue;

                purchases.Add(definition, purchase);
                unresolved.RemoveAt(i);
                resolved = true;
            }
        }
        while (resolved && unresolved.Count > 0);
    }

    public UpgradePurchaseState GetPurchaseState(UpgradeData upgrade)
        => GetPurchaseState(upgrade, out _, out _);

    public bool TryPurchase(UpgradeData upgrade)
    {
        if (GetPurchaseState(upgrade, out Purchase purchase, out float value) != UpgradePurchaseState.Available)
            return false;

        if (!stats.TrySpendResources(purchase.Coins, purchase.Materials, () =>
        {
            owned.Add(upgrade);
            ApplyStat(purchase.Stat, value);
        }))
            return false;

        Changed?.Invoke();
        return true;
    }

    private UpgradePurchaseState GetPurchaseState(UpgradeData upgrade, out Purchase purchase, out float value)
    {
        purchase = null;
        value = 0f;
        if (stats == null || upgrade == null || !purchases.TryGetValue(upgrade, out purchase))
            return UpgradePurchaseState.Unavailable;

        if (owned.Contains(upgrade))
            return UpgradePurchaseState.Owned;

        if (!purchase.Prerequisites.All(owned.Contains))
            return UpgradePurchaseState.Locked;

        value = (GetStat(purchase.Stat) + purchase.Add) * purchase.Multiplier;
        if (!float.IsFinite(value) || value <= 0f)
            return UpgradePurchaseState.Unavailable;

        return stats.CanSpendResources(purchase.Coins, purchase.Materials)
            ? UpgradePurchaseState.Available
            : UpgradePurchaseState.InsufficientResources;
    }

    private static bool TryReadPurchase(UpgradeData definition, out Purchase purchase)
    {
        purchase = null;
        if (definition.CoinCost < 0 || !float.IsFinite(definition.AddUpgrade) ||
            definition.StatType is not (StatTypes.RadiusAttack or StatTypes.ManaRegenPerSecond or
                StatTypes.SpeedAttackInSecond or StatTypes.MoveSpeedMultiplier))
            return false;

        var materials = new Dictionary<BlockType, int>();
        foreach (UpgradeResourceCost cost in definition.Resources ?? Array.Empty<UpgradeResourceCost>())
        {
            if (cost.Amount <= 0 || cost.Type is BlockType.Air or BlockType.Bedrock or BlockType.Error ||
                !Enum.IsDefined(typeof(BlockType), cost.Type))
                return false;

            int amount = materials.GetValueOrDefault(cost.Type);
            if (amount > int.MaxValue - cost.Amount)
                return false;

            materials[cost.Type] = amount + cost.Amount;
        }

        purchase = new Purchase(definition, materials);
        return true;
    }

    private float GetStat(StatTypes stat) => stat switch
    {
        StatTypes.RadiusAttack => stats.RadiusAttack,
        StatTypes.ManaRegenPerSecond => stats.ManaRegenPerSecond,
        StatTypes.SpeedAttackInSecond => stats.SpeedAttackInSecond,
        StatTypes.MoveSpeedMultiplier => stats.MoveSpeedMultiplier,
        _ => float.NaN,
    };

    private void ApplyStat(StatTypes stat, float value)
    {
        switch (stat)
        {
            case StatTypes.RadiusAttack: stats.RadiusAttack = value; break;
            case StatTypes.ManaRegenPerSecond: stats.ManaRegenPerSecond = value; break;
            case StatTypes.SpeedAttackInSecond: stats.SpeedAttackInSecond = value; break;
            case StatTypes.MoveSpeedMultiplier: stats.MoveSpeedMultiplier = value; break;
        }
    }

    private sealed class Purchase
    {
        public readonly int Coins;
        public readonly IReadOnlyDictionary<BlockType, int> Materials;
        public readonly UpgradeData[] Prerequisites;
        public readonly StatTypes Stat;
        public readonly float Add;
        public readonly float Multiplier;

        public Purchase(UpgradeData definition, IReadOnlyDictionary<BlockType, int> materials)
        {
            Coins = definition.CoinCost;
            Materials = materials;
            Prerequisites = definition.Prerequisites?.ToArray() ?? Array.Empty<UpgradeData>();
            Stat = definition.StatType;
            Add = definition.AddUpgrade;
            Multiplier = float.IsFinite(definition.MultiplierUpgrade) && definition.MultiplierUpgrade > 0f
                ? definition.MultiplierUpgrade
                : 1f;
        }
    }
}
