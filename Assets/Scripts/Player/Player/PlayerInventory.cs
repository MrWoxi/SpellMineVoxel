using System;
using System.Collections.Generic;

internal sealed class PlayerInventory
{
    private readonly Dictionary<BlockType, int> blockCounts = new();

    internal int GetBlockCount(BlockType type) => blockCounts.TryGetValue(type, out int count) ? count : 0;

    internal void CreditMinedBlocks(BlockType type, long count) =>
        blockCounts[type] = (int)Math.Min(int.MaxValue, GetBlockCount(type) + count);

    // Keep the serialized wallet on PlayerStats while committing both balances together.
    internal bool TrySell(ref int sumCoins, BlockType type, int amount, int earned)
    {
        int stock = GetBlockCount(type);
        if (amount <= 0 || amount > stock || earned <= 0 || sumCoins < 0 || earned > int.MaxValue - sumCoins)
            return false;

        blockCounts[type] = stock - amount;
        sumCoins += earned;
        return true;
    }

    private bool CanSpendResources(int sumCoins, int coins, IReadOnlyDictionary<BlockType, int> materials)
    {
        if (coins < 0 || coins > sumCoins) return false;
        if (materials == null) return true;

        foreach (var entry in materials)
        {
            if (entry.Value < 0 || entry.Value > GetBlockCount(entry.Key)) return false;
        }

        return true;
    }

    internal bool TrySpendResources(ref int sumCoins, int coins, IReadOnlyDictionary<BlockType, int> materials,
        out bool materialsChanged)
    {
        materialsChanged = false;
        if (!CanSpendResources(sumCoins, coins, materials)) return false;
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
        return true;
    }
}
