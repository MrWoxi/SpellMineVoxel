using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using UnityEngine;

internal static class MiningCoordinator
{
    // A caller without a player is valid, a destroyed player from an unloaded scene is not.
    internal static bool CanPublishMining(PlayerStats miner) =>
        ReferenceEquals(miner, null) || (miner != null && miner.CanReceiveMiningRewards);

    internal static void Publish(ChunkDestructionResult[] results, PlayerStats miner,
        Vector3 worldHitPoint, float worldRadius, float force, ParticleManager particleManager,
        Action<IReadOnlyDictionary<BlockType, int>> blocksMined, Action<int> destroyedBlocks)
    {
        if (!CanPublishMining(miner)) return;
        int total = 0;
        var blockCounts = new Dictionary<BlockType, int>();
        foreach (var result in results)
        {
            total += result.Deleted;
            if (result.BlockCounts == null) continue;

            foreach (var entry in result.BlockCounts)
            {
                blockCounts.TryGetValue(entry.Key, out int count);
                blockCounts[entry.Key] = count + entry.Value;
            }
        }

        if (blockCounts.Count > 0)
        {
            var rewards = new ReadOnlyDictionary<BlockType, int>(blockCounts);
            if (miner != null) miner.AddMinedBlocks(rewards, worldHitPoint.y);
            if (CanPublishMining(miner)) blocksMined?.Invoke(rewards);
        }

        if (total > 0 && particleManager != null && CanPublishMining(miner))
        {
            var allPositions = new Vector3[total];
            var allMaterialData = new Vector4[total];
            int offset = 0;
            foreach (var result in results)
            {
                if (result.Deleted == 0) continue;
                Array.Copy(result.Positions, 0, allPositions, offset, result.Deleted);
                Array.Copy(result.MaterialData, 0, allMaterialData, offset, result.Deleted);
                offset += result.Deleted;
            }
            particleManager.SpawnParticles(allPositions, allMaterialData, worldHitPoint, worldRadius, force);
        }

        foreach (var result in results)
        {
            if (!CanPublishMining(miner)) break;
            if (result.Deleted > 0) destroyedBlocks?.Invoke(result.Deleted);
        }
    }
}
