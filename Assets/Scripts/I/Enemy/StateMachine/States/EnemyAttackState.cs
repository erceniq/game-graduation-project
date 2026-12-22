using UnityEngine;

namespace HUMAN.Enemy.StateMachine.States
{

    public class EnemyAttackState : EnemyBaseState
    {
        private enum AttackPhase
        {
            Telegraph,
            Active,
            Recovery
        }

        private AttackPhase currentPhase;
        private float phaseTimer;
        private int currentComboStep = 1;
        private bool isRiposte = false;

        public int CurrentComboStep => currentComboStep;
        public bool IsRiposte => isRiposte;

        public EnemyAttackState(EnemyBrain brain, EnemyStateMachine stateMachine) : base(brain, stateMachine) { }

        public void TriggerRiposte()
        {
            isRiposte = true;
            if (stateMachine.CurrentState == this)
            {
                isRiposte = false;
                StartRiposteStep();
            }
            else
            {
                stateMachine.ChangeState(this);
            }
        }

        public override void Enter()
        {
            brain.StopMovement();
            currentComboStep = 1;

            if (isRiposte)
            {
                isRiposte = false;
                StartRiposteStep();
            }
            else
            {
                StartComboStep(currentComboStep);
            }
        }

        private void StartRiposteStep()
        {
            currentComboStep = 1;
            currentPhase = AttackPhase.Telegraph;

            phaseTimer = 0.28f;

            if (brain.WeaponHitbox != null)
            {
                brain.WeaponHitbox.SetDamage(25f, 25f, parryable: true, customKnockback: brain.Combo3FinisherKnockback);
            }

            brain.LookAtTarget();
            brain.NotifyAttackComboStep(1);
        }

        private void StartComboStep(int step)
        {
            currentComboStep = step;
            currentPhase = AttackPhase.Telegraph;

            brain.GetComboTimers(step, out float telegraph, out _, out _, out float dmg, out float poiseDmg);
            brain.GetComboHitProfile(step, out float knockbackForce, out _);
            phaseTimer = telegraph;

            if (brain.WeaponHitbox != null)
            {
                brain.WeaponHitbox.SetDamage(dmg, poiseDmg, parryable: true, customKnockback: knockbackForce);
            }

            brain.LookAtTarget();

            brain.NotifyAttackComboStep(step);
        }

        public override void Tick(float deltaTime)
        {
            phaseTimer -= deltaTime;

            switch (currentPhase)
            {
                case AttackPhase.Telegraph:
                    if (!brain.IsTargetActivelyEscaping())
                    {
                        brain.LookAtTarget();
                    }
                    if (phaseTimer <= 0f)
                    {

                        currentPhase = AttackPhase.Active;
                        brain.GetComboTimers(currentComboStep, out _, out float active, out _, out _, out _);
                        brain.GetComboHitProfile(currentComboStep, out _, out float lungeSpeed);
                        phaseTimer = active;

                        brain.StartAttackLunge(lungeSpeed, brain.ComboLungeDuration);
                        brain.NotifyAttackActive(true);
                        if (brain.WeaponHitbox != null)
                        {
                            brain.WeaponHitbox.ActivateHitbox();
                        }
                    }
                    break;

                case AttackPhase.Active:
                    if (phaseTimer <= 0f)
                    {

                        currentPhase = AttackPhase.Recovery;
                        brain.GetComboTimers(currentComboStep, out _, out _, out float recovery, out _, out _);
                        phaseTimer = recovery;

                        brain.StopAttackLunge();
                        brain.NotifyAttackActive(false);
                        if (brain.WeaponHitbox != null)
                        {
                            brain.WeaponHitbox.DeactivateHitbox();
                        }
                    }
                    break;

                case AttackPhase.Recovery:
                    if (!brain.IsTargetActivelyEscaping())
                    {
                        brain.LookAtTarget();
                    }
                    if (phaseTimer <= 0f)
                    {
                        CheckComboProgression();
                    }
                    break;
            }
        }

        private void CheckComboProgression()
        {

            if (brain.Target == null || !brain.IsAlive)
            {
                stateMachine.ChangeState(brain.IdleState);
                return;
            }

            if (brain.PoiseSystem != null && brain.PoiseSystem.IsPoiseBroken)
            {
                stateMachine.ChangeState(brain.StaggerState);
                return;
            }

            bool playerEscaping = brain.IsTargetActivelyEscaping();
            if (!playerEscaping)
            {
                brain.LookAtTarget();
            }

            float hDist = brain.GetHorizontalDistanceToTarget();

            if (currentComboStep < brain.MaxComboHits && hDist <= brain.AttackRadius * 1.15f && brain.IsTargetInFront())
            {
                StartComboStep(currentComboStep + 1);
            }
            else
            {

                if (hDist <= brain.AttackRadius)
                {

                    stateMachine.ChangeState(brain.IdleState);
                }
                else
                {
                    stateMachine.ChangeState(brain.ChaseState);
                }
            }
        }

        public override void Exit()
        {
            currentComboStep = 1;
            brain.StopAttackLunge();
            brain.NotifyAttackActive(false);
            if (brain.WeaponHitbox != null)
            {
                brain.WeaponHitbox.DeactivateHitbox();
            }
        }
    }
}
