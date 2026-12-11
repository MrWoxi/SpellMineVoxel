using UnityEngine;

public class WandAnimator : MonoBehaviour
{
    [SerializeField] Animator animator;
    [SerializeField] WandEffect wandEffect;
    [SerializeField] AudioSource MagicAudioPrefab;

    const string RightTrigger = "Right";
    const string LeftTrigger = "Left";

    bool CanAnimate => animator != null && animator.isActiveAndEnabled && wandEffect != null && wandEffect.isActiveAndEnabled;

    private void Awake()
    {
        animator = GetComponent<Animator>();
        wandEffect = GetComponent<WandEffect>();
    }
    public void OnAnimationLeft()
    {
        if (CanAnimate && wandEffect.CanUseLeft())
            animator.SetTrigger(LeftTrigger);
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
