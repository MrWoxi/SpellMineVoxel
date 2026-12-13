using UnityEngine;

namespace SpellMineVoxel.Enemies
{
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(1)]
    [RequireComponent(typeof(PlayerStats), typeof(PlayerCombatTarget))]
    public sealed class PlayerCombat : MonoBehaviour
    {
        private const float RecoilSeconds = 0.28f;
        private const float HurtSoundInterval = 0.1f;

        [SerializeField] private Camera playerCamera;
        [SerializeField] private AudioClip hurtSound;
        [SerializeField] private AudioClip deathSound;
        [SerializeField, Min(0.1f)] private float deathDuration = 1.2f;

        private PlayerCombatTarget target;
        private PlayerStats stats;
        private Rigidbody body;
        private AudioSource sound;
        private PlayerCameraFeedback cameraFeedback;
        private PlayerScreenEffects screenEffects;
        private float hitSide = 1f;
        private double lastHurtSoundAt = double.NegativeInfinity;
        private double hurtStartedAt = double.NegativeInfinity;
        private double deathStartedAt;
        private bool defeatShown;

        public bool IsDying { get; private set; }

        private void Awake()
        {
            target = GetComponent<PlayerCombatTarget>();
            stats = GetComponent<PlayerStats>();
            body = GetComponent<Rigidbody>();
            if (playerCamera == null) playerCamera = GetComponentInChildren<Camera>(true);
            cameraFeedback = new PlayerCameraFeedback(GetComponent<PlayerController>(), playerCamera);
        }

        private void OnEnable() => Bind();

        private void OnDisable()
        {
            Unbind();
            CancelFeedback();
        }

        private void OnDestroy() => screenEffects?.Destroy();

        private void Bind()
        {
            if (target == null || stats == null)
                return;

            screenEffects ??= new PlayerScreenEffects();
            screenEffects.Show();
            target.HitReceived += ApplyHit;
            target.BlastNearby += OnBlast;
            stats.Died += BeginDeath;
            if (stats.Hp <= 0f) BeginDeath();
        }

        private void Unbind()
        {
            if (!ReferenceEquals(target, null))
            {
                target.HitReceived -= ApplyHit;
                target.BlastNearby -= OnBlast;
            }
            if (!ReferenceEquals(stats, null))
                stats.Died -= BeginDeath;
            screenEffects?.Hide();
        }

        private void OnBlast(Vector3 point, float radius)
        {
            if (!IsDying) cameraFeedback.AddBlast(point, target.AimPoint, radius);
        }

        private void ApplyHit(DamageInfo hit)
        {
            if (IsDying || Time.timeScale <= 0f || stats == null || !float.IsFinite(hit.Amount) || hit.Amount <= 0f)
                return;

            float lateral = Vector3.Dot(transform.right, hit.Point - target.AimPoint);
            if (float.IsFinite(lateral) && Mathf.Abs(lateral) > 0.05f)
                hitSide = Mathf.Sign(lateral);
            stats.Hp -= hit.Amount;
            if (stats.Hp <= 0f || IsDying) return;

            hurtStartedAt = Time.timeAsDouble;
            double now = Time.unscaledTimeAsDouble;
            if (now - lastHurtSoundAt >= HurtSoundInterval)
            {
                lastHurtSoundAt = now;
                PlaySound(hurtSound);
            }
        }

        private void BeginDeath()
        {
            if (IsDying) return;
            IsDying = true;
            cameraFeedback.ClearShake();
            deathStartedAt = Time.unscaledTimeAsDouble;
            hurtStartedAt = double.NegativeInfinity;
            GameStateController.BeginDeath();
            if (body != null)
            {
                if (!body.isKinematic)
                {
                    body.linearVelocity = Vector3.zero;
                    body.angularVelocity = Vector3.zero;
                }
                body.constraints = RigidbodyConstraints.FreezeAll;
            }
            if (sound != null) sound.Stop();
            PlaySound(deathSound);
        }

        private void LateUpdate()
        {
            if (screenEffects == null || stats == null || defeatShown) return;

            double now = Time.unscaledTimeAsDouble;
            if (IsDying)
            {
                float progress = Mathf.Clamp01((float)(now - deathStartedAt) / Mathf.Max(0.1f, deathDuration));
                if (progress < 1f)
                {
                    cameraFeedback.ApplyFall(progress, hitSide);
                    screenEffects.SetScreenFeedback((1f - progress) * 0.45f,
                        Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.25f, 0.9f, progress)));
                    return;
                }
                defeatShown = true;
                screenEffects.SetScreenFeedback(0f, 1f);
                ExpeditionFinale.ShowDefeat(stats);
                return;
            }

            float recoil = Mathf.Clamp01(1f - (float)(Time.timeAsDouble - hurtStartedAt) / RecoilSeconds);
            cameraFeedback.ApplyRecoilAndShake(recoil, hitSide);

            screenEffects.SetScreenFeedback(recoil * 0.85f, 0f);
        }

        private void PlaySound(AudioClip clip)
        {
            if (clip == null) return;
            if (sound == null)
            {
                sound = gameObject.AddComponent<AudioSource>();
                sound.playOnAwake = false;
                sound.spatialBlend = 0f;
                sound.priority = 48;
            }
            sound.PlayOneShot(clip, Mathf.Clamp01(SettingsStorage.Effects));
        }

        private void CancelFeedback()
        {
            cameraFeedback.ClearShake();
            IsDying = false;
            hurtStartedAt = double.NegativeInfinity;
            cameraFeedback.Restore();
            if (sound != null) sound.Stop();
        }
    }
}
