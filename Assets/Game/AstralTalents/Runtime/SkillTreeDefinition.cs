using System;
using UnityEngine;

namespace AstralTalents
{
    [CreateAssetMenu(menuName = "Astral Talents/Tree")]
    public sealed class SkillTreeDefinition : ScriptableObject
    {
        [Min(0)] public int pointBudget = 20;
        public string startingSelection = "inertia";
        public SkillDefinition[] skills = Array.Empty<SkillDefinition>();
        public SkillDefinition[] startingSkills = Array.Empty<SkillDefinition>();
        public Sprite stamp, ornament, outline, emptyDot, filledDot, lockIcon, panelFrame;
        public Color gold = new Color32(251, 185, 84, 255);
        public Color closedFace = new Color32(62, 53, 70, 255);
        public Color closedInk = new Color32(155, 171, 178, 255);
        public Color paper = new Color32(253, 203, 176, 255);
        public Color dark = new Color32(46, 34, 47, 255);
    }
}
