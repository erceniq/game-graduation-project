using UnityEngine;
using HUMAN.Core;
using HUMAN.Combat;

namespace HUMAN.Flyer.StateMachine
{
    public class FlyerDeathState : FlyerBaseState
    {
        private float totalDuration;
        private float elapsed;
        private float sparkTimer;
        private bool hasExploded;
        private bool hasLanded;

        public bool HasExploded => hasExploded;
        public bool HasLanded => hasLanded;

        public FlyerDeathState(FlyerBrain brain, FlyerStateMachine stateMachine) : base(brain, stateMachine) { }

        public override void Enter()
        {
            totalDuration = Mathf.Max(0.8f, brain.DeathExplosionDelay);
            elapsed = 0f;
            sparkTimer = 0f;
            hasExploded = false;
            hasLanded = false;

            if (brain.Visuals != null) brain.Visuals.SetMode(FlyerVisualMode.Dead);
            if (brain.Motor != null)
            {
                brain.Motor.ApplyDropImpulse(new Vector2(-brain.Motor.FacingSign * 2.2f, 1.8f));
            }
            if (CombatFeedbackController.HasInstance)
            {
                CombatFeedbackController.Instance.SpawnImpactSparks(brain.transform.position, Vector3.up);
            }
        }

        public override void Tick(float deltaTime)
        {
            if (hasExploded) return;

            elapsed += deltaTime;
            float progress = Mathf.Clamp01(elapsed / totalDuration);

            if (!hasLanded && brain.Motor != null && brain.Motor.IsGrounded() && elapsed >= 0.12f)
            {
                hasLanded = true;
                if (CombatFeedbackController.HasInstance)
                {
                    CombatFeedbackController.Instance.SpawnImpactSparks(brain.transform.position, Vector3.up);
                }
            }

            if (brain.ArmorCore != null)
            {
                brain.ArmorCore.SetDeathWarningPulse(progress);
            }

            sparkTimer -= deltaTime;
            if (sparkTimer <= 0f)
            {
                sparkTimer = Mathf.Lerp(0.32f, 0.08f, progress);
                if (CombatFeedbackController.HasInstance)
                {
                    CombatFeedbackController.Instance.SpawnImpactSparks(brain.transform.position + Vector3.up * 0.15f, Vector3.up);
                }
            }

            if (elapsed >= totalDuration)
            {
                Detonate();
            }
        }

        public override void FixedTick(float fixedDeltaTime)
        {
            if (hasExploded || brain.Motor == null) return;
            if (hasLanded)
            {
                brain.Motor.StopHorizontalOnGround();
            }
            else
            {
                brain.Motor.LockZ();
            }
        }

        public void Detonate()
        {
            if (hasExploded) return;
            hasExploded = true;

            Vector3 center = brain.transform.position;
            center.z = brain.ZPositionLock;

            ApplyExplosionDamage(center);
            SpawnExplosionVFX(center);

            if (CombatFeedbackController.HasInstance)
            {
                CombatFeedbackController.Instance.TriggerPoiseBreakFeedback(center);
            }

            brain.gameObject.SetActive(false);
            Object.Destroy(brain.gameObject);
        }

        private void ApplyExplosionDamage(Vector3 center)
        {
            float radius = Mathf.Max(0.5f, brain.DeathExplosionRadius);
            Collider[] hits = Physics.OverlapSphere(center, radius, ~0, QueryTriggerInteraction.Collide);
            for (int i = 0; i < hits.Length; i++)
            {
                Collider col = hits[i];
                if (col == null || col.transform.IsChildOf(brain.transform)) continue;
                if (col.transform.root == null || !col.transform.root.CompareTag("Player")) continue;

                IDamageable damageable = col.GetComponent<IDamageable>() ?? col.GetComponentInParent<IDamageable>();
                if (damageable != null && damageable.IsAlive)
                {
                    Vector3 push = col.transform.root.position - center;
                    push.z = 0f;
                    if (push.sqrMagnitude < 0.001f) push = Vector3.left;
                    push.Normalize();

                    DamageData dmg = new DamageData
                    {
                        Amount = brain.DeathExplosionDamage,
                        PoiseDamage = 20f,
                        HitPoint = col.ClosestPoint(center),
                        HitDirection = push,
                        Instigator = brain.gameObject,
                        IsParryable = false,
                        OverrideKnockback = true,
                        KnockbackForce = brain.DeathExplosionKnockback
                    };

                    damageable.TakeDamage(dmg);
                    return;
                }
            }
        }

        private void SpawnExplosionVFX(Vector3 center)
        {
            GameObject vfx = new GameObject("FlyerExplosionVFX");
            vfx.transform.position = center;

            ParticleSystem ps = vfx.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.duration = 0.55f;
            main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.25f, 0.55f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(4.5f, 11.0f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.18f, 0.48f);
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(1.0f, 0.75f, 0.15f, 1f),
                new Color(1.0f, 0.20f, 0.04f, 1f));
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = 0.35f;

            var emission = ps.emission;
            emission.enabled = true;
            emission.rateOverTime = 0f;
            emission.SetBursts(new ParticleSystem.Burst[] { new ParticleSystem.Burst(0f, 36) });

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.35f;

            var psr = vfx.GetComponent<ParticleSystemRenderer>();
            if (psr != null)
            {
                Shader sh = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Sprites/Default");
                psr.sharedMaterial = new Material(sh);
            }

            Light flash = vfx.AddComponent<Light>();
            flash.type = LightType.Point;
            flash.color = new Color(1.0f, 0.42f, 0.08f, 1f);
            flash.range = brain.DeathExplosionRadius * 2.5f;
            flash.intensity = 14f;

            ps.Play();
            Object.Destroy(vfx, 1.1f);
        }
    }
}
