using System.Collections.Generic;
using Random = UnityEngine.Random;

internal sealed class MiningRewards
{
    private int oreBlocksTowardJackpot;

    internal long TotalBlocksMined { get; private set; }

    internal void Apply(PlayerInventory inventory, PlayerSkills skills,
        IReadOnlyDictionary<BlockType, int> minedBlocks, float impactY)
    {
        int luck = skills.Rank(SkillId.Luck);
        int jackpot = skills.Rank(SkillId.Jackpot);
        int alchemy = skills.Rank(SkillId.Alchemy);
        int jackpotInterval = jackpot == 0 ? 0 : (6 - jackpot) * 100;
        var terrain = alchemy > 0 ? TerrainGenerator.Main : null;

        foreach (var entry in minedBlocks)
        {
            if (entry.Value <= 0) continue;
            TotalBlocksMined += entry.Value; // Count physical blocks before bonus drops.

            if (entry.Key is >= BlockType.Coal and <= BlockType.Luminite &&
                (luck > 0 || jackpotInterval > 0))
            {
                long reward = 0;
                for (int i = 0; i < entry.Value; i++)
                {
                    // The two Luck ranges do not overlap: exactly rank% triples and 5 × rank% doubles.
                    int roll = luck > 0 ? Random.Range(0, 100) : 100;
                    int multiplier = roll < luck ? 3 : roll < luck * 6 ? 2 : 1;
                    // Only physical ore advances the counter. Jackpot replaces, rather than multiplies, Luck.
                    if (jackpotInterval > 0 && ++oreBlocksTowardJackpot >= jackpotInterval)
                    {
                        oreBlocksTowardJackpot = 0;
                        multiplier = 10;
                    }
                    reward += multiplier;
                }
                inventory.CreditMinedBlocks(entry.Key, reward);
                continue;
            }

            inventory.CreditMinedBlocks(entry.Key, entry.Value);
            if (entry.Key != BlockType.Stone || terrain == null) continue;

            for (int i = 0; i < entry.Value; i++)
            {
                if (Random.Range(0, 100) < alchemy && terrain.TryRollOreAtHeight(impactY, out BlockType ore))
                    inventory.CreditMinedBlocks(ore, 1);
            }
        }
    }
}
