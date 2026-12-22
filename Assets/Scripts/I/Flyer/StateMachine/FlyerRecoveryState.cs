using UnityEngine;

namespace HUMAN.Flyer.StateMachine
{
    public class FlyerRecoveryState : FlyerBaseState
    {
        private float duration = 0.85f;
        private float timer;

        public FlyerRecoveryState(FlyerBrain brain, FlyerStateMachine stateMachine) : base(brain, stateMachine) { }

        public void SetDuration(float seconds)
        {
            duration = Mathf.Max(0.2f, seconds);
        }

        public override void Enter()
        {
            timer = duration;
            if (brain.ArmorCore != null)
            {
                brain.ArmorCore.SetCoreExposed(true);
                brain.ArmorCore.SetChargeProgress(0.65f);
            }
            if (brain.Visuals != null) brain.Visuals.SetMode(FlyerVisualMode.Exposed);
        }

        public override void Tick(float deltaTime)
        {
            brain.FaceTarget();
            timer -= deltaTime;
            if (timer <= 0f)
            {
                stateMachine.ChangeState(brain.HoverOrbitState);
            }
        }

        public override void FixedTick(float fixedDeltaTime)
        {
            if (brain.Motor != null) brain.Motor.HoverBrake(fixedDeltaTime);
        }

        public override void Exit()
        {
            if (brain.ArmorCore != null) brain.ArmorCore.SetCoreExposed(false);
        }
    }
}
