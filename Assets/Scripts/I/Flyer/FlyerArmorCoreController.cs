using UnityEngine;

namespace HUMAN.Flyer
{
    public class FlyerArmorCoreController : MonoBehaviour
    {
        [Header("Zone References")]
        [SerializeField] private Collider armorShellCollider;
        [SerializeField] private Collider coreWeakpointCollider;
        [SerializeField] private Renderer[] coreRenderers;
        [SerializeField] private Light chargeLight;

        [Header("Holographic Hex Shield")]
        [SerializeField] private Transform armorShieldVisual;
        [SerializeField] private Renderer shieldDishRenderer;
        [SerializeField] private LineRenderer shieldRimRing;
        [SerializeField] private LineRenderer emitterArcLeft;
        [SerializeField] private LineRenderer emitterArcRight;
        [SerializeField] private Transform muzzleTipLeft;
        [SerializeField] private Transform muzzleTipRight;
        [SerializeField] private Color shieldTintColor = new Color(0.24f, 0.78f, 1.0f, 0.44f);
        [SerializeField] private Color shieldDeflectColor = new Color(0.65f, 0.96f, 1.0f, 0.85f);

        [Header("Core Glow Colors")]
        [SerializeField] private Color closedCoreColor = new Color(0.14f, 0.16f, 0.19f, 1f);
        [SerializeField] private Color chargingCoreColor = new Color(1.0f, 0.55f, 0.08f, 1f);
        [SerializeField] private Color exposedCoreColor = new Color(1.0f, 0.20f, 0.08f, 1f);

        private MaterialPropertyBlock propBlock;
        private MaterialPropertyBlock shieldPropBlock;
        private bool isCoreExposed = false;
        private float chargeProgress = 0f;
        private float shieldVisibility01 = 1f;
        private float deflectFlashTimer = 0f;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        public bool IsCoreExposed => isCoreExposed;
        public bool IsArmorClosed => !isCoreExposed;
        public Transform ArmorShieldVisual => armorShieldVisual;
        public bool IsShieldVisualActive => armorShieldVisual != null && armorShieldVisual.gameObject.activeSelf;

        public void EnsureInitialized()
        {
            if (propBlock == null) propBlock = new MaterialPropertyBlock();
            if (shieldPropBlock == null) shieldPropBlock = new MaterialPropertyBlock();

            if (armorShellCollider == null)
            {
                Transform t = transform.Find("Armor_Shell");
                if (t != null) armorShellCollider = t.GetComponent<Collider>();
            }

            if (coreWeakpointCollider == null)
            {
                Transform t = transform.Find("Core_Weakpoint");
                if (t != null) coreWeakpointCollider = t.GetComponent<Collider>();
            }

            if (chargeLight == null && coreWeakpointCollider != null)
            {
                chargeLight = coreWeakpointCollider.GetComponentInChildren<Light>(true);
            }

            if (muzzleTipLeft == null || muzzleTipRight == null)
            {
                Transform mc = transform.Find("MuzzleCenter");
                if (mc != null)
                {
                    if (muzzleTipLeft == null) muzzleTipLeft = mc.Find("MuzzleTip_L");
                    if (muzzleTipRight == null) muzzleTipRight = mc.Find("MuzzleTip_R");
                }
            }

            if (armorShieldVisual == null)
            {
                armorShieldVisual = transform.Find("VisualPivot/ArmorShieldVisual") ?? transform.Find("ArmorShieldVisual");
            }

            if (armorShieldVisual != null)
            {
                if (shieldDishRenderer == null)
                {
                    Transform dishT = armorShieldVisual.Find("ShieldDish");
                    if (dishT != null) shieldDishRenderer = dishT.GetComponent<Renderer>();
                }
                if (shieldRimRing == null)
                {
                    Transform rimT = armorShieldVisual.Find("ShieldRimRing");
                    if (rimT != null) shieldRimRing = rimT.GetComponent<LineRenderer>();
                }
                if (emitterArcLeft == null)
                {
                    Transform arcL = armorShieldVisual.Find("EmitterArc_L");
                    if (arcL != null) emitterArcLeft = arcL.GetComponent<LineRenderer>();
                }
                if (emitterArcRight == null)
                {
                    Transform arcR = armorShieldVisual.Find("EmitterArc_R");
                    if (arcR != null) emitterArcRight = arcR.GetComponent<LineRenderer>();
                }
            }

            if (coreRenderers == null || coreRenderers.Length == 0)
            {
                var found = new System.Collections.Generic.List<Renderer>();
                var all = GetComponentsInChildren<Renderer>(true);
                for (int i = 0; i < all.Length; i++)
                {
                    if (all[i].name == "Cylinder.002" || all[i].name == "Cylinder.004")
                    {
                        found.Add(all[i]);
                    }
                }
                coreRenderers = found.ToArray();
            }

            SetCoreExposed(false);
            shieldVisibility01 = 1f;
            UpdateShieldVisuals(0f);
        }

        private void Update()
        {
            if (deflectFlashTimer > 0f)
            {
                deflectFlashTimer = Mathf.Max(0f, deflectFlashTimer - Time.deltaTime);
            }

            float targetVis = isCoreExposed ? 0f : 1f;
            shieldVisibility01 = Mathf.MoveTowards(shieldVisibility01, targetVis, Time.deltaTime * 12f);
            UpdateShieldVisuals(Time.time);
        }

        public void PulseShieldDeflect()
        {
            deflectFlashTimer = 0.24f;
        }

        public void SetCoreExposed(bool exposed)
        {
            isCoreExposed = exposed;

            if (armorShellCollider != null)
            {
                armorShellCollider.enabled = !exposed;
                armorShellCollider.gameObject.tag = exposed ? "Untagged" : "Reflective";
            }

            if (coreWeakpointCollider != null)
            {
                coreWeakpointCollider.enabled = exposed;
            }

            if (!exposed)
            {
                chargeProgress = 0f;
            }

            ApplyCoreVisuals();
        }

        public void SetChargeProgress(float progress01)
        {
            chargeProgress = Mathf.Clamp01(progress01);
            ApplyCoreVisuals();
        }

        public void SetAllCombatCollidersEnabled(bool enabled)
        {
            if (armorShellCollider != null)
            {
                armorShellCollider.enabled = enabled && !isCoreExposed;
            }
            if (coreWeakpointCollider != null)
            {
                coreWeakpointCollider.enabled = enabled && isCoreExposed;
            }
            if (!enabled)
            {
                if (chargeLight != null) chargeLight.enabled = false;
                if (armorShieldVisual != null) armorShieldVisual.gameObject.SetActive(false);
            }
        }

        public void SetDeathWarningPulse(float progress01)
        {
            float p = Mathf.Clamp01(progress01);
            float freq = Mathf.Lerp(6f, 28f, p * p);
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * freq * Mathf.PI);
            Color warnColor = Color.Lerp(new Color(1.0f, 0.35f, 0.05f, 1f), new Color(1.0f, 0.08f, 0.02f, 1f), p);

            if (coreRenderers != null && propBlock != null)
            {
                for (int i = 0; i < coreRenderers.Length; i++)
                {
                    Renderer r = coreRenderers[i];
                    if (r == null) continue;
                    r.GetPropertyBlock(propBlock);
                    propBlock.SetColor(BaseColorId, warnColor);
                    propBlock.SetColor(ColorId, warnColor);
                    propBlock.SetColor(EmissionColorId, warnColor * Mathf.Lerp(1.5f, 6.0f, pulse));
                    r.SetPropertyBlock(propBlock);
                }
            }

            if (chargeLight != null)
            {
                chargeLight.enabled = true;
                chargeLight.color = warnColor;
                chargeLight.range = Mathf.Lerp(3.2f, 5.8f, p);
                chargeLight.intensity = Mathf.Lerp(1.2f, 10.5f, pulse);
            }
        }

        private void UpdateShieldVisuals(float t)
        {
            if (armorShieldVisual == null) return;

            bool combatDisabled = armorShellCollider != null && !armorShellCollider.enabled && coreWeakpointCollider != null && !coreWeakpointCollider.enabled;
            if (combatDisabled || shieldVisibility01 <= 0.02f)
            {
                if (armorShieldVisual.gameObject.activeSelf)
                {
                    armorShieldVisual.gameObject.SetActive(false);
                }
                return;
            }

            if (!armorShieldVisual.gameObject.activeSelf)
            {
                armorShieldVisual.gameObject.SetActive(true);
            }

            float scaleFactor = Mathf.Lerp(0.28f, 1.0f, shieldVisibility01);
            armorShieldVisual.localScale = new Vector3(scaleFactor, scaleFactor, scaleFactor);

            float flash01 = Mathf.Clamp01(deflectFlashTimer / 0.24f);
            float pulse = 0.88f + 0.12f * Mathf.Sin(t * 7.5f);
            Color baseCol = Color.Lerp(shieldTintColor, shieldDeflectColor, flash01);
            baseCol.a *= shieldVisibility01 * pulse;

            if (shieldDishRenderer != null && shieldPropBlock != null)
            {
                shieldDishRenderer.GetPropertyBlock(shieldPropBlock);
                shieldPropBlock.SetColor(BaseColorId, baseCol);
                shieldPropBlock.SetColor(ColorId, baseCol);
                shieldPropBlock.SetColor(EmissionColorId, baseCol * Mathf.Lerp(0.95f, 2.4f, flash01));
                shieldDishRenderer.SetPropertyBlock(shieldPropBlock);
            }

            if (shieldRimRing != null)
            {
                Color rimCol = Color.Lerp(new Color(0.32f, 0.86f, 1.0f, 0.72f), Color.white, flash01);
                rimCol.a *= shieldVisibility01;
                shieldRimRing.startColor = rimCol;
                shieldRimRing.endColor = rimCol;
                float rimW = Mathf.Lerp(0.014f, 0.028f, flash01) * shieldVisibility01;
                shieldRimRing.startWidth = rimW;
                shieldRimRing.endWidth = rimW;
            }

            UpdateEmitterArc(emitterArcLeft, muzzleTipLeft, -1f, t, flash01);
            UpdateEmitterArc(emitterArcRight, muzzleTipRight, 1f, t, flash01);
        }

        private void UpdateEmitterArc(LineRenderer arc, Transform muzzleTip, float sideSign, float t, float flash01)
        {
            if (arc == null) return;
            if (muzzleTip == null || armorShieldVisual == null || shieldVisibility01 <= 0.15f)
            {
                arc.enabled = false;
                return;
            }

            arc.enabled = true;
            arc.useWorldSpace = true;
            if (arc.positionCount != 4) arc.positionCount = 4;

            Vector3 start = muzzleTip.position;
            Vector3 rimEdge = armorShieldVisual.TransformPoint(new Vector3(sideSign * 0.44f, 0.02f, 0.01f));
            Vector3 dir = rimEdge - start;

            for (int i = 0; i < 4; i++)
            {
                float f = i / 3f;
                Vector3 pt = Vector3.Lerp(start, rimEdge, f);
                if (i == 1 || i == 2)
                {
                    float jitter = Mathf.Sin(t * 42f + i * 2.1f + sideSign * 1.7f) * 0.022f;
                    float jitterY = Mathf.Cos(t * 36f + i * 1.5f) * 0.018f;
                    pt += armorShieldVisual.right * jitter + armorShieldVisual.up * jitterY;
                }
                arc.SetPosition(i, pt);
            }

            Color arcCol = Color.Lerp(new Color(0.35f, 0.88f, 1.0f, 0.78f), Color.white, flash01);
            arcCol.a *= shieldVisibility01;
            arc.startColor = arcCol;
            arc.endColor = arcCol * 0.85f;
            float w = Mathf.Lerp(0.012f, 0.024f, flash01) * shieldVisibility01;
            arc.startWidth = w;
            arc.endWidth = w * 0.65f;
        }

        private void ApplyCoreVisuals()
        {
            Color targetColor;
            float emissionStrength;

            if (isCoreExposed)
            {
                targetColor = Color.Lerp(chargingCoreColor, exposedCoreColor, chargeProgress);
                emissionStrength = Mathf.Lerp(1.6f, 3.8f, chargeProgress);
            }
            else
            {
                targetColor = closedCoreColor;
                emissionStrength = 0.06f;
            }

            if (coreRenderers != null && propBlock != null)
            {
                for (int i = 0; i < coreRenderers.Length; i++)
                {
                    Renderer r = coreRenderers[i];
                    if (r == null) continue;
                    r.GetPropertyBlock(propBlock);
                    propBlock.SetColor(BaseColorId, targetColor);
                    propBlock.SetColor(ColorId, targetColor);
                    propBlock.SetColor(EmissionColorId, targetColor * emissionStrength);
                    r.SetPropertyBlock(propBlock);
                }
            }

            if (chargeLight != null)
            {
                chargeLight.enabled = isCoreExposed;
                chargeLight.color = targetColor;
                chargeLight.intensity = isCoreExposed ? Mathf.Lerp(2.0f, 7.5f, chargeProgress) : 0f;
            }
        }
    }
}
