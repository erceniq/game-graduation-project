using UnityEngine;

namespace HUMAN.Enemy.StateMachine.States
{

    public class EnemyChaseState : EnemyBaseState
    {
        public EnemyChaseState(EnemyBrain brain, EnemyStateMachine stateMachine) : base(brain, stateMachine) { }

        public override void Tick(float deltaTime)
        {
            if (brain.Target == null)
            {
                stateMachine.ChangeState(brain.IdleState);
                return;
            }

            float distanceToTarget = brain.GetDistanceToTarget();
            float horizontalDistance = brain.GetHorizontalDistanceToTarget();

            if (distanceToTarget <= brain.LoseTargetRadius && brain.IsProvokedByPlayerDamage)
            {
                brain.ClearProvokedAggro();
            }

            if (distanceToTarget > brain.LoseTargetRadius && !brain.IsProvokedByPlayerDamage)
            {
                brain.StopMovement();
                stateMachine.ChangeState(brain.IdleState);
                return;
            }

            if (horizontalDistance <= brain.StoppingDistance || distanceToTarget <= brain.AttackRadius)
            {
                brain.ClearProvokedAggro();
                brain.StopMovement();
                stateMachine.ChangeState(brain.AttackState);
                return;
            }

            float targetSide = brain.transform.position.x >= brain.Target.position.x ? 1f : -1f;
            Vector3 chaseDestination = new Vector3(
                brain.Target.position.x + targetSide * brain.StoppingDistance,
                brain.Target.position.y,
                brain.transform.position.z
            );

            brain.MoveTowards(chaseDestination, brain.ChaseSpeed);
        }
    }
}
