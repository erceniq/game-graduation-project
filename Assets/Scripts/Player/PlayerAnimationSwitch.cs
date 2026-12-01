using System.Collections.Generic;
using UnityEngine;

public class PlayerAnimationSwitch : MonoBehaviour
{
    [Header("References")]
    Animator animator;

    [Header("Default Base Clips (Must match clips inside your Animator Controller)")]
    [SerializeField] private AnimationClip baseIdleLeft;
    [SerializeField] private AnimationClip baseIdleRight;
    [SerializeField] private AnimationClip baseRun;
    [SerializeField] private AnimationClip baseSprint;

    private AnimatorOverrideController overrideController;
    private List<KeyValuePair<AnimationClip, AnimationClip>> clipOverrides;
    void Awake()
    {
        animator = GetComponentInChildren<Animator>();
        overrideController = new AnimatorOverrideController(animator.runtimeAnimatorController);
        animator.runtimeAnimatorController = overrideController;
        clipOverrides = new List<KeyValuePair<AnimationClip, AnimationClip>>(4);
    }


    public void EquipAnimations(PlayerAbilityUnlocks Ability)
    {
        clipOverrides.Clear();
        clipOverrides.Add(new KeyValuePair<AnimationClip, AnimationClip>(
            baseIdleLeft, Ability.idleLeft != null ? Ability.idleLeft : baseIdleLeft));

        clipOverrides.Add(new KeyValuePair<AnimationClip, AnimationClip>(
            baseIdleRight, Ability.idleRight != null ? Ability.idleRight : baseIdleRight));

        clipOverrides.Add(new KeyValuePair<AnimationClip, AnimationClip>(
            baseRun, Ability.run != null ? Ability.run : baseRun));

        clipOverrides.Add(new KeyValuePair<AnimationClip, AnimationClip>(
            baseSprint, Ability.sprint != null ? Ability.sprint : baseSprint));

        overrideController.ApplyOverrides(clipOverrides);
    }
}


