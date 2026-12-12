using UnityEngine;

namespace SpellMineVoxel.Enemies.Navigation
{
    public readonly struct JumpArc
    {
        public readonly Vector3 Start, End, Velocity;
        public readonly float Duration;
        private readonly float gravity;

        public JumpArc(Vector3 start, Vector3 end, Vector3 velocity, float duration, float gravity)
        { Start = start; End = end; Velocity = velocity; Duration = duration; this.gravity = gravity; }

        public Vector3 PositionAt(float time) => Start + Velocity * time +
            Vector3.down * (0.5f * gravity * time * time);

        public static bool TryCreate(Vector3 start, Vector3 end, float height, float maxDistance,
            float speed, out JumpArc arc)
        {
            arc = default;
            float gravity = -Physics.gravity.y;
            Vector3 horizontal = end - start; horizontal.y = 0;
            float rise = end.y - start.y;
            if (gravity <= 0 || height <= 0 || rise > height - 0.1f || rise < -height ||
                horizontal.magnitude > maxDistance || horizontal.sqrMagnitude < 0.01f) return false;
            float upSpeed = Mathf.Sqrt(2 * gravity * height);
            float duration = (upSpeed + Mathf.Sqrt(upSpeed * upSpeed - 2 * gravity * rise)) / gravity;
            if (horizontal.magnitude / duration > speed) return false;
            arc = new JumpArc(start, end, horizontal / duration + Vector3.up * upSpeed, duration, gravity);
            return true;
        }
    }

    public readonly struct NavigationWaypoint
    {
        public readonly Vector3 Position;
        public readonly bool RequiresJump;
        public NavigationWaypoint(Vector3 position, bool jump) { Position = position; RequiresJump = jump; }
    }

    public interface IJumpNavigationWorld
    {
        bool TryJump(Vector3 from, Vector3 to, float height, float distance, float speed, out JumpArc arc);
    }
}
