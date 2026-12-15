using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

[Category("SpellMine")]
public sealed class SpellMineProgressionTests
{
    [Test]
    public void MiningRecipesCanReachCoreWithMaterialsBreakableBeforeEachPurchase()
    {
        const string path = "Assets/Game/Prefabs/Chunks/ChunkManager.prefab";
        var world = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        Assert.That(world, Is.Not.Null, path);
        var veins = world.GetComponent<OreGenerator>().CreateSnapshot(182);
        using var config = new SerializedObject(world.GetComponent<ChunkManager>());
        var hardness = config.FindProperty("floorHardness");
        Assert.That(hardness, Is.Not.Null);

        var previousPlayer = PlayerStats.MainPlayerStats;
        var previousTransform = PlayerStats.PlayerTransform;
        var fixture = new GameObject("Mining progression") { hideFlags = HideFlags.HideAndDontSave };
        try
        {
            var player = fixture.AddComponent<PlayerStats>();
            PlayerStats.MainPlayerStats = player;
            PlayerStats.PlayerTransform = fixture.transform;
            var progress = new AstralOreProgress(player, () => true);
            int core = Array.FindIndex(AstralSkillCatalog.Skills, skill => skill.Id == SkillId.Core);
            Assert.That(core, Is.GreaterThanOrEqualTo(0));
            Assert.That(player.DestructionLevel, Is.Zero);
            long mined = 0;

            for (int rank = 1; rank <= ExpeditionFinale.RequiredLevel; rank++)
            {
                var offer = progress.GetOffer(core);
                Assert.That(offer.State, Is.EqualTo(AstralOreProgress.State.MissingOre), $"Rank {rank}");
                Assert.That(offer.CoinCost, Is.Zero);
                var drops = new Dictionary<BlockType, int>();
                foreach (var line in offer.Materials)
                {
                    string context = $"Rank {rank}, material {line.Ore}";
                    int floor = 1;
                    if (line.Ore != BlockType.Stone)
                    {
                        var vein = Array.Find(veins, v => v.Type == line.Ore);
                        Assert.That(vein, Is.Not.Null, context);
                        floor = Enumerable.Range(1, hardness.arraySize - 1).FirstOrDefault(vein.SpawnsOnFloor);
                        Assert.That(floor, Is.Positive, context);
                        Assert.That(vein.ChanceOnFloor(floor), Is.Positive, context);
                    }

                    int threshold = hardness.GetArrayElementAtIndex(floor).intValue;
                    Assert.That(ChunkManager.BreakChance(player.DestructionLevel, threshold),
                        Is.Positive, $"{context}, floor {floor}, hardness {threshold}");
                    drops.Add(line.Ore, line.Cost);
                    mined += line.Cost;
                }

                // Supply the exact recipe. This checks progression rules, not a particular cave layout.
                player.AddMinedBlocks(drops, 0f);
                Assert.That(progress.TryPurchase(core), Is.True, $"Rank {rank}");
                Assert.That(player.DestructionLevel, Is.EqualTo(rank));
                foreach (var material in drops.Keys)
                    Assert.That(player.GetBlockCount(material), Is.Zero, $"Rank {rank}, material {material}");
                Assert.That(player.TotalBlocksMined, Is.EqualTo(mined));
            }

            Assert.That(player.NextMiningObjective().TargetCore, Is.True);
            Assert.That(progress.GetOffer(core).State, Is.EqualTo(AstralOreProgress.State.Maxed));
            Assert.That(progress.TryPurchase(core), Is.False);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(fixture);
            PlayerStats.MainPlayerStats = previousPlayer;
            PlayerStats.PlayerTransform = previousTransform;
        }
    }
}
