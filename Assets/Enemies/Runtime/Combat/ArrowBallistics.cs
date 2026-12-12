using UnityEngine;

namespace SpellMineVoxel.Enemies
{
    public static class ArrowBallistics
    {
        public static bool TrySolve(Vector3 displacement, Vector3 gravity, float speed,
            out Vector3 velocity, out float flightTime)
        {
            velocity = default;
            flightTime = 0;
            float distanceSquared = displacement.sqrMagnitude;
            if (speed <= 0 || distanceSquared < 0.0001f) return false;

            // Substitute v = d/t - g*t/2 into |v| = speed. Use the shorter positive time.
            float speedTerm = speed * speed + Vector3.Dot(displacement, gravity);
            float discriminant = speedTerm * speedTerm - gravity.sqrMagnitude * distanceSquared;
            if (speedTerm <= 0 || discriminant < 0) return false;

            flightTime = Mathf.Sqrt(2 * distanceSquared / (speedTerm + Mathf.Sqrt(discriminant)));
            velocity = displacement / flightTime - gravity * (flightTime * 0.5f);
            return true;
        }

        public static Vector3 ApplySpread(Vector3 velocity, Vector2 sample, float degrees)
        {
            Vector3 forward = velocity.normalized;
            Vector3 reference = Mathf.Abs(forward.y) > 0.99f ? Vector3.right : Vector3.up;
            Vector3 right = Vector3.Cross(reference, forward).normalized;
            Vector3 up = Vector3.Cross(forward, right);
            Vector2 offset = Vector2.ClampMagnitude(sample, 1) * Mathf.Tan(degrees * Mathf.Deg2Rad);
            return (forward + right * offset.x + up * offset.y).normalized * velocity.magnitude;
        }
    }
}
