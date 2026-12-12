using System;
using System.Collections.Generic;

public partial class PlayerStats
{
    // Ranks belong to the live player, rather than to a workshop view.
    private readonly Dictionary<string, int> astralRanks = new(StringComparer.Ordinal);

    internal int AstralRank(string id) => astralRanks.TryGetValue(id, out int rank) ? rank : 0;

    internal void CommitAstralRank(string id, int rank)
    {
        astralRanks[id] = rank;
        ApplyAstralStat(id, rank);
    }
}
