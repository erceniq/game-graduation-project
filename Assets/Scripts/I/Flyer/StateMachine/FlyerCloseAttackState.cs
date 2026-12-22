using UnityEngine;
using HUMAN.Core;
using HUMAN.Combat;

namespace HUMAN.Flyer.StateMachine
{
    public class FlyerCloseAttackState : FlyerBaseState
    {
        private enum Phase
        {
            Telegraph,
            Lunge
        }

        private Phase phase;
        private float phaseTimer;
        private Vector2 lungeDirection;
        private bool hasDeliveredImpact;

        public FlyerCloseAttackState(FlyerBrain brain, FlyerStateMachine stateMachine) : base(brain, stateMachine) { }

        public override void Enter()
        {
            phase = Phase.Telegraph;
            phaseTimer = Mathf.Max(0.12f, brain.CloseTelegraphDuration);
            hasDeliveredImpact = false;
            lungeDirection = ComputeDirectionToTarget();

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

            if (phase == Phase.Telegraph)
            {
                brain.FaceTarget();
                lungeDirection = ComputeDirectionToTarget();
                phaseTimer -= deltaTime;

                float duration = Mathf.Max(0.05f, brain.CloseTelegraphDuration);
                float progress = Mathf.Clamp01(1f - (phaseTimer / duration));

                if (brain.ArmorCore != null) brain.ArmorCore.SetChargeProgress(progress);
                if (brain.Visuals != null) brain.Visuals.SetChargeLevel(progress);
                if (brain.WeaponSystem != null) brain.WeaponSystem.SetChargeArcVisual(true, progress);

                if (phaseTimer <= 0f)
                {
                    BeginLungePhase();
                }
            }
            else
            {
                phaseTimer -= deltaTime;
                if (!hasDeliveredImpact)
                {
                    EvaluateCloseImpact();
                }

                if (!hasDeliveredImpact && phaseTimer <= 0f)
                {
                    FinishCloseAttack(0.45f);
                }
            }
        }

        public override void FixedTick(float fixedDeltaTime)
        {
            if (brain.Motor == null) return;

            if (phase == Phase.Telegraph)
            {
                brain.Motor.HoverBrake(fixedDeltaTime);
            }
            else
            {
                if (!brain.Motor.UpdateCloseLunge(fixedDeltaTime) && !hasDeliveredImpact)
                {
                    FinishCloseAttack(0.45f);
                }
            }
        }

        private void BeginLungePhase()
        {
            phase = Phase.Lunge;
            phaseTimer = Mathf.Max(0.12f, brain.CloseLungeDuration);
            lungeDirection = ComputeDirectionToTarget();

            if (brain.WeaponSystem != null)
            {
                brain.WeaponSystem.SetChargeArcVisual(false, 0f);
                if (brain.Target != null)
                {
                    Vector3 aimPos = brain.Target.position + Vector3.up * 0.9f;
                    aimPos.z = brain.ZPositionLock;
                    brain.WeaponSystem.FireCloseShockScatter(aimPos);
                }
            }

            if (brain.Visuals != null)
            {
                brain.Visuals.SetMode(FlyerVisualMode.Evading);
            }

            if (brain.Motor != null)
            {
                brain.Motor.StartCloseLunge(lungeDirection, brain.CloseRamSpeed);
            }
        }

        private void EvaluateCloseImpact()
        {
            if (brain.Target == null) return;

            Vector3 targetCenter = brain.Target.position + Vector3.up * 0.9f;
            float dx = brain.transform.position.x - targetCenter.x;
            float dy = brain.transform.position.y - targetCenter.y;
            float hitRadius = Mathf.Max(0.8f, brain.CloseShockHitRadius);
            if ((dx * dx + dy * dy) > (hitRadius * hitRadius)) return;

            hasDeliveredImpact = true;

            Vector3 hitPoint = (brain.transform.position + targetCenter) * 0.5f;
            hitPoint.z = brain.ZPositionLock;
            Vector3 hitDir = new Vector3(lungeDirection.x, lungeDirection.y, 0f);
            if (hitDir.sqrMagnitude < 0.001f) hitDir = Vector3.left;
            hitDir.Normalize();

            DamageData dmg = new DamageData
            {
                Amount = brain.CloseShockDamage,
                PoiseDamage = 18f,
                HitPoint = hitPoint,
                HitDirection = hitDir,
                Instigator = brain.gameObject,
                IsParryable = true,
                OverrideKnockback = true,
                KnockbackForce = 4.5f
            };

            IParryable parryable = brain.Target.GetComponent<IParryable>() ?? brain.Target.GetComponentInChildren<IParryable>();
            if (parryable != null && parryable.TryParry(dmg))
            {
                if (brain.Motor != null) brain.Motor.StopCloseLunge();
                brain.ResetCloseAttackCooldown();
                brain.TriggerAerialStagger(hitPoint, -hitDir);
                return;
            }

            IDamageable damageable = brain.Target.GetComponent<IDamageable>() ?? brain.Target.GetComponentInChildren<IDamageable>();
            if (damageable != null && damageable.IsAlive)
            {
                damageable.TakeDamage(dmg);
            }
            else
            {
                brain.Target.gameObject.SendMessage("TakeDamage", dmg, SendMessageOptions.DontRequireReceiver);
            }

            if (CombatFeedbackController.HasInstance)
            {
                CombatFeedbackController.Instance.SpawnImpactSparks(hitPoint, hitDir);
            }

            if (brain.Motor != null)
            {
                brain.Motor.StopCloseLunge();
                Vector2 bounce = new Vector2(-lungeDirection.x * 5.8f, 3.2f);
                brain.Motor.ApplyAirborneKnockback(bounce);
            }

            FinishCloseAttack(0.50f);
        }

        private void FinishCloseAttack(float recoveryDuration)
        {
            brain.ResetCloseAttackCooldown();
            brain.ResetAttackCooldown(0.65f);
            brain.RecoveryState.SetDuration(recoveryDuration);
            stateMachine.ChangeState(brain.RecoveryState);
        }

        private Vector2 ComputeDirectionToTarget()
        {
            if (brain.Target == null) return new Vector2(brain.Motor != null ? brain.Motor.FacingSign : 1f, -0.25f).normalized;
            Vector2 myPos = new Vector2(brain.transform.position.x, brain.transform.position.y);
            Vector2 targetPos = new Vector2(brain.Target.position.x, brain.Target.position.y + 0.9f);
            Vector2 diff = targetPos - myPos;
            return diff.sqrMagnitude > 0.001f ? diff.normalized : Vector2.left;
        }

        public override void Exit()
        {
            if (brain.WeaponSystem != null) brain.WeaponSystem.SetChargeArcVisual(false, 0f);
            if (brain.Motor != null) brain.Motor.StopCloseLunge();
        }
    }
}
