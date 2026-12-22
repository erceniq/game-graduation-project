using UnityEngine;
using HUMAN.Combat;

namespace HUMAN.Flyer.StateMachine
{
    public class FlyerGroundedState : FlyerBaseState
    {
        private float timer;
        private float sparkTimer;

        public FlyerGroundedState(FlyerBrain brain, FlyerStateMachine stateMachine) : base(brain, stateMachine) { }

        public override void Enter()
        {
            timer = brain.GroundedStaggerDuration;
            sparkTimer = 0.25f;

            if (brain.ArmorCore != null)
            {
                brain.ArmorCore.SetCoreExposed(true);
                brain.ArmorCore.SetChargeProgress(1f);
            }
            if (brain.Visuals != null) brain.Visuals.SetMode(FlyerVisualMode.Grounded);
        }

        public override void Tick(float deltaTime)
        {
            timer -= deltaTime;
            sparkTimer -= deltaTime;

            if (sparkTimer <= 0f)
            {
                sparkTimer = 0.45f;
                if (CombatFeedbackController.HasInstance)
                {
                    CombatFeedbackController.Instance.SpawnImpactSparks(brain.transform.position + Vector3.up * 0.25f, Vector3.up);
                }
            }

            if (timer <= 0f)
            {
                if (brain.PoiseSystem != null) brain.PoiseSystem.ResetPoise();
                if (brain.Motor != null) brain.Motor.SetAirbornePhysics(true);
                stateMachine.ChangeState(brain.HoverOrbitState);
            }
        }

        public override void FixedTick(float fixedDeltaTime)
        {
            if (brain.Motor != null) brain.Motor.StopHorizontalOnGround();
        }
    }
}
