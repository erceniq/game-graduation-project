using UnityEngine;

namespace HUMAN.Flyer.StateMachine
{
    public class FlyerEvadeDashState : FlyerBaseState
    {
        private Vector2 nextDashDirection = new Vector2(1f, 0.5f);

        public FlyerEvadeDashState(FlyerBrain brain, FlyerStateMachine stateMachine) : base(brain, stateMachine) { }

        public void SetNextDashDirection(Vector2 dir)
        {
            nextDashDirection = dir.sqrMagnitude > 0.001f ? dir.normalized : new Vector2(1f, 0.5f);
        }

        public override void Enter()
        {
            brain.ResetEvadeCooldown();
            if (brain.ArmorCore != null) brain.ArmorCore.SetCoreExposed(false);
            if (brain.Visuals != null) brain.Visuals.SetMode(FlyerVisualMode.Evading);
            if (brain.Motor != null) brain.Motor.StartEvadeDash(nextDashDirection);
        }

        public override void FixedTick(float fixedDeltaTime)
        {
            if (brain.Motor == null || !brain.Motor.UpdateEvadeDash(fixedDeltaTime))
            {
                brain.RecoveryState.SetDuration(brain.RecoveryExposedDuration * 0.75f);
                stateMachine.ChangeState(brain.RecoveryState);
            }
        }

        public override void Exit()
        {
            if (brain.Motor != null) brain.Motor.StopEvadeDash();
        }
    }
}
