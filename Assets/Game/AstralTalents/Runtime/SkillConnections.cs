using UnityEngine;
using UnityEngine.UI;

namespace AstralTalents
{
    public sealed class SkillConnections : MaskableGraphic
    {
        private SkillTreeDefinition tree;
        private SkillProgress progress;
        private SkillDefinition selected;

        public void Apply(SkillTreeDefinition definition, SkillProgress state, SkillDefinition selectedSkill)
        {
            tree = definition;
            progress = state;
            selected = selectedSkill;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            if (tree == null || progress == null) return;
            foreach (var skill in tree.skills)
            {
                if (skill.primaryParent != null) AddRoute(mesh, skill.primaryParent, skill, false);
                foreach (var parent in skill.alternativeParents)
                    if (parent != null) AddRoute(mesh, parent, skill, true);
            }
        }

        private void AddRoute(VertexHelper mesh, SkillDefinition from, SkillDefinition to, bool shortcut)
        {
            Vector2 a = from.position, b = to.position;
            Vector2 delta = b - a;
            float length = delta.magnitude;
            if (length < 1f) return;
            Vector2 direction = delta / length;
            Vector2 start = a + direction * from.visual.radius * (direction.y < -.55f && !from.IsRoot ? 1.36f : .85f);
            Vector2 end = b - direction * to.visual.radius * (direction.y > .55f ? 1.36f : .85f);
            float bend = Mathf.Min(14f, length * .105f);
            Vector2 control = (a + b) * .5f + new Vector2(-Mathf.Sign(delta.y), -Mathf.Sign(delta.x)) * bend;
            bool learned = progress.IsMaxed(from) && progress.Rank(to) > 0;
            bool focus = to == selected && progress.IsMaxed(from);
            Color tint = learned || focus ? tree.gold : tree.closedInk;
            tint.a = learned || focus ? .97f : progress.IsOpen(to) ? .65f : .42f;
            float width = learned || focus ? 2.4f : 1.25f;
            int steps = Mathf.Clamp(Mathf.CeilToInt(length / 3.8f), 5, 120);
            for (int i = 0; i < steps; i++)
            {
                if ((!learned || shortcut) && (i % 2 == 1)) continue;
                Vector2 p = Curve(start, control, end, (float)i / steps);
                Vector2 q = Curve(start, control, end, (i + (shortcut ? .48f : 1f)) / steps);
                Vector2 v = q - p;
                if (v.sqrMagnitude < .00001f) continue;
                Vector2 normal = new Vector2(-v.y, v.x).normalized * width * .5f;
                int index = mesh.currentVertCount;
                mesh.AddVert(p - normal, tint, Vector2.zero);
                mesh.AddVert(p + normal, tint, Vector2.zero);
                mesh.AddVert(q + normal, tint, Vector2.zero);
                mesh.AddVert(q - normal, tint, Vector2.zero);
                mesh.AddTriangle(index, index + 1, index + 2);
                mesh.AddTriangle(index + 2, index + 3, index);
            }
        }

        private static Vector2 Curve(Vector2 a, Vector2 c, Vector2 b, float t)
        {
            float s = 1f - t;
            return a * (s * s) + c * (2f * s * t) + b * (t * t);
        }
    }
}
