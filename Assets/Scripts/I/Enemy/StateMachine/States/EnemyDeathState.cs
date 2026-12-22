using UnityEngine;
using HUMAN.Combat;

namespace HUMAN.Enemy.StateMachine.States
{

    public class EnemyDeathState : EnemyBaseState
    {
        public EnemyDeathState(EnemyBrain brain, EnemyStateMachine stateMachine) : base(brain, stateMachine) { }

        public override void Enter()
        {
            brain.StopMovement();

            var cc = brain.GetComponent<CharacterController>();
            if (cc != null) cc.enabled = false;

            var rootCols = brain.GetComponents<Collider>();
            for (int i = 0; i < rootCols.Length; i++)
            {
                if (rootCols[i] != null) rootCols[i].enabled = false;
            }

            if (brain.WeaponHitbox != null)
            {
                brain.WeaponHitbox.DeactivateHitbox();
                brain.WeaponHitbox.enabled = false;
            }

            var hitboxes = brain.GetComponentsInChildren<Hitbox>(true);
            for (int i = 0; i < hitboxes.Length; i++)
            {
                if (hitboxes[i] != null)
                {
                    hitboxes[i].DeactivateHitbox();
                    hitboxes[i].enabled = false;
                }
            }

            var hurtboxes = brain.GetComponentsInChildren<Hurtbox>(true);
            for (int i = 0; i < hurtboxes.Length; i++)
            {
                if (hurtboxes[i] != null)
                {
                    hurtboxes[i].enabled = false;
                    hurtboxes[i].gameObject.SetActive(false);
                }
            }

            if (CombatFeedbackController.HasInstance)
            {
                CombatFeedbackController.Instance.SetSlowMotionVisuals(brain.gameObject, false);
            }

            if (brain.RagdollController != null)
            {
                brain.RagdollController.ActivateRagdoll(brain.LastHitDirection);
            }

            if (brain.LootDropper != null && !brain.LootDropper.HasDropped)
            {
                brain.LootDropper.DropLoot();
            }
        }

        public override void Tick(float deltaTime)
        {

        }
    }
}
