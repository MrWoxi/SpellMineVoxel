using UnityEngine;

namespace SpellMineVoxel.Enemies
{
    // Animate the weapon in local space so the visible bow and its launch point move together.
    public sealed class EnemyWeaponMotion : MonoBehaviour
    {
        private const float WindupEnd = 0.4f;
        private const float ReleasePoint = 0.5f;

        [SerializeField, Min(0.1f)] private float duration = 0.5f;
        [SerializeField] private Vector3 windupEuler;
        [SerializeField] private Vector3 windupOffset;
        [SerializeField] private Vector3 releaseEuler;
        [SerializeField] private Vector3 releaseOffset;

        private Vector3 restPosition;
        private Quaternion restRotation, windupRotation, releaseRotation;
        private EnemyAudioCue audioCue;
        private float startedAt;
        private bool playing;
        private bool released;

        public float ReleaseDelay => duration * ReleasePoint;
        public bool IsPlaying => playing && Time.time < startedAt + duration;
        public float BodyPose
        {
            get
            {
                if (!IsPlaying) return 0f;
                float progress = (Time.time - startedAt) / duration;
                if (progress < WindupEnd)
                    return Mathf.SmoothStep(0f, -1f, progress / WindupEnd);
                if (progress < ReleasePoint)
                    return Mathf.SmoothStep(-1f, 1f, Mathf.InverseLerp(WindupEnd, ReleasePoint, progress));
                return Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(ReleasePoint, 1f, progress));
            }
        }

        private void Awake()
        {
            restPosition = transform.localPosition;
            restRotation = transform.localRotation;
            windupRotation = Quaternion.Euler(windupEuler);
            releaseRotation = Quaternion.Euler(releaseEuler);
            audioCue = GetComponentInParent<EnemyAudioCue>();
        }

        public void Play()
        {
            startedAt = Time.time;
            playing = true;
            released = false;
        }

        public void ApplyReleasePose()
        {
            if (!playing) return;
            transform.SetLocalPositionAndRotation(restPosition + releaseOffset, releaseRotation);
            if (released) return;
            released = true;
            audioCue?.PlayAttack();
        }

        private void LateUpdate()
        {
            if (!playing || Time.deltaTime <= 0f) return;

            float progress = (Time.time - startedAt) / duration;
            if (progress < WindupEnd)
                ApplyPose(Vector3.zero, restRotation, windupOffset, windupRotation, progress / WindupEnd);
            else if (progress < ReleasePoint)
                ApplyPose(windupOffset, windupRotation, releaseOffset, releaseRotation,
                    Mathf.InverseLerp(WindupEnd, ReleasePoint, progress));
            else if (progress < 1)
                ApplyPose(releaseOffset, releaseRotation, Vector3.zero, restRotation,
                    Mathf.InverseLerp(ReleasePoint, 1, progress));
            else
                Stop();
        }

        private void ApplyPose(Vector3 from, Quaternion fromRotation, Vector3 to, Quaternion toRotation, float t)
        {
            t = Mathf.SmoothStep(0, 1, t);
            transform.SetLocalPositionAndRotation(restPosition + Vector3.Lerp(from, to, t),
                Quaternion.Slerp(fromRotation, toRotation, t));
        }

        public void Stop()
        {
            if (!playing) return;
            playing = false;
            transform.SetLocalPositionAndRotation(restPosition, restRotation);
        }

        internal void FreezePose()
        {
            playing = false;
            enabled = false;
        }

        private void OnDisable() => Stop();
    }
}
