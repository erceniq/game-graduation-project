using UnityEngine;

namespace HUMAN.Flyer
{
    public enum FlyerVisualMode
    {
        Hover,
        Evading,
        Charging,
        Exposed,
        Staggered,
        Grounded,
        Dead
    }

    public class FlyerProceduralVisuals : MonoBehaviour
    {
        [SerializeField] private Transform visualPivot;
        [SerializeField] private Transform wingsTransform;
        [SerializeField] private Transform coreOrbTransform;
        [SerializeField] private float maxPitchAngle = 28f;
        [SerializeField] private float maxRollAngle = 24f;
        [SerializeField] private float tiltSmoothSpeed = 14f;

        private FlyerMotor25D motor;
        private FlyerVisualMode currentMode = FlyerVisualMode.Hover;
        private Vector3 wingsBaseLocalEuler;
        private Vector3 coreOrbBaseScale = Vector3.one;
        private bool cachedBaseTransforms = false;
        private float chargeLevel = 0f;

        public void EnsureInitialized()
        {
            if (motor == null) motor = GetComponent<FlyerMotor25D>();
            if (visualPivot == null) visualPivot = transform.Find("VisualPivot");

            if (visualPivot != null && !cachedBaseTransforms)
            {
                Transform[] children = visualPivot.GetComponentsInChildren<Transform>(true);
                for (int i = 0; i < children.Length; i++)
                {
                    if (wingsTransform == null && children[i].name == "Cube.001")
                    {
                        wingsTransform = children[i];
                    }
                    else if (coreOrbTransform == null && children[i].name == "Cylinder.004")
                    {
                        coreOrbTransform = children[i];
                    }
                }

                if (wingsTransform != null) wingsBaseLocalEuler = wingsTransform.localEulerAngles;
                if (coreOrbTransform != null) coreOrbBaseScale = coreOrbTransform.localScale;
                cachedBaseTransforms = true;
            }
        }

        public void SetMode(FlyerVisualMode mode)
        {
            currentMode = mode;
            if (mode != FlyerVisualMode.Charging)
            {
                chargeLevel = 0f;
            }
        }

        public void SetChargeLevel(float progress01)
        {
            chargeLevel = Mathf.Clamp01(progress01);
        }

        private void LateUpdate()
        {
            if (visualPivot == null) return;

            float dt = Time.deltaTime;
            Vector2 vel = motor != null ? motor.CurrentVelocity2D : Vector2.zero;
            float facing = motor != null ? motor.FacingSign : 1f;

            Quaternion targetPivotRot = Quaternion.identity;
            Vector3 targetPivotPos = Vector3.zero;

            switch (currentMode)
            {
                case FlyerVisualMode.Hover:
                case FlyerVisualMode.Exposed:
                {
                    float forwardSpeed = vel.x * facing;
                    float pitch = Mathf.Clamp(forwardSpeed * 2.2f - vel.y * 2.5f, -maxPitchAngle, maxPitchAngle);
                    float roll = Mathf.Clamp(-vel.x * 1.4f, -maxRollAngle, maxRollAngle);
                    targetPivotRot = Quaternion.Euler(pitch, 0f, roll);
                    targetPivotPos = new Vector3(0f, Mathf.Sin(Time.time * 4.5f) * 0.06f, 0f);
                    break;
                }
                case FlyerVisualMode.Evading:
                {
                    float forwardSpeed = vel.x * facing;
                    float pitch = Mathf.Clamp(forwardSpeed * 2.8f, -34f, 34f);
                    float roll = Mathf.Clamp(-vel.y * 2.2f, -28f, 28f);
                    targetPivotRot = Quaternion.Euler(pitch, 0f, roll);
                    break;
                }
                case FlyerVisualMode.Charging:
                {
                    float shudder = Mathf.Sin(Time.time * 55f) * (0.025f * chargeLevel);
                    targetPivotRot = Quaternion.Euler(-8f * chargeLevel, 0f, Mathf.Sin(Time.time * 42f) * 3.5f * chargeLevel);
                    targetPivotPos = new Vector3(shudder, shudder * 0.5f, 0f);
                    break;
                }
                case FlyerVisualMode.Staggered:
                {
                    targetPivotRot = Quaternion.Euler(
                        Mathf.Sin(Time.time * 28f) * 30f,
                        Mathf.Cos(Time.time * 21f) * 18f,
                        Mathf.Sin(Time.time * 34f) * 38f);
                    targetPivotPos = new Vector3(
                        Mathf.Sin(Time.time * 40f) * 0.08f,
                        Mathf.Cos(Time.time * 32f) * 0.06f,
                        0f);
                    break;
                }
                case FlyerVisualMode.Grounded:
                {
                    targetPivotRot = Quaternion.Euler(22f, 0f, 18f + Mathf.Sin(Time.time * 14f) * 3f);
                    break;
                }
                case FlyerVisualMode.Dead:
                {
                    targetPivotRot = Quaternion.Euler(
                        38f + Mathf.Sin(Time.time * 22f) * 14f,
                        Mathf.Cos(Time.time * 16f) * 12f,
                        28f + Mathf.Sin(Time.time * 26f) * 18f);
                    break;
                }
            }

            visualPivot.localRotation = Quaternion.Slerp(visualPivot.localRotation, targetPivotRot, dt * tiltSmoothSpeed);
            visualPivot.localPosition = Vector3.Lerp(visualPivot.localPosition, targetPivotPos, dt * 12f);

            if (wingsTransform != null && cachedBaseTransforms)
            {
                float wingFlutter = currentMode == FlyerVisualMode.Hover || currentMode == FlyerVisualMode.Evading
                    ? Mathf.Sin(Time.time * (currentMode == FlyerVisualMode.Evading ? 24f : 8f)) * 4.5f
                    : (currentMode == FlyerVisualMode.Charging ? -10f * chargeLevel : 0f);
                wingsTransform.localEulerAngles = wingsBaseLocalEuler + new Vector3(wingFlutter, 0f, 0f);
            }

            if (coreOrbTransform != null && cachedBaseTransforms)
            {
                float pulse = currentMode == FlyerVisualMode.Charging
                    ? (1f + 0.55f * chargeLevel + Mathf.Sin(Time.time * 36f) * 0.12f)
                    : (currentMode == FlyerVisualMode.Exposed ? (1.25f + Mathf.Sin(Time.time * 16f) * 0.15f) : 1f);
                coreOrbTransform.localScale = coreOrbBaseScale * pulse;
            }
        }
    }
}
