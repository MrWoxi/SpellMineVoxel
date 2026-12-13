using UnityEngine;

namespace SpellMineVoxel.Enemies
{
    [DisallowMultipleComponent]
    public sealed class PlayerCombat : MonoBehaviour
    {
        private const float RespawnProtectionSeconds = 3f;
        private const float RespawnFadeSeconds = 0.3f;
        private const float RecoilSeconds = 0.28f;
        private const float ShakeSeconds = 0.24f;
        private const float ShakeBeyondRadius = 10f;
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
        private Vector3 spawnPosition;
        private Quaternion spawnRotation;
        private bool holdingBody;
        private RigidbodyConstraints previousConstraints;
        private bool hasCameraOffset;
        private Vector3 cameraRestPosition;
        private Quaternion cameraRestRotation;
        private float hitSide = 1f;
        private double lastHurtSoundAt = double.NegativeInfinity;
        private double hurtStartedAt = double.NegativeInfinity;
        private double shakeStartedAt = double.NegativeInfinity;
        private float shakeStrength;
        private double deathStartedAt;
        private double respawnedAt = double.NegativeInfinity;
        private double protectedUntil;

        public bool IsDying { get; private set; }
        public bool IsProtected => IsDying || Time.timeScale <= 0f || Time.timeAsDouble < protectedUntil;

        private void Awake()
        {
            spawnPosition = transform.position;
            spawnRotation = transform.rotation;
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
            stats.IsDied += QueueRespawn;
            if (stats.Hp <= 0f) QueueRespawn();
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
                stats.IsDied -= QueueRespawn;
            }
            hud?.Hide();
        }

        private void OnBlast(Vector3 point, float radius)
        {
            if (IsDying || Time.timeScale <= 0f || !float.IsFinite(radius) || radius <= 0f) return;
            double now = Time.timeAsDouble;
            if (now - hurtStartedAt < RecoilSeconds) return;

            float distance = Vector3.Distance(target.AimPoint, point);
            float range = radius + ShakeBeyondRadius;
            if (!float.IsFinite(distance) || distance >= range) return;

            // Ricochets and split projectiles keep only the strongest remaining impulse.
            float strength = 1f - distance / range;
            if (strength <= shakeStrength * (1f - ShakeProgress(now))) return;
            shakeStrength = strength;
            shakeStartedAt = now;
        }

        private float ShakeProgress(double now) =>
            Mathf.Clamp01((float)(now - shakeStartedAt) / ShakeSeconds);

        private void ApplyHit(DamageInfo hit)
        {
            if (IsProtected || stats == null || !float.IsFinite(hit.Amount) || hit.Amount <= 0f)
                return;

            float lateral = Vector3.Dot(transform.right, hit.Point - target.AimPoint);
            if (float.IsFinite(lateral) && Mathf.Abs(lateral) > 0.05f)
                hitSide = Mathf.Sign(lateral);
            stats.Hp -= hit.Amount;
            if (stats.Hp <= 0f || IsDying) return;

            // A damaging blast already has stronger recoil. Do not play both effects.
            shakeStartedAt = double.NegativeInfinity;
            hurtStartedAt = Time.timeAsDouble;
            double now = Time.unscaledTimeAsDouble;
            if (now - lastHurtSoundAt >= HurtSoundInterval)
            {
                lastHurtSoundAt = now;
                PlaySound(hurtSound);
            }
        }

        private void QueueRespawn()
        {
            if (IsDying) return;
            IsDying = true;
            deathStartedAt = Time.unscaledTimeAsDouble;
            hurtStartedAt = shakeStartedAt = double.NegativeInfinity;
            wandInput?.SetDeathLocked(true);
            if (body != null)
            {
                previousConstraints = body.constraints;
                StopBody();
                body.constraints = RigidbodyConstraints.FreezeAll;
                holdingBody = true;
            }
            if (sound != null) sound.Stop();
            PlaySound(deathSound);
        }

        private void LateUpdate()
        {
            if (hud == null || stats == null) return;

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
                Respawn(now);
            }

            float recoil = Mathf.Clamp01(1f - (float)(Time.timeAsDouble - hurtStartedAt) / RecoilSeconds);
            if (recoil > 0f)
            {
                float eased = recoil * recoil;
                SetCameraOffset(new Vector3(-0.035f * hitSide, -0.025f, -0.075f) * eased,
                    Quaternion.Euler(-4f * eased, 0f, 5f * hitSide * eased));
            }
            else UpdateBlastCamera();

            float fade = Mathf.SmoothStep(1f, 0f, (float)(now - respawnedAt) / RespawnFadeSeconds);
            hud.SetScreenFeedback(recoil * 0.85f, fade);
            hud.UpdateFeedback(Time.timeAsDouble < protectedUntil);
        }

        private void UpdateBlastCamera()
        {
            float progress = ShakeProgress(Time.timeAsDouble);
            if (progress >= 1f)
            {
                RestoreCamera();
                return;
            }

            float amplitude = shakeStrength * (1f - progress);
            float phase = progress * 2f * Mathf.PI;
            float vertical = amplitude * Mathf.Cos(phase * 2.5f);
            float lateral = amplitude * Mathf.Sin(phase * 2f);
            SetCameraOffset(new Vector3(0.012f * lateral, 0.018f * vertical, 0f),
                Quaternion.Euler(-1.25f * vertical, 0f, 0.8f * lateral));
        }

        private void Respawn(double now)
        {
            protectedUntil = Time.timeAsDouble + RespawnProtectionSeconds;
            IsDying = false;
            respawnedAt = now;
            RestoreCamera();
            ReleaseBody();
            if (controller != null)
                controller.ResetForRespawn(spawnPosition, spawnRotation);
            else
            {
                transform.SetPositionAndRotation(spawnPosition, spawnRotation);
                if (body != null)
                {
                    body.position = spawnPosition;
                    body.rotation = spawnRotation;
                    StopBody();
                }
            }

            wandInput?.SetDeathLocked(false);
            stats.Hp = stats.MaxHp;
        }

        private void StopBody()
        {
            if (body == null || body.isKinematic) return;
            body.linearVelocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
        }

        private void ReleaseBody()
        {
            if (holdingBody && body != null) body.constraints = previousConstraints;
            holdingBody = false;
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
            IsDying = false;
            hurtStartedAt = shakeStartedAt = respawnedAt = double.NegativeInfinity;
            RestoreCamera();
            ReleaseBody();
            if (sound != null) sound.Stop();
            wandInput?.SetDeathLocked(false);
        }
    }
}
