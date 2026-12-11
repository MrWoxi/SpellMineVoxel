using System;
using UnityEngine;
using UnityEngine.UI;

namespace AstralTalents
{
    [ExecuteAlways]
    public sealed class SkillTreeView : MonoBehaviour
    {
        [Serializable]
        public sealed class Node
        {
            public SkillDefinition skill;
            public SkillNodeButton button;
        }

        public SkillTreeDefinition tree;
        public Node[] nodes;
        public SkillConnections connections;
        public Text freePoints, keystones, branch, status, skillName, skillType, description, requirement, rankLabel, buyLabel, costLabel;
        public Button buy, refund, reset;
        public Image panelFrame, detailStamp, detailIcon;
        public Image[] rankDots;
        private SkillDefinition selected;
        private SkillProgress progress;

        public event Action<SkillDefinition, int> RankChanged;
        private const string SaveKey = "SpellMineVoxel.AstralTalents.Test.v1";

        private void OnEnable()
        {
            if (tree == null || nodes == null || nodes.Length == 0) return;
            if (!Application.isPlaying)
            {
                PreviewDefault();
                return;
            }

            progress = new SkillProgress(tree, PlayerPrefs.GetString(SaveKey, string.Empty));
            progress.RankChanged += RaiseRankChanged;
            selectStartingSkill();
            foreach (var node in nodes) node.button.Bind(node.skill.id, Select);
            buy.onClick.AddListener(BuySelected);
            refund.onClick.AddListener(RefundSelected);
            reset.onClick.AddListener(ResetTree);
            Refresh();
        }

        private void OnDisable()
        {
            if (progress != null) progress.RankChanged -= RaiseRankChanged;
            if (buy != null) buy.onClick.RemoveListener(BuySelected);
            if (refund != null) refund.onClick.RemoveListener(RefundSelected);
            if (reset != null) reset.onClick.RemoveListener(ResetTree);
        }

        public void PreviewDefault()
        {
            progress = new SkillProgress(tree, null);
            selectStartingSkill();
            Refresh();
        }

        public void Select(string id)
        {
            var next = Array.Find(tree.skills, skill => skill.id == id);
            if (next == null) return;
            selected = next;
            Refresh();
        }

        private void selectStartingSkill()
        {
            selected = Array.Find(tree.skills, skill => skill.id == tree.startingSelection) ?? tree.skills[0];
        }

        private void BuySelected()
        {
            if (progress.TryBuy(selected)) Persist();
        }

        private void RefundSelected()
        {
            if (progress.TryRefund(selected)) Persist();
        }

        private void ResetTree()
        {
            progress.Reset();
            Persist();
        }

        private void Persist()
        {
            PlayerPrefs.SetString(SaveKey, progress.Serialize());
            PlayerPrefs.Save();
            Refresh();
        }

        private void RaiseRankChanged(SkillDefinition skill, int level) => RankChanged?.Invoke(skill, level);

        private void Refresh()
        {
            foreach (var node in nodes)
            {
                var skill = node.skill;
                var visual = skill.visual;
                bool locked = !progress.IsOpen(skill);
                bool highlight = skill == selected;
                bool hasPrice = !skill.IsRoot && !progress.IsMaxed(skill);
                int rank = progress.Rank(skill);
                bool accentPrice = !locked && (rank == 0 || highlight);
                node.button.Apply(new SkillNodeButton.Presentation
                {
                    Icon = visual.icon, Stamp = tree.stamp, Ornament = tree.ornament, Outline = tree.outline,
                    FilledDot = tree.filledDot, EmptyDot = tree.emptyDot,
                    Face = locked ? tree.closedFace : visual.face,
                    Ink = locked ? tree.closedInk : visual.ink,
                    OrnamentColor = locked ? new Color(1f, 1f, 1f, .52f) : Color.white,
                    Selection = tree.gold, Gold = tree.gold,
                    CostFill = accentPrice ? tree.gold : tree.closedFace,
                    CostInk = accentPrice ? tree.dark : tree.paper,
                    Cost = hasPrice ? (int?)skill.CostAtRank(rank) : null,
                    Rank = rank, MaxRank = skill.IsRoot ? 0 : skill.maxRank,
                    Radius = visual.radius, IconSize = visual.iconSize,
                    Locked = locked, Selected = highlight
                });
            }

            int maxFinals = 0, unlockedFinals = 0;
            foreach (var skill in tree.skills)
            {
                if (!skill.isKeystone) continue;
                maxFinals++;
                if (progress.Rank(skill) > 0) unlockedFinals++;
            }

            freePoints.text = progress.AvailablePoints.ToString();
            keystones.text = unlockedFinals + " / " + maxFinals;
            reset.interactable = progress.AvailablePoints < tree.pointBudget;
            connections.Apply(tree, progress, selected);
            RefreshDetails();
        }

        private void RefreshDetails()
        {
            var skill = selected;
            int rank = progress.Rank(skill);
            bool locked = !progress.IsOpen(skill);
            bool root = skill.IsRoot;
            branch.text = skill.branch.ToUpperInvariant();
            branch.color = skill.visual.ink;
            panelFrame.color = Color.Lerp(Color.white, skill.visual.ink, .22f);
            status.text = locked ? "Закрыт" : rank > 0 ? "Изучен" : "Доступен";
            status.color = locked ? tree.closedInk : tree.paper;
            skillName.text = skill.displayName;
            skillType.text = root ? "Начало древа" : skill.isKeystone ? "Высший талант" : "Пассивный талант";
            description.text = skill.description;
            detailIcon.sprite = skill.visual.icon;
            detailStamp.color = locked ? tree.closedFace : skill.visual.face;
            detailIcon.color = locked ? new Color(1f, 1f, 1f, .67f) : Color.white;

            bool showRequirement = !root && (locked || skill.alternativeParents.Length > 0);
            requirement.gameObject.SetActive(showRequirement);
            if (showRequirement)
            {
                string parents = FormatParent(skill.primaryParent);
                foreach (var route in skill.alternativeParents)
                    parents += (parents.Length > 0 ? " или " : "") + FormatParent(route);
                requirement.text = (locked ? "Требуется " : "Пути открытия · ") + parents;
            }

            rankLabel.gameObject.SetActive(!root);
            rankLabel.text = rank + " / " + skill.maxRank;
            for (int i = 0; i < rankDots.Length; i++)
            {
                var dot = rankDots[i];
                dot.enabled = !root && i < skill.maxRank;
                dot.sprite = i < rank ? tree.filledDot : tree.emptyDot;
                dot.color = i < rank ? tree.gold : tree.closedInk;
            }

            buy.gameObject.SetActive(!root);
            refund.gameObject.SetActive(!root);
            buy.interactable = progress.CanBuy(skill);
            refund.interactable = progress.CanRefund(skill);
            bool maxed = progress.IsMaxed(skill);
            buyLabel.text = maxed ? "Максимальный уровень" : rank > 0 ? "Улучшить" : "Изучить";
            costLabel.gameObject.SetActive(!maxed && !root);
            costLabel.text = maxed ? string.Empty : skill.CostAtRank(rank).ToString();
        }

        private static string FormatParent(SkillDefinition skill) => skill == null
            ? string.Empty : "«" + skill.displayName + "» " + skill.maxRank + " / " + skill.maxRank;
    }
}
