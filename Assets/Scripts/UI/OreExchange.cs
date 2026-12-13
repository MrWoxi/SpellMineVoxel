using System;
using System.Collections.Generic;

internal sealed class OreExchange
{
    private readonly PlayerStats stats;
    private readonly Func<bool> canTrade;
    private readonly AstralOreProgress progress;
    private readonly Dictionary<BlockType, int> reserves = new();
    private readonly int[] lastRanks = new int[AstralSkillCatalog.Skills.Length];

    internal OreExchange(PlayerStats stats, Func<bool> canTrade, AstralOreProgress progress)
    {
        this.stats = stats;
        this.canTrade = canTrade;
        this.progress = progress;
        Array.Fill(lastRanks, -1);
    }

    // Keep enough for one next rank of the player's choice. Manual sales can use this ore too.
    internal int Reserve(BlockType type)
    {
        // Changing the selected quantity or wallet balance cannot change a recipe.
        for (int i = 0; i < lastRanks.Length; i++)
        {
            if (progress.Rank(i) == lastRanks[i]) continue;
            RefreshReserves();
            break;
        }
        return reserves.TryGetValue(type, out int amount) ? amount : 0;
    }

    private void RefreshReserves()
    {
        reserves.Clear();
        for (int i = 0; i < lastRanks.Length; i++)
        {
            lastRanks[i] = progress.Rank(i);
            var offer = progress.GetOffer(i);
            if (offer.State == AstralOreProgress.State.Locked) continue;

            foreach (var line in offer.Materials)
            {
                reserves.TryGetValue(line.Ore, out int previous);
                reserves[line.Ore] = Math.Max(previous, line.Cost);
            }
        }
    }

    internal (long Payout, bool CanSell) Quote(BlockType type, int amount)
    {
        long payout = (long)amount * ResourceCatalog.GetUnitPrice(type);
        bool valid = canTrade() && stats != null && stats.isActiveAndEnabled && stats.Hp > 0f &&
            amount > 0 && amount <= stats.GetBlockCount(type) && payout > 0 &&
            stats.SumCoins >= 0 && stats.SumCoins + payout <= int.MaxValue;
        return (payout, valid);
    }

    internal bool TrySell(BlockType type, int amount, out int earned)
    {
        earned = 0;
        var quote = Quote(type, amount);
        if (!quote.CanSell || !stats.TrySellBlocks(type, amount, (int)quote.Payout)) return false;
        earned = (int)quote.Payout;
        return true;
    }
}
