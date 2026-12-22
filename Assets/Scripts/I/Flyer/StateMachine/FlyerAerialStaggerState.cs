using UnityEngine;
using HUMAN.Combat;

namespace HUMAN.Flyer.StateMachine
{
    public class FlyerAerialStaggerState : FlyerBaseState
    {
        private float wobbleTimer;
        private float sparkTimer;

        public FlyerAerialStaggerState(FlyerBrain brain, FlyerStateMachine stateMachine) : base(brain, stateMachine) { }

        public override void Enter()
        {
            wobbleTimer = Mathf.Clamp(brain.AirborneWobbleDuration, 0.45f, 0.90f);
            sparkTimer = 0f;

            if (brain.ArmorCore != null)
            {
                brain.ArmorCore.SetCoreExposed(true);
                brain.ArmorCore.SetChargeProgress(1f);
            }
            if (brain.Visuals != null) brain.Visuals.SetMode(FlyerVisualMode.Staggered);
            if (brain.Motor != null)
            {
                float backDir = -brain.Motor.FacingSign;
                brain.Motor.ApplyAirborneKnockback(new Vector2(backDir * 5.2f, 2.2f));
            }
        }

        public override void Tick(float deltaTime)
        {
            wobbleTimer -= deltaTime;
            sparkTimer -= deltaTime;

            if (sparkTimer <= 0f)
            {
                sparkTimer = 0.18f;
                if (CombatFeedbackController.HasInstance)
                {
                    CombatFeedbackController.Instance.SpawnImpactSparks(brain.transform.position, Vector3.up);
                }
            }

            if (wobbleTimer <= 0f)
            {
                if (brain.PoiseSystem != null) brain.PoiseSystem.ResetPoise();
                if (brain.ArmorCore != null) brain.ArmorCore.SetCoreExposed(false);

                if (brain.DetectPlayerEvadeThreat(out Vector2 evadeDir))
                {
                    brain.EvadeDashState.SetNextDashDirection(evadeDir);
                    stateMachine.ChangeState(brain.EvadeDashState);
                }
                else
                {
                    stateMachine.ChangeState(brain.HoverOrbitState);
                }
            }
        }

        public override void FixedTick(float fixedDeltaTime)
        {
            if (brain.Motor != null)
            {
                brain.Motor.UpdateAirborneWobble(fixedDeltaTime);
            }
        }

        public override void Exit()
        {
            if (brain.ArmorCore != null) brain.ArmorCore.SetCoreExposed(false);
        }
    }
}
