using UnityEngine;

namespace HUMAN.Flyer.StateMachine
{
    public class FlyerChargeAttackState : FlyerBaseState
    {
        private enum Phase
        {
            Charging,
            Firing
        }

        private Phase phase;
        private float chargeTimer;
        private float burstTimer;
        private int shotsRemaining;
        private bool isHazardAttack;

        public FlyerChargeAttackState(FlyerBrain brain, FlyerStateMachine stateMachine) : base(brain, stateMachine) { }

        public override void Enter()
        {
            phase = Phase.Charging;
            chargeTimer = brain.ChargeTelegraphDuration;
            isHazardAttack = brain.ShouldUseHazardAttack();
            shotsRemaining = isHazardAttack ? 1 : Mathf.Max(1, brain.BurstCount);
            burstTimer = 0f;

            if (brain.ArmorCore != null)
            {
                brain.ArmorCore.SetCoreExposed(true);
                brain.ArmorCore.SetChargeProgress(0f);
            }
            if (brain.Visuals != null)
            {
                brain.Visuals.SetMode(FlyerVisualMode.Charging);
                brain.Visuals.SetChargeLevel(0f);
            }
            if (brain.WeaponSystem != null)
            {
                brain.WeaponSystem.SetChargeArcVisual(true, 0f);
            }
        }

        public override void Tick(float deltaTime)
        {
            if (brain.Target == null)
            {
                stateMachine.ChangeState(brain.HoverOrbitState);
                return;
            }

            brain.FaceTarget();

            if (phase == Phase.Charging)
            {
                chargeTimer -= deltaTime;
                float duration = Mathf.Max(0.05f, brain.ChargeTelegraphDuration);
                float progress = Mathf.Clamp01(1f - (chargeTimer / duration));

                if (brain.ArmorCore != null) brain.ArmorCore.SetChargeProgress(progress);
                if (brain.Visuals != null) brain.Visuals.SetChargeLevel(progress);
                if (brain.WeaponSystem != null) brain.WeaponSystem.SetChargeArcVisual(true, progress);

                if (chargeTimer <= 0f)
                {
                    phase = Phase.Firing;
                    burstTimer = 0f;
                    if (brain.WeaponSystem != null) brain.WeaponSystem.SetChargeArcVisual(false, 0f);
                }
            }
            else
            {
                burstTimer -= deltaTime;
                if (burstTimer <= 0f && shotsRemaining > 0)
                {
                    FireOneShot();
                    shotsRemaining--;
                    burstTimer = brain.BurstInterval;
                }

                if (shotsRemaining <= 0)
                {
                    brain.ResetAttackCooldown();
                    brain.RecoveryState.SetDuration(brain.RecoveryExposedDuration);
                    stateMachine.ChangeState(brain.RecoveryState);
                }
            }
        }

        public override void FixedTick(float fixedDeltaTime)
        {
            if (brain.Motor != null) brain.Motor.HoverBrake(fixedDeltaTime);
        }

        private void FireOneShot()
        {
            if (brain.WeaponSystem == null || brain.Target == null) return;

            Vector3 aimPos = brain.Target.position + Vector3.up * 0.9f;
            aimPos.z = brain.ZPositionLock;

            if (isHazardAttack)
            {
                brain.WeaponSystem.FireHazardBolt(brain.Target.position);
            }
            else
            {
                float spread = brain.BurstCount > 1 ? ((shotsRemaining - 2) * 3.5f) : 0f;
                brain.WeaponSystem.FirePlasmaBolt(aimPos, spread);
            }
        }

        public override void Exit()
        {
            if (brain.WeaponSystem != null) brain.WeaponSystem.SetChargeArcVisual(false, 0f);
            if (FlyerSquadCoordinator.HasInstance)
            {
                FlyerSquadCoordinator.Instance.ReleaseAttackToken(brain);
            }
        }
    }
}
