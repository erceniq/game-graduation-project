using UnityEngine;

namespace HUMAN.Enemy.StateMachine.States
{

    public class EnemyParryState : EnemyBaseState
    {
        private readonly float parryStanceDuration;
        private float timer;

        public EnemyParryState(EnemyBrain brain, EnemyStateMachine stateMachine, float duration = 0.65f)
            : base(brain, stateMachine)
        {
            this.parryStanceDuration = duration;
        }

        public override void Enter()
        {
            brain.StopMovement();
            brain.LookAtTarget();
            brain.SetParryStanceActive(true);
            timer = parryStanceDuration;

            brain.ShowParryStanceVisual(parryStanceDuration);
        }

        public override void Tick(float deltaTime)
        {
            brain.StopMovement();
            brain.LookAtTarget();

            timer -= deltaTime;
            if (timer <= 0f)
            {
                brain.SetParryStanceActive(false);

                if (brain.GetHorizontalDistanceToTarget() <= brain.AttackRadius)
                {
                    stateMachine.ChangeState(brain.AttackState);
                }
                else
                {
                    stateMachine.ChangeState(brain.ChaseState);
                }
            }
        }

        public override void Exit()
        {
            brain.SetParryStanceActive(false);
        }
    }
}
