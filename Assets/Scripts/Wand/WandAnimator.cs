using UnityEngine;

public class WandAnimator : MonoBehaviour
{
    [SerializeField] Animator animator;
    [SerializeField] WandEffect wandEffect;
    [SerializeField] AudioSource MagicAudioPrefab;

    const string RightTrigger = "Right";
    const string LeftTrigger = "Left";

    private void Awake()
    {
        animator = GetComponent<Animator>();
        wandEffect = GetComponent<WandEffect>();
    }
    public void OnAnimationLeft()
    {
        animator.SetTrigger(LeftTrigger);
    }
    public void AnimationEffectLeft()
    {
        Instantiate(MagicAudioPrefab, transform.position, Quaternion.identity);
        wandEffect.EffectLeft();
    }

    public void OnAnimationRight()
    {
        animator.SetTrigger(RightTrigger);
    }
    public void AnimationEffectRight()
    {
        wandEffect.EffectRight();
    }
}
