using UnityEngine;

namespace SpellMineVoxel.Enemies
{
    internal sealed class PlayerCameraFeedback
    {
        private const float ShakeSeconds = 0.28f;

        private readonly PlayerController controller;
        private readonly Camera camera;
        private bool hasOffset;
        private Vector3 restPosition;
        private Quaternion restRotation;
        private double shakeStartedAt;
        private float shakeStrength;

        internal PlayerCameraFeedback(PlayerController controller, Camera camera)
        {
            this.controller = controller;
            this.camera = camera;
        }

        internal void AddBlast(Vector3 point, Vector3 aimPoint, float radius)
        {
            if (Time.timeScale <= 0f || !float.IsFinite(radius) || radius <= 0f) return;
            float distance = Vector3.Distance(aimPoint, point);
            float range = 10f + 2f * radius;
            if (!float.IsFinite(distance) || distance >= range) return;

            // Radius includes upgrades and flight bonuses. Each impact adds to the decayed previous one.
            float impulse = radius / (radius + 4f) * (1f - distance / range);
            double now = Time.timeAsDouble;
            shakeStrength = Mathf.Clamp01(RemainingShake(now) + impulse);
            shakeStartedAt = now;
        }

        internal void ClearShake() => shakeStrength = 0f;

        internal void ApplyRecoilAndShake(float recoil, float hitSide)
        {
            double now = Time.timeAsDouble;
            float shake = RemainingShake(now);
            if (Time.timeScale <= 0f || (recoil <= 0f && shake <= 0f))
            {
                Restore();
                return;
            }

            // Continuous phase prevents a rapid volley from constantly restarting at the same angle.
            float phase = (float)(now % 1.0) * (2f * Mathf.PI * 10f);
            float kick = recoil * recoil;
            shake *= 1f - 0.6f * kick;
            float x = Mathf.Sin(phase) * shake;
            float y = Mathf.Cos(phase) * shake;
            var offset = new Vector3(-0.035f * hitSide, -0.025f, -0.075f) * kick;
            offset += new Vector3(0.026f * x, 0.026f * y, 0f);
            SetOffset(offset, Quaternion.Euler(-4f * kick - 1.8f * y, 0f, 5f * hitSide * kick + 1.2f * x));
        }

        internal void ApplyFall(float progress, float hitSide)
        {
            float fall = Mathf.SmoothStep(0f, 1f, Mathf.Min(1f, progress / 0.72f));
            SetOffset(new Vector3(0.18f * hitSide, -0.92f, 0.1f) * fall,
                Quaternion.Euler(22f * fall, -8f * hitSide * fall, -62f * hitSide * fall));
        }

        internal void Restore()
        {
            if (!hasOffset) return;
            if (controller != null)
                controller.SetCombatCameraOffset(Vector3.zero, Quaternion.identity);
            else if (camera != null)
                camera.transform.SetLocalPositionAndRotation(restPosition, restRotation);
            hasOffset = false;
        }

        private float RemainingShake(double now) =>
            shakeStrength * Mathf.Clamp01(1f - (float)(now - shakeStartedAt) / ShakeSeconds);

        private void SetOffset(Vector3 offset, Quaternion rotation)
        {
            if (controller != null)
            {
                controller.SetCombatCameraOffset(offset, rotation);
                hasOffset = true;
                return;
            }
            if (camera == null) return;

            Transform view = camera.transform;
            if (!hasOffset)
            {
                restPosition = view.localPosition;
                restRotation = view.localRotation;
                hasOffset = true;
            }
            view.SetLocalPositionAndRotation(restPosition + offset, restRotation * rotation);
        }
    }
}
