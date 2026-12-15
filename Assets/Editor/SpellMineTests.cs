using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using SpellMineVoxel.Enemies;
using UnityEngine;
using static BlockType;

[Category("SpellMine")]
public sealed class SpellMineTests
{
    private GameObject fixture;
    private PlayerStats previousPlayer;
    private Transform previousTransform;

    [SetUp]
    public void SetUp()
    {
        previousPlayer = PlayerStats.MainPlayerStats;
        previousTransform = PlayerStats.PlayerTransform;
    }

    private PlayerStats CreatePlayer()
    {
        fixture = new GameObject("Test player") { hideFlags = HideFlags.HideAndDontSave };
        var stats = fixture.AddComponent<PlayerStats>();
        PlayerStats.MainPlayerStats = stats;
        PlayerStats.PlayerTransform = stats.transform;
        return stats;
    }

    [TearDown]
    public void TearDown()
    {
        if (fixture != null) UnityEngine.Object.DestroyImmediate(fixture);
        PlayerStats.MainPlayerStats = previousPlayer;
        PlayerStats.PlayerTransform = previousTransform;
    }

    [Test]
    public void EverySkillHasRecipesUntilMaxRank()
    {
        var stats = CreatePlayer();
        var progress = new AstralOreProgress(stats, () => true);
        var skills = AstralSkillCatalog.Skills;
        CollectionAssert.AreEquivalent(Enum.GetValues(typeof(SkillId)), skills.Select(s => s.Id));
        for (int i = 0; i < skills.Length; i++)
        {
            var skill = skills[i];
            Assert.That(skill.Parent, Is.InRange(-1, i - 1));
            Assert.That(progress.Rank(i), Is.Zero);
            for (int rank = 1; rank <= skill.Max; rank++)
            {
                var offer = progress.GetOffer(i);
                Assert.That(offer.Materials, Is.Not.Empty, skill.Name);
                Assert.That(offer.Materials.All(line => line.Cost > 0), Is.True);
                if (skill.Id == SkillId.Core)
                    Assert.That(offer.CoinCost, Is.Zero);
                else
                    Assert.That(offer.CoinCost, Is.Positive);
                stats.CommitAstralRank(skill.Id, rank);
                Assert.That(progress.Rank(i), Is.EqualTo(rank));
            }
            Assert.That(progress.GetOffer(i).State, Is.EqualTo(AstralOreProgress.State.Maxed));
            Assert.That(progress.TryPurchase(i), Is.False);
        }
    }

    [Test]
    public void RadiusPurchasePaysOnceAndUnlocksEcho()
    {
        var stats = CreatePlayer();
        var progress = new AstralOreProgress(stats, () => true);
        int radius = Array.FindIndex(AstralSkillCatalog.Skills, s => s.Id == SkillId.Radius);
        int echo = Array.FindIndex(AstralSkillCatalog.Skills, s => s.Id == SkillId.Echo);
        const int startingCoal = 25;
        const int startingCoins = 50;
        stats.AddMinedBlocks(new Dictionary<BlockType, int> { [Coal] = startingCoal }, 0f);
        stats.SumCoins = startingCoins;

        var offer = progress.GetOffer(radius);
        Assert.That(offer.State, Is.EqualTo(AstralOreProgress.State.Available));
        var material = offer.Materials.Single();
        Assert.That(material.Ore, Is.EqualTo(Coal));
        Assert.That(material.Cost, Is.EqualTo(20));
        Assert.That(offer.CoinCost, Is.EqualTo(40));
        Assert.That(progress.IsLocked(echo), Is.True);

        Assert.That(progress.TryPurchase(radius), Is.True);
        int remainingCoal = startingCoal - material.Cost;
        int remainingCoins = startingCoins - offer.CoinCost;
        Assert.That(stats.GetBlockCount(Coal), Is.EqualTo(remainingCoal));
        Assert.That(stats.SumCoins, Is.EqualTo(remainingCoins));

        Assert.That(progress.TryPurchase(radius), Is.False);
        Assert.That(stats.GetBlockCount(Coal), Is.EqualTo(remainingCoal));
        Assert.That(stats.SumCoins, Is.EqualTo(remainingCoins));
        Assert.That(progress.Rank(radius), Is.EqualTo(1));
        Assert.That(stats.RadiusAttack, Is.EqualTo(3f));
        Assert.That(progress.IsLocked(echo), Is.False);
    }

    [Test]
    public void PaymentIsAtomic()
    {
        var inventory = new PlayerInventory();
        inventory.CreditMinedBlocks(Coal, 5);
        var cost = new Dictionary<BlockType, int> { [Coal] = 3, [Copper] = 1 };
        int coins = 10;
        Assert.That(inventory.TrySpendResources(ref coins, 4, cost, out bool changed), Is.False);
        Assert.That(changed, Is.False);
        Assert.That(coins, Is.EqualTo(10));
        Assert.That(inventory.GetBlockCount(Coal), Is.EqualTo(5));
        inventory.CreditMinedBlocks(Copper, 1);
        Assert.That(inventory.TrySpendResources(ref coins, 4, cost, out changed), Is.True);
        Assert.That(changed, Is.True);
        Assert.That(coins, Is.EqualTo(6));
        Assert.That(inventory.GetBlockCount(Coal), Is.EqualTo(2));
        Assert.That(inventory.GetBlockCount(Copper), Is.Zero);
    }

    [Test]
    public void InventoryCapsStockAndRejectsWalletOverflow()
    {
        var inventory = new PlayerInventory();
        inventory.CreditMinedBlocks(Gold, int.MaxValue);
        inventory.CreditMinedBlocks(Gold, 1);
        int coins = int.MaxValue - 1;
        Assert.That(inventory.TrySell(ref coins, Gold, 1, 10), Is.False);
        Assert.That(coins, Is.EqualTo(int.MaxValue - 1));
        Assert.That(inventory.GetBlockCount(Gold), Is.EqualTo(int.MaxValue));
    }

    [Test]
    public void ExchangeRechecksTradeAndStockAtSale()
    {
        var stats = CreatePlayer();
        stats.AddMinedBlocks(new Dictionary<BlockType, int> { [Gold] = 2, [Stone] = 5 }, 0f);
        bool trading = true;
        var exchange = new OreExchange(stats, () => trading, new AstralOreProgress(stats, () => trading));
        Assert.That(exchange.Quote(Stone, 1).CanSell, Is.False);
        Assert.That(exchange.Quote(Gold, 0).CanSell, Is.False);
        Assert.That(exchange.Quote(Gold, 2), Is.EqualTo((20L, true)));
        trading = false;
        Assert.That(exchange.TrySell(Gold, 2, out int earned), Is.False);
        Assert.That(earned, Is.Zero);
        trading = true;
        stats.SumCoins = int.MaxValue - 19;
        Assert.That(exchange.Quote(Gold, 2).CanSell, Is.False);
        stats.SumCoins = 0;
        Assert.That(exchange.TrySell(Gold, 2, out earned), Is.True);
        Assert.That(earned, Is.EqualTo(20));
        Assert.That(stats.SumCoins, Is.EqualTo(20));
        Assert.That(exchange.TrySell(Gold, 1, out _), Is.False);
        Assert.That(stats.GetBlockCount(Gold), Is.Zero);
    }

    [Test]
    public void JackpotCountsPhysicalBlocksAcrossHits()
    {
        var inventory = new PlayerInventory();
        var skills = new PlayerSkills();
        skills.Commit(SkillId.Jackpot, 5);
        var rewards = new MiningRewards();
        rewards.Apply(inventory, skills, new Dictionary<BlockType, int> { [Stone] = 1, [Coal] = 99 }, 0f);
        Assert.That(inventory.GetBlockCount(Coal), Is.EqualTo(99));
        rewards.Apply(inventory, skills, new Dictionary<BlockType, int> { [Gold] = 1 }, 0f);
        Assert.That(inventory.GetBlockCount(Gold), Is.EqualTo(10));
        Assert.That(rewards.TotalBlocksMined, Is.EqualTo(101L));
    }

    [TestCase(3, 3, 1f)]
    [TestCase(3, 4, .5f)]
    [TestCase(3, 5, .25f)]
    [TestCase(3, 6, .125f)]
    [TestCase(3, 7, 0f)]
    [TestCase(10, 10, 0f)]
    public void HardnessLimitsBreakChance(int power, int hardness, float expected) =>
        Assert.That(ChunkDestruction.BreakChance(power, hardness), Is.EqualTo(expected));

    [TestCase(.5f, 0f, 4f, .5f)]
    [TestCase(.5f, 2f, 4f, .25f)]
    [TestCase(.5f, 4f, 4f, 0f)]
    [TestCase(1f, 4f, 4f, 1f)]
    [TestCase(1f, 5f, 4f, 0f)]
    [TestCase(.5f, 0f, 0f, 0f)]
    public void DistanceLimitsBreakChance(float chance, float distance, float radius, float expected) =>
        Assert.That(ChunkDestruction.BreakChanceAtDistance(chance, distance, radius), Is.EqualTo(expected));

    [TestCase(-33, -2, -1)]
    [TestCase(-32, -1, -1)]
    [TestCase(-1, -1, 0)]
    [TestCase(0, 0, 0)]
    [TestCase(1, 0, 1)]
    public void SignedChunkDivision(int coordinate, int floor, int ceiling)
    {
        Assert.That(WorldGenerationMath.FloorDivide(coordinate, 32), Is.EqualTo(floor));
        Assert.That(WorldGenerationMath.CeilDivide(coordinate, 32), Is.EqualTo(ceiling));
    }

    [Test]
    public void PopulationFollowsMiningMilestonesAndCaps()
    {
        fixture = new GameObject("Test encounter") { hideFlags = HideFlags.HideAndDontSave };
        fixture.SetActive(false);
        var encounter = fixture.AddComponent<EnemyEncounter>();
        Assert.That(encounter.PopulationLimit(99), Is.Zero);
        Assert.That(encounter.PopulationLimit(100), Is.EqualTo(2));
        Assert.That(encounter.PopulationLimit(10000), Is.EqualTo(100));
        Assert.That(encounter.PopulationLimit(1000000), Is.EqualTo(1000));
        Assert.That(encounter.PopulationLimit(long.MaxValue), Is.EqualTo(1000));
        Assert.That(encounter.SpawnIntervalFor(1), Is.EqualTo(2.667f).Within(0.001f));
        Assert.That(encounter.SpawnIntervalFor(5), Is.EqualTo(0.267f).Within(0.001f));
        Assert.That(encounter.FloorLimit(0), Is.Zero);
        Assert.That(encounter.FloorLimit(1), Is.EqualTo(15));
        Assert.That(encounter.FloorLimit(2), Is.EqualTo(30));
        Assert.That(encounter.FloorLimit(3), Is.EqualTo(53));
        Assert.That(encounter.FloorLimit(4), Is.EqualTo(83));
        Assert.That(encounter.FloorLimit(5), Is.EqualTo(120));
        Assert.That(encounter.FloorLimit(100), Is.EqualTo(120));
    }
}
