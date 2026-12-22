using UnityEngine;

namespace HUMAN.Flyer.StateMachine
{
    public class FlyerHoverOrbitState : FlyerBaseState
    {
        public FlyerHoverOrbitState(FlyerBrain brain, FlyerStateMachine stateMachine) : base(brain, stateMachine) { }

        public override void Enter()
        {
            if (brain.ArmorCore != null) brain.ArmorCore.SetCoreExposed(false);
            if (brain.Visuals != null) brain.Visuals.SetMode(FlyerVisualMode.Hover);
            if (brain.Motor != null) brain.Motor.SetAirbornePhysics(true);
            if (brain.WeaponSystem != null) brain.WeaponSystem.SetChargeArcVisual(false, 0f);
        }

        public override void Tick(float deltaTime)
        {
            if (brain.Target == null) return;

            brain.FaceTarget();

            float dist = brain.GetDistance2DToTarget();

            if (dist <= brain.CloseAttackRange && brain.IsCloseAttackReady)
            {
                stateMachine.ChangeState(brain.CloseAttackState);
                return;
            }

            if (brain.DetectPlayerEvadeThreat(out Vector2 evadeDir))
            {
                brain.EvadeDashState.SetNextDashDirection(evadeDir);
                stateMachine.ChangeState(brain.EvadeDashState);
                return;
            }

            if (brain.IsAttackReady && dist <= brain.DetectionRadius)
            {
                if (FlyerSquadCoordinator.Instance != null && FlyerSquadCoordinator.Instance.TryAcquireAttackToken(brain))
                {
                    stateMachine.ChangeState(brain.ChargeAttackState);
                    return;
                }
            }
        }

        public override void FixedTick(float fixedDeltaTime)
        {
            if (brain.Motor == null) return;

            if (brain.Target == null || brain.GetDistance2DToTarget() > brain.DetectionRadius * 1.35f)
            {
                brain.Motor.HoverBrake(fixedDeltaTime);
                return;
            }

            Vector2 slotPos = FlyerSquadCoordinator.Instance != null
                ? FlyerSquadCoordinator.Instance.GetAssignedSlotPosition(brain, brain.Target, brain.OrbitRadiusX, brain.OrbitHeightOffset)
                : new Vector2(brain.Target.position.x + brain.OrbitRadiusX, brain.Target.position.y + brain.OrbitHeightOffset);

            brain.Motor.SteerOrbit(brain, slotPos, fixedDeltaTime);
        }
    }
}
