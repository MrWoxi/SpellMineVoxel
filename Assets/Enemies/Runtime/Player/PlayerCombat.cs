using UnityEngine;

namespace SpellMineVoxel.Enemies
{
    [DisallowMultipleComponent]
    public sealed class PlayerCombat : MonoBehaviour
    {
        private const float RecoilSeconds = 0.28f;
        private const float ShakeSeconds = 0.28f;
        private const float HurtSoundInterval = 0.1f;

        [SerializeField] private Camera playerCamera;
        [SerializeField] private AudioClip hurtSound;
        [SerializeField] private AudioClip deathSound;
        [SerializeField, Min(0.1f)] private float deathDuration = 1.2f;

        private PlayerCombatTarget target;
        private PlayerStats stats;
        private PlayerController controller;
        private PlayerWandInput wandInput;
        private Rigidbody body;
        private AudioSource sound;
        private PlayerHealthHud hud;
        private bool hasCameraOffset;
        private Vector3 cameraRestPosition;
        private Quaternion cameraRestRotation;
        private float hitSide = 1f;
        private double lastHurtSoundAt = double.NegativeInfinity;
        private double hurtStartedAt = double.NegativeInfinity;
        private double shakeStartedAt;
        private float shakeStrength;
        private double deathStartedAt;
        private bool defeatShown;

        public bool IsDying { get; private set; }

        private void Awake()
        {
            controller = GetComponent<PlayerController>();
            wandInput = GetComponent<PlayerWandInput>();
            body = GetComponent<Rigidbody>();
            if (playerCamera == null) playerCamera = GetComponentInChildren<Camera>(true);
        }

        public void Initialize(PlayerCombatTarget target, PlayerStats stats)
        {
            if (ReferenceEquals(this.target, target) && ReferenceEquals(this.stats, stats))
                return;

            Unbind();
            CancelFeedback();
            this.target = target;
            this.stats = stats;
            if (isActiveAndEnabled)
                Bind();
        }

        private void OnEnable() => Bind();

        private void OnDisable()
        {
            Unbind();
            CancelFeedback();
        }

        private void OnDestroy() => hud?.Destroy();

        private void Bind()
        {
            if (target == null || stats == null)
                return;

            hud ??= new PlayerHealthHud();
            hud.Show(stats.Hp, stats.MaxHp);
            target.HitReceived += ApplyHit;
            target.BlastNearby += OnBlast;
            stats.HpUpdate += hud.SetHealth;
            stats.IsDied += BeginDeath;
            if (stats.Hp <= 0f) BeginDeath();
        }

        private void Unbind()
        {
            if (!ReferenceEquals(target, null))
            {
                target.HitReceived -= ApplyHit;
                target.BlastNearby -= OnBlast;
            }
            if (!ReferenceEquals(stats, null) && hud != null)
            {
                stats.HpUpdate -= hud.SetHealth;
                stats.IsDied -= BeginDeath;
            }
            hud?.Hide();
        }

        private float RemainingShake(double now) =>
            shakeStrength * Mathf.Clamp01(1f - (float)(now - shakeStartedAt) / ShakeSeconds);

        private void OnBlast(Vector3 point, float radius)
        {
            if (IsDying || Time.timeScale <= 0f || !float.IsFinite(radius) || radius <= 0f) return;
            float distance = Vector3.Distance(target.AimPoint, point);
            float range = 10f + 2f * radius;
            if (!float.IsFinite(distance) || distance >= range) return;

            // Radius includes upgrades and flight bonuses. Each impact adds to the decayed previous one.
            float impulse = radius / (radius + 4f) * (1f - distance / range);
            double now = Time.timeAsDouble;
            shakeStrength = Mathf.Clamp01(RemainingShake(now) + impulse);
            shakeStartedAt = now;
        }

        private void ApplyCameraFeedback(float recoil)
        {
            double now = Time.timeAsDouble;
            float shake = RemainingShake(now);
            if (Time.timeScale <= 0f || (recoil <= 0f && shake <= 0f))
            {
                RestoreCamera();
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
            SetCameraOffset(offset, Quaternion.Euler(-4f * kick - 1.8f * y, 0f, 5f * hitSide * kick + 1.2f * x));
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
            shakeStrength = 0f;
            deathStartedAt = Time.unscaledTimeAsDouble;
            hurtStartedAt = double.NegativeInfinity;
            if (wandInput != null) wandInput.LockForDeath();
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
            if (hud == null || stats == null || defeatShown) return;

            double now = Time.unscaledTimeAsDouble;
            if (IsDying)
            {
                float progress = Mathf.Clamp01((float)(now - deathStartedAt) / Mathf.Max(0.1f, deathDuration));
                if (progress < 1f)
                {
                    float fall = Mathf.SmoothStep(0f, 1f, Mathf.Min(1f, progress / 0.72f));
                    SetCameraOffset(new Vector3(0.18f * hitSide, -0.92f, 0.1f) * fall,
                        Quaternion.Euler(22f * fall, -8f * hitSide * fall, -62f * hitSide * fall));
                    hud.SetScreenFeedback((1f - progress) * 0.45f,
                        Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.25f, 0.9f, progress)));
                    return;
                }
                defeatShown = true;
                hud.SetScreenFeedback(0f, 1f);
                ExpeditionFinale.ShowDefeat(stats);
                return;
            }

            float recoil = Mathf.Clamp01(1f - (float)(Time.timeAsDouble - hurtStartedAt) / RecoilSeconds);
            ApplyCameraFeedback(recoil);

            hud.SetScreenFeedback(recoil * 0.85f, 0f);
            hud.UpdateFeedback();
        }

        private void SetCameraOffset(Vector3 offset, Quaternion rotation)
        {
            if (controller != null)
            {
                controller.SetCombatCameraOffset(offset, rotation);
                hasCameraOffset = true;
                return;
            }
            if (playerCamera == null) return;

            Transform view = playerCamera.transform;
            if (!hasCameraOffset)
            {
                cameraRestPosition = view.localPosition;
                cameraRestRotation = view.localRotation;
                hasCameraOffset = true;
            }
            view.SetLocalPositionAndRotation(cameraRestPosition + offset, cameraRestRotation * rotation);
        }

        private void RestoreCamera()
        {
            if (!hasCameraOffset) return;
            if (controller != null)
                controller.SetCombatCameraOffset(Vector3.zero, Quaternion.identity);
            else if (playerCamera != null)
                playerCamera.transform.SetLocalPositionAndRotation(cameraRestPosition, cameraRestRotation);
            hasCameraOffset = false;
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
            shakeStrength = 0f;
            IsDying = false;
            hurtStartedAt = double.NegativeInfinity;
            RestoreCamera();
            if (sound != null) sound.Stop();
        }
    }
}
