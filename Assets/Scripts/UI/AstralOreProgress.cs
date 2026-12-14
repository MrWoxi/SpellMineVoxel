using System;
using System.Collections.Generic;
using static BlockType;

// Session-only progression for the Astral tree.
internal sealed class AstralOreProgress
{
    internal enum State
    {
        Maxed,
        Locked,
        MissingOre,
        MissingCoins,
        MissingBoth,
        Available,
    }

    internal readonly struct Offer
    {
        internal readonly State State;
        internal readonly IReadOnlyList<OreLine> Materials;
        internal readonly int CoinCost;
        internal readonly int OwnedCoins;
        internal readonly int RequiredParent;

        internal Offer(State state, IReadOnlyList<OreLine> materials, int coinCost, int ownedCoins, int requiredParent = -1)
        {
            State = state;
            Materials = materials;
            CoinCost = coinCost;
            OwnedCoins = ownedCoins;
            RequiredParent = requiredParent;
        }
    }

    // Each skill has a fixed recipe family. The first two ores are the branch's base;
    // the third arrives as the skill advances, and Luminite is final-rank only.
    private readonly struct Recipe
    {
        internal readonly BlockType Main, Support, Rare;
        internal readonly int MainBase, SupportBase, RareBase, Coins;

        internal Recipe(BlockType main, int mainBase, BlockType support, int supportBase,
            BlockType rare, int rareBase, int coins)
            => (Main, MainBase, Support, SupportBase, Rare, RareBase, Coins)
                = (main, mainBase, support, supportBase, rare, rareBase, coins);
    }

    private const int PriceMultiplier = 5;
    private static readonly AstralSkillCatalog.Skill[] Skills = AstralSkillCatalog.Skills;
    private readonly PlayerStats stats;
    private readonly Func<bool> canInteract;

    internal AstralOreProgress(PlayerStats stats, Func<bool> canInteract)
    {
        this.stats = stats;
        this.canInteract = canInteract;
    }

    internal int Rank(int index) => stats.AstralRank(Skills[index].Id);
    internal bool IsLocked(int index)
    {
        int parent = Skills[index].Parent;
        return parent >= 0 && Skills[parent].Id != SkillId.Core && Rank(parent) == 0;
    }

    internal int OwnedOre(BlockType ore) => stats != null ? stats.GetBlockCount(ore) : 0;
    internal int OwnedCoins => stats != null ? stats.SumCoins : 0;

    internal Offer GetOffer(int index)
    {
        var skill = Skills[index];
        int ownedCoins = OwnedCoins;
        int currentRank = Rank(index);
        if (currentRank >= skill.Max)
            return new Offer(State.Maxed, Array.Empty<OreLine>(), 0, ownedCoins);

        if (skill.Id == SkillId.Core)
            return PriceOffer(stats.NextMiningCost(), 0, ownedCoins);

        Recipe recipe = RecipeFor(skill.Id);
        int depth = Depth(index);
        int target = currentRank + 1;
        bool isFinal = target == skill.Max;

        // Deeper skills start with two ores. For short skills the rare ingredient
        // arrives sooner; for long skills the same recipe scales in quantity first.
        int rareRank = Math.Max(2, (skill.Max + 1) / 2);
        var materials = new List<OreLine>(4)
        {
            Price(recipe.Main, recipe.MainBase + currentRank * (2 + depth))
        };
        if (depth > 1 || target >= 2)
            materials.Add(Price(recipe.Support, recipe.SupportBase + currentRank * depth));
        if (target >= rareRank)
            materials.Add(Price(recipe.Rare, recipe.RareBase + (target - rareRank) * depth));
        if (isFinal)
            materials.Add(Price(Luminite, depth + (skill.Max >= 10 ? 1 : 0)));

        int coinCost = 2 * recipe.Coins + currentRank * (8 + 4 * depth)
            + currentRank * currentRank + (isFinal ? 5 * depth : 0);
        coinCost *= PriceMultiplier;
        if (IsLocked(index))
            return new Offer(State.Locked, materials, coinCost, ownedCoins, skill.Parent);

        return PriceOffer(materials, coinCost, ownedCoins);
    }

    private static Offer PriceOffer(IReadOnlyList<OreLine> materials, int coinCost, int ownedCoins)
    {
        bool missingOre = false;
        foreach (OreLine line in materials)
            if (line.Owned < line.Cost)
            {
                missingOre = true;
                break;
            }

        bool missingCoins = ownedCoins < coinCost;
        State state = missingOre
            ? (missingCoins ? State.MissingBoth : State.MissingOre)
            : (missingCoins ? State.MissingCoins : State.Available);
        return new Offer(state, materials, coinCost, ownedCoins);
    }

    internal bool TryPurchase(int index)
    {
        if (stats == null || !canInteract())
            return false;

        Offer offer = GetOffer(index);
        if (offer.State != State.Available)
            return false;

        var payment = new Dictionary<BlockType, int>(offer.Materials.Count);
        foreach (OreLine line in offer.Materials)
            payment.Add(line.Ore, line.Cost);
        var id = Skills[index].Id;
        int nextRank = Rank(index) + 1;
        return stats.TrySpendResources(offer.CoinCost, payment, () => stats.CommitAstralRank(id, nextRank));
    }

    private OreLine Price(BlockType ore, int cost) => new OreLine(ore, cost * PriceMultiplier, OwnedOre(ore));

    private static int Depth(int index)
    {
        int depth = 1;
        for (int parent = Skills[index].Parent; Skills[parent].Parent >= 0; parent = Skills[parent].Parent)
            depth++;
        return depth;
    }

    private static Recipe RecipeFor(SkillId id) => id switch
    {
        SkillId.Radius       => new Recipe(Coal,    4, Copper,     3, Gold,          2,  4),
        SkillId.Echo         => new Recipe(Copper, 13, Silver,     3, Mithril,       2, 15),
        SkillId.Cluster      => new Recipe(Iron,   11, Gold,       4, Adamantine,    3, 21),
        SkillId.Acceleration => new Recipe(Tin,    14, Silver,     5, Orichalcum,    2, 17),
        SkillId.Nova         => new Recipe(Gold,   12, Mithril,     6, Demonite,      3, 38),
        SkillId.Speed        => new Recipe(Copper,  6, Tin,        2, Mithril,       2,  6),
        SkillId.Rate         => new Recipe(Iron,   12, Silver,     4, Adamantine,    2, 16),
        SkillId.Ricochet     => new Recipe(Copper, 14, Iron,       6, Orichalcum,    3, 18),
        SkillId.Multi        => new Recipe(Silver,  8, Mithril,     4, Chlorophyte,   3, 34),
        SkillId.Burst        => new Recipe(Gold,   14, Orichalcum,  6, Demonite,      2, 40),
        SkillId.Luck         => new Recipe(Coal,    5, Copper,     3, Silver,        2,  5),
        SkillId.Alchemy      => new Recipe(Copper, 12, Gold,       3, Chlorophyte,   2, 19),
        SkillId.Jackpot      => new Recipe(Silver, 10, Gold,       5, Demonite,      2, 25),
        SkillId.Stamina      => new Recipe(Tin,     6, Iron,       3, Silver,        2,  8),
        SkillId.Recovery     => new Recipe(Tin,    11, Iron,       4, Chlorophyte,   2, 13),
        SkillId.Walk         => new Recipe(Copper, 10, Silver,     3, Mithril,       2, 12),
        SkillId.Health       => new Recipe(Iron,   12, Gold,       4, Adamantine,    3, 31),
        SkillId.Mana         => new Recipe(Silver,  8, Mithril,     4, Demonite,      2, 36),
        SkillId.Regen        => new Recipe(Silver,  9, Orichalcum,  4, Chlorophyte,   3, 33),
        SkillId.Flight       => new Recipe(Iron,   19, Mithril,     7, Demonite,      3, 39),
        _ => throw new InvalidOperationException($"Missing ore recipe for skill '{id}'."),
    };
}
