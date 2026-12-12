using UnityEngine;

public class WandAnimator : MonoBehaviour
{
    [SerializeField] Animator animator;
    [SerializeField] WandEffect wandEffect;
    [SerializeField] AudioSource MagicAudioPrefab;

    const string RightTrigger = "Right";
    const string LeftTrigger = "Left";
    static readonly int LeftPlaybackRate = Animator.StringToHash("LeftPlaybackRate");
    private PlayerStats playerStats;

    bool CanAnimate => animator != null && animator.isActiveAndEnabled && wandEffect != null && wandEffect.isActiveAndEnabled;

    private void Awake()
    {
        animator = GetComponent<Animator>();
        wandEffect = GetComponent<WandEffect>();
        playerStats = GetComponentInParent<PlayerStats>();
    }
    public void OnAnimationLeft()
    {
        if (CanAnimate && wandEffect.CanUseLeft())
        {
            // Keep faster casts from getting stuck behind the wand's recovery animation.
            animator.SetFloat(LeftPlaybackRate, playerStats != null ? Mathf.Max(1f, playerStats.SpeedAttackInSecond) : 1f);
            animator.SetTrigger(LeftTrigger);
        }
    }
    public void AnimationEffectLeft()
    {
        if (CanAnimate && wandEffect.TryEffectLeft() && MagicAudioPrefab != null)
            Instantiate(MagicAudioPrefab, transform.position, Quaternion.identity);
    }

    public void OnAnimationRight()
    {
        if (CanAnimate)
            animator.SetTrigger(RightTrigger);
    }
    public void AnimationEffectRight()
    {
        if (CanAnimate)
            wandEffect.EffectRight();
    }
}
