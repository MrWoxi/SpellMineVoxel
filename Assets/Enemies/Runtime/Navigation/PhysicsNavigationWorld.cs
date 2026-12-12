using UnityEngine;

namespace SpellMineVoxel.Enemies.Navigation
{
    public sealed class PhysicsNavigationWorld : INavigationWorld, IJumpNavigationWorld
    {
        public const float Radius = 0.35f;
        public const float Height = 1.8f;
        public const float StepHeight = 0.4f;
        private const float Skin = 0.06f;
        private readonly int mask;
        public PhysicsNavigationWorld(int mask) => this.mask = mask;

        internal Vector3 ProjectTargetToGround(Vector3 feet, Vector3 bodyCenter)
        {
            // Read support below a jumping or levitating player. This does not change hit tests.
            if (TryFindSupport(feet, Mathf.Max(0, bodyCenter.y - feet.y), 7f, out var support))
                return support;
            return feet;
        }

        public bool TryGround(Vector3 near, float up, float down, out Vector3 feet)
        {
            if (!TryFindSupport(near, up, down, out feet)) return false;
            // A center ray alone allows agents to stand on a thin edge. Check the footprint too.
            for (int i = 0; i < 4; i++)
            {
                Vector3 offset = i == 0 ? Vector3.right : i == 1 ? Vector3.left :
                    i == 2 ? Vector3.forward : Vector3.back;
                if (!Physics.Raycast(feet + offset * Radius + Vector3.up * 0.15f,
                    Vector3.down, 0.35f, mask, QueryTriggerInteraction.Ignore)) return false;
            }
            return Clear(feet);
        }

        private bool TryFindSupport(Vector3 near, float up, float down, out Vector3 feet)
        {
            feet = default;
            if (!Physics.Raycast(near + Vector3.up * up, Vector3.down, out var hit,
                up + down, mask, QueryTriggerInteraction.Ignore) || hit.normal.y < 0.7f) return false;
            feet = new Vector3(near.x, hit.point.y + Skin, near.z);
            return true;
        }

        internal bool CanAdvance(Vector3 from, Vector3 to) =>
            TryGround(to, StepHeight, StepHeight + 0.1f, out var feet) &&
            Mathf.Abs(feet.y - from.y) <= StepHeight + 0.01f;

        internal bool CanWalkToward(Vector3 from, Vector3 destination)
        {
            // Check a short stretch of route. The motor rechecks support and collisions as it moves.
            if (!TryFindSupport(from, StepHeight, StepHeight, out var start)) return false;
            Vector3 direction = destination - from;
            direction.y = 0;
            float distance = Mathf.Min(direction.magnitude, 2.5f);
            if (distance < 0.08f) return false;
            Vector3 displacement = direction.normalized * distance;
            if (Physics.CapsuleCast(start + Vector3.up * Radius, start + Vector3.up * (Height - Radius),
                Radius, displacement.normalized, distance, mask, QueryTriggerInteraction.Ignore)) return false;

            int samples = Mathf.CeilToInt(distance / 0.55f);
            for (int i = 1; i <= samples; i++)
            {
                var sample = start + displacement * (i / (float)samples);
                if (!TryFindSupport(sample, StepHeight, StepHeight, out var feet) ||
                    Mathf.Abs(feet.y - start.y) > 0.2f) return false;
            }
            return true;
        }

        private bool Clear(Vector3 feet) => !Physics.CheckCapsule(
            feet + Vector3.up * Radius, feet + Vector3.up * (Height - Radius),
            Radius, mask, QueryTriggerInteraction.Ignore);

        public bool CanTraverse(Vector3 from, Vector3 to)
        {
            if (Mathf.Abs(to.y - from.y) > StepHeight + 0.01f) return false;
            // Free air between supported endpoints is not a walking edge.
            Vector3 middle = (from + to) * 0.5f;
            if (!Physics.Raycast(middle + Vector3.up * 0.5f, Vector3.down, out var support,
                1, mask, QueryTriggerInteraction.Ignore) || support.normal.y < 0.7f ||
                Mathf.Abs(support.point.y - middle.y) > StepHeight + 0.1f) return false;
            // Raise only for a step, never over a full wall. Verify headroom at both ends.
            float top = Mathf.Max(from.y, to.y);
            Vector3 a = new Vector3(from.x, top, from.z);
            Vector3 b = new Vector3(to.x, top, to.z);
            if (!Clear(a) || !Clear(b)) return false;
            Vector3 delta = b - a;
            return delta.sqrMagnitude < 0.0001f || !Physics.CapsuleCast(
                a + Vector3.up * Radius, a + Vector3.up * (Height - Radius), Radius,
                delta.normalized, delta.magnitude, mask, QueryTriggerInteraction.Ignore);
        }

        public bool TryJump(Vector3 from, Vector3 to, float height, float distance, float speed, out JumpArc arc)
        {
            if (!JumpArc.TryCreate(from, to, height, distance, speed, out arc) || !Clear(from) || !Clear(to))
                return false;
            // Conservative inflation covers the parabola's deviation from each chord.
            const int segments = 12;
            float dt = arc.Duration / segments;
            float padding = -Physics.gravity.y * dt * dt / 8;
            Vector3 previous = from;
            for (int i = 1; i <= segments; i++)
            {
                Vector3 next = arc.PositionAt(arc.Duration * i / segments);
                Vector3 delta = next - previous;
                if (Physics.CapsuleCast(previous + Vector3.up * Radius,
                    previous + Vector3.up * (Height - Radius), Radius + padding,
                    delta.normalized, delta.magnitude, mask, QueryTriggerInteraction.Ignore)) return false;
                previous = next;
            }
            return true;
        }
    }
}
