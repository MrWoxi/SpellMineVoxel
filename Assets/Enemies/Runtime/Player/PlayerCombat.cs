using UnityEngine;

namespace SpellMineVoxel.Enemies
{
    [DisallowMultipleComponent]
    public sealed class PlayerCombat : MonoBehaviour
    {
        private const float RespawnProtectionSeconds = 3f;

        private PlayerCombatTarget target;
        private PlayerStats stats;
        private PlayerController controller;
        private PlayerWandInput wandInput;
        private PlayerHealthHud hud;
        private Vector3 spawnPosition;
        private Quaternion spawnRotation;
        private bool respawnPending;
        private double protectedUntil;

        public bool IsProtected => respawnPending || Time.timeScale <= 0f || Time.timeAsDouble < protectedUntil;

        private void Awake()
        {
            spawnPosition = transform.position;
            spawnRotation = transform.rotation;
            controller = GetComponent<PlayerController>();
            wandInput = GetComponent<PlayerWandInput>();
        }

        public void Initialize(PlayerCombatTarget target, PlayerStats stats)
        {
            if (ReferenceEquals(this.target, target) && ReferenceEquals(this.stats, stats))
                return;

            Unbind();
            this.target = target;
            this.stats = stats;
            respawnPending = false;
            if (isActiveAndEnabled)
                Bind();
        }

        private void OnEnable() => Bind();

        private void OnDisable() => Unbind();

        private void OnDestroy() => hud?.Destroy();

        private void Bind()
        {
            if (target == null || stats == null)
                return;

            hud ??= new PlayerHealthHud();
            hud.Show(stats.Hp, stats.MaxHp);
            target.HitReceived += ApplyHit;
            stats.HpUpdate += hud.SetHealth;
            stats.IsDied += QueueRespawn;
            respawnPending = stats.Hp <= 0f;
        }

        private void Unbind()
        {
            if (!ReferenceEquals(target, null))
                target.HitReceived -= ApplyHit;
            if (!ReferenceEquals(stats, null) && hud != null)
            {
                stats.HpUpdate -= hud.SetHealth;
                stats.IsDied -= QueueRespawn;
            }
            hud?.Hide();
        }

        private void ApplyHit(DamageInfo hit)
        {
            if (IsProtected || stats == null || !float.IsFinite(hit.Amount) || hit.Amount <= 0f)
                return;

            stats.Hp -= hit.Amount;
        }

        private void QueueRespawn() => respawnPending = true;

        private void LateUpdate()
        {
            // Let all death listeners observe zero health before restoring it.
            if (respawnPending && stats != null)
                Respawn();

            hud?.UpdateFeedback(Time.timeAsDouble < protectedUntil);
        }

        private void Respawn()
        {
            protectedUntil = Time.timeAsDouble + RespawnProtectionSeconds;
            respawnPending = false;
            if (wandInput != null)
                wandInput.CloseWorkshop();
            if (controller != null)
                controller.ResetForRespawn(spawnPosition, spawnRotation);
            else
                transform.SetPositionAndRotation(spawnPosition, spawnRotation);

            stats.Hp = stats.MaxHp;
        }
    }
}
