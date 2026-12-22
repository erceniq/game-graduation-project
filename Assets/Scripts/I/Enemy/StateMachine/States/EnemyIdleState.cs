using UnityEngine;

namespace HUMAN.Enemy.StateMachine.States
{

    public class EnemyIdleState : EnemyBaseState
    {
        private float idleTimer;
        private readonly float idleDuration = 2.0f;

        public EnemyIdleState(EnemyBrain brain, EnemyStateMachine stateMachine) : base(brain, stateMachine) { }

        public override void Enter()
        {
            brain.StopMovement();
            idleTimer = idleDuration;
        }

        public override void Tick(float deltaTime)
        {

            if (brain.CanAcquireTarget())
            {
                stateMachine.ChangeState(brain.ChaseState);
                return;
            }

            if (brain.PatrolWaypoints != null && brain.PatrolWaypoints.Length > 0)
            {
                idleTimer -= deltaTime;
                if (idleTimer <= 0f)
                {
                    stateMachine.ChangeState(brain.PatrolState);
                }
            }
        }
    }
}
