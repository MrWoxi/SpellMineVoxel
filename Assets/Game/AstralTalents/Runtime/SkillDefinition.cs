using System;
using UnityEngine;

namespace AstralTalents
{
    [CreateAssetMenu(menuName = "Astral Talents/Skill")]
    public sealed class SkillDefinition : ScriptableObject
    {
        public string id;
        public string displayName;
        public string branch;
        [TextArea] public string description;
        [Min(1)] public int maxRank = 1;
        public int[] upgradeCosts = { 1 };
        public Vector2 position;
        public bool isKeystone;
        public SkillDefinition primaryParent;
        public SkillDefinition[] alternativeParents = Array.Empty<SkillDefinition>();
        public SkillVisual visual = new SkillVisual();

        public bool IsRoot => primaryParent == null && alternativeParents.Length == 0;
        public int CostAtRank(int rank) => upgradeCosts.Length == 0
            ? 1 : Mathf.Max(1, upgradeCosts[Mathf.Clamp(rank, 0, upgradeCosts.Length - 1)]);
    }

    [Serializable]
    public sealed class SkillVisual
    {
        public Sprite icon;
        public Color face = Color.white;
        public Color ink = Color.white;
        public float radius = 26;
        public float iconSize = 32;
    }
}
