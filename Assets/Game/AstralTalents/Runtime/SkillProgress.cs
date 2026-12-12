using System;
using System.Collections.Generic;
using UnityEngine;

namespace AstralTalents
{
    public sealed class SkillProgress
    {
        private readonly SkillTreeDefinition tree;
        private readonly Dictionary<string, int> ranks = new Dictionary<string, int>();
        public event Action<SkillDefinition, int> RankChanged;
        public int AvailablePoints => tree.pointBudget - SpentPoints();

        public SkillProgress(SkillTreeDefinition tree, string saved)
        {
            this.tree = tree;
            if (string.IsNullOrEmpty(saved))
            {
                foreach (var skill in tree.startingSkills)
                    if (skill != null && !skill.IsRoot)
                        ranks[skill.id] = 1;
                return;
            }

            SaveData snapshot;
            try { snapshot = JsonUtility.FromJson<SaveData>(saved); }
            catch (ArgumentException) { return; }
            if (snapshot?.ranks == null) return;

            var pending = new Dictionary<SkillDefinition, int>();
            foreach (var item in snapshot.ranks)
            {
                if (item == null || string.IsNullOrEmpty(item.id)) continue;
                var skill = Array.Find(tree.skills, candidate => candidate.id == item.id);
                if (skill != null && !skill.IsRoot)
                    pending[skill] = Mathf.Clamp(item.rank, 0, skill.maxRank);
            }
            // Restore in dependency order, preserving alternative routes.
            bool changed;
            do
            {
                changed = false;
                foreach (var entry in pending)
                {
                    if (Rank(entry.Key) >= entry.Value || !TryBuy(entry.Key)) continue;
                    changed = true;
                }
            } while (changed);
        }

        public int Rank(SkillDefinition skill) => skill.IsRoot ? 1 : ranks.TryGetValue(skill.id, out int rank) ? rank : 0;
        public bool IsMaxed(SkillDefinition skill) => skill != null && Rank(skill) >= skill.maxRank;
        public bool IsOpen(SkillDefinition skill)
        {
            if (skill.IsRoot || IsMaxed(skill.primaryParent)) return true;
            return Array.Exists(skill.alternativeParents, IsMaxed);
        }

        public bool CanBuy(SkillDefinition skill) => !skill.IsRoot && IsOpen(skill)
            && !IsMaxed(skill) && AvailablePoints >= skill.CostAtRank(Rank(skill));

        public bool CanRefund(SkillDefinition skill)
        {
            if (skill.IsRoot || Rank(skill) == 0) return false;
            if (!IsMaxed(skill)) return true;
            foreach (var dependent in tree.skills)
            {
                if (dependent.IsRoot || Rank(dependent) == 0) continue;
                bool sharesParent = dependent.primaryParent == skill || Array.IndexOf(dependent.alternativeParents, skill) >= 0;
                if (!sharesParent) continue;
                if (dependent.primaryParent != skill && IsMaxed(dependent.primaryParent)) continue;
                if (Array.Exists(dependent.alternativeParents, parent => parent != skill && IsMaxed(parent))) continue;
                return false;
            }
            return true;
        }

        public bool TryBuy(SkillDefinition skill)
        {
            if (!CanBuy(skill)) return false;
            SetRank(skill, Rank(skill) + 1);
            return true;
        }

        public bool TryRefund(SkillDefinition skill)
        {
            if (!CanRefund(skill)) return false;
            SetRank(skill, Rank(skill) - 1);
            return true;
        }

        public void Reset()
        {
            foreach (var skill in tree.skills)
                if (!skill.IsRoot && ranks.ContainsKey(skill.id))
                    SetRank(skill, 0);
        }

        public string Serialize()
        {
            var snapshot = new SaveData();
            foreach (var skill in tree.skills)
                if (!skill.IsRoot && Rank(skill) > 0)
                    snapshot.ranks.Add(new RankRecord { id = skill.id, rank = Rank(skill) });
            return JsonUtility.ToJson(snapshot);
        }

        private int SpentPoints()
        {
            int spent = 0;
            foreach (var skill in tree.skills)
                if (!skill.IsRoot)
                    for (int rank = 0; rank < Rank(skill); rank++)
                        spent += skill.CostAtRank(rank);
            return spent;
        }

        private void SetRank(SkillDefinition skill, int rank)
        {
            if (rank == 0) ranks.Remove(skill.id);
            else ranks[skill.id] = rank;
            RankChanged?.Invoke(skill, rank);
        }

        [Serializable] private sealed class SaveData { public List<RankRecord> ranks = new List<RankRecord>(); }
        [Serializable] private sealed class RankRecord { public string id; public int rank; }
    }
}
