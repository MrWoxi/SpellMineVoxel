using System;
using System.Collections.Generic;

internal sealed class OreExchange
{
    private readonly PlayerStats stats;
    private readonly Workshop workshop;
    private readonly AstralOreProgress progress;
    private readonly Dictionary<BlockType, int> reserves = new();
    private readonly int[] lastRanks = new int[AstralSkillCatalog.Skills.Length];

    internal OreExchange(PlayerStats stats, Workshop workshop, AstralOreProgress progress)
    {
        this.stats = stats;
        this.workshop = workshop;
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

    internal bool CanSell(BlockType type, int amount) =>
        workshop != null && workshop.CanInteract(stats) && stats.TryGetSaleBalance(type, amount, out _);

    internal bool TrySell(BlockType type, int amount) =>
        workshop != null && workshop.TrySell(stats, type, amount);
}
