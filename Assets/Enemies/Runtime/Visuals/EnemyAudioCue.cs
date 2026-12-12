using UnityEngine;

namespace SpellMineVoxel.Enemies
{
    [DisallowMultipleComponent]
    public sealed class EnemyAudioCue : MonoBehaviour
    {
        private const float PresenceRange = 14f;
        private const float AttackRange = 20f;
        private const int PresenceVoices = 4;
        private const int CombatVoices = 8;

        [SerializeField] private AudioSource speaker;
        [SerializeField] private AudioClip presenceClip;
        [SerializeField] private AudioClip attackClip;
        [SerializeField] private AudioClip hitClip;
        [SerializeField] private AudioClip deathClip;

        private static int activePresence;
        private static int activeCombat;

        private enum Cue { None, Presence, Combat }
        private Cue current;
        private EnemyAgent enemy;
        private System.Random variation;
        private float nextPresence;
        private float nextHit;
        private bool paused;
        internal AudioClip DeathClip => deathClip;

        private void Awake()
        {
            enemy = GetComponent<EnemyAgent>();
            variation = new System.Random(GetEntityId().GetHashCode());
        }

        private void OnEnable() => nextPresence = Time.time + Vary(0.9f, 4f);

        private void Update()
        {
            if (speaker == null) return;

            if (Time.timeScale <= 0f)
            {
                if (!paused && current != Cue.None)
                {
                    speaker.Pause();
                    paused = true;
                }
                return;
            }

            if (paused)
            {
                speaker.UnPause();
                paused = false;
            }
            if ((current != Cue.None && !speaker.isPlaying) || (current == Cue.Presence && enemy != null && enemy.IsArmed))
                ReleaseVoice();

            if (presenceClip == null || current != Cue.None || Time.time < nextPresence) return;
            if (enemy == null || !enemy.IsInitialized || enemy.IsArmed ||
                activePresence >= PresenceVoices || !PlayerWithin(PresenceRange))
            {
                nextPresence = Time.time + Vary(0.7f, 1.6f);
                return;
            }

            Play(presenceClip, Cue.Presence, 0.34f, PresenceRange, 170);
            nextPresence = Time.time + Vary(5.5f, 10f);
        }

        internal void PlayAttack()
        {
            AudioClip cue = attackClip;
            if (enemy != null && enemy.Definition != null && enemy.Definition.kind != EnemyKind.Bomber)
                cue = AudioManager.Instance?.EnemyWindup(enemy.Definition.kind == EnemyKind.Archer) ?? cue;
            if (speaker == null || cue == null || Time.timeScale <= 0f || !PlayerWithin(AttackRange)) return;
            if (current == Cue.Combat && speaker.isPlaying) return;
            if (current != Cue.None && !speaker.isPlaying) ReleaseVoice();
            if (activeCombat >= CombatVoices) return;

            ReleaseVoice();
            Play(cue, Cue.Combat, 0.72f, AttackRange, 90);
            nextPresence = Mathf.Max(nextPresence, Time.time + 1.2f);
        }

        internal void PlayHit()
        {
            if (!isActiveAndEnabled || speaker == null || hitClip == null || Time.timeScale <= 0f ||
                Time.time < nextHit || !PlayerWithin(AttackRange)) return;
            if (current != Cue.Combat && activeCombat >= CombatVoices) return;

            nextHit = Time.time + 0.16f;
            ReleaseVoice();
            Play(hitClip, Cue.Combat, 0.69f, AttackRange, 85);
            nextPresence = Mathf.Max(nextPresence, Time.time + 0.8f);
        }

        private void Play(AudioClip clip, Cue cue, float volume, float range, int priority)
        {
            speaker.clip = clip;
            speaker.volume = volume * Mathf.Clamp01(SettingsStorage.Effects);
            speaker.pitch = Vary(0.93f, 1.07f);
            speaker.maxDistance = range;
            speaker.priority = priority;
            current = cue;
            if (cue == Cue.Presence) activePresence++;
            else activeCombat++;
            speaker.Play();
        }

        private bool PlayerWithin(float range)
        {
            Transform player = PlayerStats.PlayerTransform;
            return player != null && (player.position - transform.position).sqrMagnitude <= range * range;
        }

        private float Vary(float from, float to) => Mathf.Lerp(from, to, (float)variation.NextDouble());

        private void ReleaseVoice()
        {
            if (current == Cue.Presence) activePresence--;
            else if (current == Cue.Combat) activeCombat--;
            if (current != Cue.None && speaker != null) speaker.Stop();
            current = Cue.None;
        }

        private void OnDisable()
        {
            ReleaseVoice();
            paused = false;
        }
    }
}
