using System;
using System.Collections.Generic;
using UnityEngine;
using static BlockType;

public partial class PlayerStats
{
    [Serializable]
    private struct MiningIngredient
    {
        public BlockType Material;
        [Min(1)] public int Amount;

        public MiningIngredient(BlockType material, int amount)
            => (Material, Amount) = (material, amount);
    }

    [Serializable]
    private struct MiningRecipe
    {
        public MiningIngredient[] Ingredients;

        public MiningRecipe(params MiningIngredient[] ingredients) => Ingredients = ingredients;
    }

    private static readonly MiningRecipe[] DefaultMiningRecipes = CreateDefaultMiningRecipes();

    [SerializeField, Tooltip("One to four distinct materials per level. Element 0 buys level 1. Invalid recipes use the default cost.")]
    private MiningRecipe[] miningLevelRecipes = CreateDefaultMiningRecipes();

    public int DestructionLevel => AstralRank(SkillId.Core);

    internal IReadOnlyList<OreLine> NextMiningCost()
    {
        int index = DestructionLevel;
        if (index >= AstralSkillCatalog.MaxMiningLevel)
            return Array.Empty<OreLine>();

        MiningIngredient[] ingredients = miningLevelRecipes != null && index < miningLevelRecipes.Length
            ? miningLevelRecipes[index].Ingredients
            : null;
        if (!IsValidMiningRecipe(ingredients))
            ingredients = DefaultMiningRecipes[index].Ingredients;

        var costs = new OreLine[ingredients.Length];
        for (int i = 0; i < costs.Length; i++)
        {
            MiningIngredient ingredient = ingredients[i];
            costs[i] = new OreLine(ingredient.Material, ingredient.Amount,
                GetBlockCount(ingredient.Material));
        }
        return costs;
    }

    internal (bool TargetCore, OreLine? Missing) NextMiningObjective()
    {
        if (DestructionLevel >= AstralSkillCatalog.MaxMiningLevel) return (true, null);

        OreLine? closest = null;
        foreach (var material in NextMiningCost())
        {
            if (material.Owned >= material.Cost) continue;
            if (closest is not { } current || material.Cost - material.Owned < current.Cost - current.Owned)
                closest = material;
        }
        return (false, closest);
    }

    private static bool IsValidMiningRecipe(MiningIngredient[] ingredients)
    {
        if (ingredients == null || ingredients.Length is 0 or > 4) return false;

        int present = 0;
        foreach (MiningIngredient ingredient in ingredients)
        {
            if (ingredient.Amount <= 0 || ingredient.Material is not (Stone or >= Coal and <= Luminite))
                return false;

            int bit = 1 << (int)ingredient.Material;
            if ((present & bit) != 0) return false;
            present |= bit;
        }
        return true;
    }

    private static MiningRecipe[] CreateDefaultMiningRecipes() => new[]
    {
        new MiningRecipe(new MiningIngredient(Stone, 100)),
        new MiningRecipe(new MiningIngredient(Copper, 100)),
        new MiningRecipe(new MiningIngredient(Iron, 150), new MiningIngredient(Gold, 15)),
        new MiningRecipe(new MiningIngredient(Copper, 200), new MiningIngredient(Gold, 40)),
        new MiningRecipe(new MiningIngredient(Iron, 250), new MiningIngredient(Mithril, 8)),
        new MiningRecipe(new MiningIngredient(Gold, 80), new MiningIngredient(Mithril, 15)),
        new MiningRecipe(new MiningIngredient(Copper, 300), new MiningIngredient(Chlorophyte, 6)),
        new MiningRecipe(new MiningIngredient(Iron, 350), new MiningIngredient(Chlorophyte, 12)),
        new MiningRecipe(new MiningIngredient(Gold, 150), new MiningIngredient(Mithril, 25),
            new MiningIngredient(Chlorophyte, 15)),
    };
}
