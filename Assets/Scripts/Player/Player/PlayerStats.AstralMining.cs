using System.Collections.Generic;

public partial class PlayerStats
{
    private readonly MiningRewards miningRewards = new();

    internal bool CanReceiveMiningRewards =>
        MainPlayerStats == this && isActiveAndEnabled && currentHp > 0f;

    public long TotalBlocksMined => miningRewards.TotalBlocksMined;

    internal void AddMinedBlocks(IReadOnlyDictionary<BlockType, int> minedBlocks, float impactY)
    {
        if (!CanReceiveMiningRewards) return;

        miningRewards.Apply(inventory, skills, minedBlocks, impactY);
        BlockCountsChanged?.Invoke();
    }
}
