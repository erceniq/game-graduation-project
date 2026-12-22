using UnityEngine;

namespace HUMAN.Enemy.StateMachine.States
{

    public class EnemyPatrolState : EnemyBaseState
    {
        private int currentWaypointIndex = 0;
        private const float WaypointTolerance = 0.5f;

        public EnemyPatrolState(EnemyBrain brain, EnemyStateMachine stateMachine) : base(brain, stateMachine) { }

        public override void Tick(float deltaTime)
        {

            if (brain.CanAcquireTarget())
            {
                stateMachine.ChangeState(brain.ChaseState);
                return;
            }

            if (brain.PatrolWaypoints == null || brain.PatrolWaypoints.Length == 0)
            {
                stateMachine.ChangeState(brain.IdleState);
                return;
            }

            Transform targetWaypoint = brain.PatrolWaypoints[currentWaypointIndex];
            if (targetWaypoint == null) return;

            brain.MoveTowards(targetWaypoint.position, brain.PatrolSpeed);

            float distanceToWaypointX = Mathf.Abs(brain.transform.position.x - targetWaypoint.position.x);
            if (distanceToWaypointX <= WaypointTolerance)
            {
                currentWaypointIndex = (currentWaypointIndex + 1) % brain.PatrolWaypoints.Length;
                stateMachine.ChangeState(brain.IdleState);
            }
        }
    }
}
