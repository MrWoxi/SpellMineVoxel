using UnityEngine;

public class WandAnimator : MonoBehaviour
{
    [SerializeField] private Animator animator;
    [SerializeField] private AudioSource MagicAudioPrefab;

    private static readonly int DefaultState = Animator.StringToHash("Base Layer.Default");
    private static readonly int LeftState = Animator.StringToHash("Base Layer.Left");
    private static readonly int RightState = Animator.StringToHash("Base Layer.Right");
    private static readonly int CastPlaybackRate = Animator.StringToHash("CastPlaybackRate");

    private bool CanAnimate => isActiveAndEnabled && animator != null && animator.isActiveAndEnabled &&
        animator.runtimeAnimatorController != null;

    private void Awake()
    {
        if (animator == null)
            animator = GetComponent<Animator>();
    }

    public void PlayCast(bool right, float playbackRate)
    {
        if (!CanAnimate) return;
        animator.SetFloat(CastPlaybackRate, playbackRate);
        animator.Play(right ? RightState : LeftState, 0, 0f);
    }

    public void ResetPose()
    {
        if (CanAnimate)
            animator.Play(DefaultState, 0, 0f);
    }

    public void PlayFireballAudio()
    {
        if (MagicAudioPrefab != null)
            Instantiate(MagicAudioPrefab, transform.position, Quaternion.identity);
    }
}
