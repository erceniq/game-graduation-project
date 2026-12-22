using UnityEngine;

namespace HUMAN.Enemy.StateMachine.States
{

    public class EnemyStaggerState : EnemyBaseState
    {
        private float staggerTimer;

        public EnemyStaggerState(EnemyBrain brain, EnemyStateMachine stateMachine) : base(brain, stateMachine) { }

        public override void Enter()
        {
            brain.StopMovement();
            if (brain.WeaponHitbox != null)
            {
                brain.WeaponHitbox.DeactivateHitbox();
            }

            staggerTimer = brain.StaggerDuration;

            if (HUMAN.Combat.CombatFeedbackController.HasInstance)
            {
                HUMAN.Combat.CombatFeedbackController.Instance.SetSlowMotionVisuals(brain.gameObject, true, new Color(0.25f, 0.65f, 1.0f, 1.0f));
            }
        }

        public override void Exit()
        {

            if (HUMAN.Combat.CombatFeedbackController.HasInstance)
            {
                HUMAN.Combat.CombatFeedbackController.Instance.SetSlowMotionVisuals(brain.gameObject, false);
            }
        }

        public override void Tick(float deltaTime)
        {
            staggerTimer -= deltaTime;
            if (staggerTimer <= 0f)
            {

                if (brain.Target != null)
                {
                    stateMachine.ChangeState(brain.ChaseState);
                }
                else
                {
                    stateMachine.ChangeState(brain.IdleState);
                }
            }
        }
    }
}
