using UnityEngine;

namespace SpellMineVoxel.Enemies
{
    [DisallowMultipleComponent]
    public sealed class BomberVisual : MonoBehaviour
    {
        [SerializeField] private Transform body;
        [SerializeField] private Transform ember;
        [SerializeField] private Light glow;
        [SerializeField] private AudioSource warning;

        private Vector3 bodyRest;
        private Vector3 emberRest;
        private float glowRest;
        private bool glowEnabled;
        private float warningPitch;
        private bool warningPaused;
        private bool armed;
        private bool detonated;
        private double armedAt;
        private float fuseDuration;

        private void Awake()
        {
            if (body != null) bodyRest = body.localScale;
            if (ember != null) emberRest = ember.localScale;
            if (glow != null)
            {
                glowRest = glow.intensity;
                glowEnabled = glow.enabled;
            }
            if (warning != null) warningPitch = warning.pitch;
        }

        public void Arm(float duration)
        {
            if (!isActiveAndEnabled || armed || detonated || !float.IsFinite(duration) || duration <= 0f)
                return;

            armed = true;
            armedAt = Time.timeAsDouble;
            fuseDuration = duration;

            if (glow != null) glow.enabled = true;
            if (warning != null && warning.clip != null)
            {
                warning.Play();
                SyncWarningAudio();
            }
        }

        public void Detonate()
        {
            if (!isActiveAndEnabled || detonated)
                return;

            detonated = true;
            CancelWarning();
        }

        internal void Extinguish()
        {
            CancelWarning();
            if (ember != null) ember.gameObject.SetActive(false);
        }

        private void LateUpdate()
        {
            if (!armed)
                return;

            SyncWarningAudio();
            if (Time.deltaTime <= 0f)
                return;

            float progress = Mathf.Clamp01((float)((Time.timeAsDouble - armedAt) / fuseDuration));
            float cycles = progress * (1.1f + 3.2f * progress);
            float pulse = 0.5f - 0.5f * Mathf.Cos(2f * Mathf.PI * cycles);
            if (body != null) body.localScale = bodyRest * (1f + progress * (0.24f + 0.11f * pulse));
            if (ember != null) ember.localScale = emberRest * (1f + 0.65f * progress + 0.3f * pulse);
            if (glow != null) glow.intensity = Mathf.Max(0.35f, glowRest) + 1.5f * progress + pulse;
        }

        private void SyncWarningAudio()
        {
            if (warning == null || warning.clip == null)
                return;

            if (Time.timeScale <= 0f)
            {
                if (!warningPaused)
                {
                    warning.Pause();
                    warningPaused = true;
                }
                return;
            }

            warning.pitch = Mathf.Clamp(warning.clip.length / fuseDuration * Time.timeScale, 0.01f, 3f);
            if (warningPaused)
            {
                warning.UnPause();
                warningPaused = false;
            }
        }

        private void OnDisable() => CancelWarning();

        private void CancelWarning()
        {
            if (!armed)
                return;

            armed = false;
            warningPaused = false;
            if (warning != null)
            {
                warning.Stop();
                warning.pitch = warningPitch;
            }
            if (body != null) body.localScale = bodyRest;
            if (ember != null) ember.localScale = emberRest;
            if (glow != null)
            {
                glow.intensity = glowRest;
                glow.enabled = glowEnabled;
            }
        }
    }
}
