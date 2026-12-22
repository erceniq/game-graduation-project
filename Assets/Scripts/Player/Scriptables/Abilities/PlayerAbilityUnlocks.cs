using UnityEngine;

[CreateAssetMenu(fileName = "NewAbility", menuName = "AbilityData")]
public class PlayerAbilityUnlocks : ScriptableObject
{
    public string abilityName;
    public string description;
    public float energyCost ;
    public float abilityCoolDown;
    public Sprite abilityIcon;
    public int abilityId;

    [Header("AnimationClips")]
    public AnimationClip idleLeft;
    public AnimationClip idleRight;
    public AnimationClip run;
    public AnimationClip sprint;



    [Header("Status")]
    public bool isEquipped = false;
    public bool isUnlocked = false;
}
