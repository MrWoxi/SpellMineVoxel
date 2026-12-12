using UnityEngine;

namespace SpellMineVoxel.Enemies
{
    [DisallowMultipleComponent]
    public sealed class EnemyDeathVisual : MonoBehaviour
    {
        private const float FallDuration = 0.45f;
        private const float ShrinkStart = 0.76f;
        private const float Lifetime = 1.08f;
        private const float SoundRange = 18f;
        private const int SoundVoices = 6;

        private static int activeSounds;
        private AudioSource speaker;
        private bool hasVoice;
        private bool paused;
        private double beganAt;
        private Vector3 startPosition, restPosition, startScale, tiltAxis;
        private Quaternion startRotation;

        internal void Begin(Vector3 direction, int worldMask, AudioClip clip)
        {
            beganAt = Time.timeAsDouble;
            startPosition = transform.position;
            startRotation = transform.rotation;
            startScale = transform.localScale;
            tiltAxis = Vector3.Cross(Vector3.up, direction);

            restPosition = startPosition + direction * 0.28f;
            if (Physics.Raycast(restPosition + Vector3.up * 0.3f, Vector3.down, out var support,
                3f, worldMask, QueryTriggerInteraction.Ignore))
                restPosition.y = support.point.y;
            restPosition.y += 0.38f;

            Transform listener = PlayerStats.PlayerTransform;
            if (clip == null || activeSounds >= SoundVoices || listener == null ||
                (listener.position - startPosition).sqrMagnitude > SoundRange * SoundRange) return;

            speaker = gameObject.AddComponent<AudioSource>();
            speaker.playOnAwake = false;
            speaker.clip = clip;
            speaker.volume = 0.75f * Mathf.Clamp01(SettingsStorage.Effects);
            speaker.pitch = 1f + 0.06f * direction.x;
            speaker.priority = 82;
            speaker.spatialBlend = 1f;
            speaker.minDistance = 1.7f;
            speaker.maxDistance = SoundRange;
            speaker.rolloffMode = AudioRolloffMode.Linear;
            speaker.dopplerLevel = 0f;
            activeSounds++;
            hasVoice = true;
            speaker.Play();
            SyncAudio();
        }

        private void Update()
        {
            SyncAudio();
            if (Time.deltaTime <= 0f) return;

            float elapsed = (float)(Time.timeAsDouble - beganAt);
            if (elapsed >= Lifetime)
            {
                Destroy(gameObject);
                return;
            }

            float fall = Mathf.SmoothStep(0f, 1f, elapsed / FallDuration);
            float shrink = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(ShrinkStart, Lifetime, elapsed));
            Vector3 position = Vector3.Lerp(startPosition, restPosition, fall);
            position.y += Mathf.Sin(fall * Mathf.PI) * 0.11f - 0.28f * shrink;
            transform.SetPositionAndRotation(position, Quaternion.AngleAxis(88f * fall, tiltAxis) * startRotation);
            transform.localScale = startScale * (1f - 0.92f * shrink);
        }

        private void SyncAudio()
        {
            if (!hasVoice) return;
            if (Time.timeScale <= 0f)
            {
                if (!paused) speaker.Pause();
                paused = true;
                return;
            }

            if (paused)
            {
                speaker.UnPause();
                paused = false;
            }
            if (!speaker.isPlaying) ReleaseVoice();
        }

        private void ReleaseVoice()
        {
            if (!hasVoice) return;
            activeSounds--;
            hasVoice = false;
        }

        private void OnDisable()
        {
            if (speaker != null) speaker.Stop();
            ReleaseVoice();
            paused = false;
        }
    }
}
