using UnityEngine;

namespace HUMAN.Flyer
{
    public class FlyerWeaponSystem : MonoBehaviour
    {
        [Header("Muzzle Points")]
        [SerializeField] private Transform muzzleCenter;
        [SerializeField] private Transform muzzleTipLeft;
        [SerializeField] private Transform muzzleTipRight;

        [Header("Plasma Bolt Settings")]
        [SerializeField] private float boltSpeed = 22.0f;
        [SerializeField] private float boltDamage = 15f;
        [SerializeField] private float boltPoiseDamage = 13f;

        [Header("Hazard Shot Settings")]
        [SerializeField] private float hazardBoltSpeed = 18.5f;
        [SerializeField] private float hazardDuration = 4.0f;
        [SerializeField] private float hazardRadius = 1.75f;
        [SerializeField] private float hazardTickDamage = 7f;
        [SerializeField] private GameObject hazardVfxPrefab;

        [Header("Close Shock Scatter Settings")]
        [SerializeField] private float closeScatterSpeed = 24.0f;
        [SerializeField] private float closeScatterDamage = 10f;
        [SerializeField] private float closeScatterSpreadDegrees = 15f;

        private FlyerBrain brain;
        private LineRenderer chargeArc;

        public float BoltSpeed => boltSpeed;
        public float HazardBoltSpeed => hazardBoltSpeed;

        public void EnsureInitialized(FlyerBrain owner)
        {
            brain = owner;
            if (hazardVfxPrefab != null)
            {
                FlyerHazardZone.SetDefaultVfxPrefab(hazardVfxPrefab);
            }

            if (muzzleCenter == null) muzzleCenter = transform.Find("MuzzleCenter");
            if (muzzleCenter != null)
            {
                if (muzzleTipLeft == null) muzzleTipLeft = muzzleCenter.Find("MuzzleTip_L");
                if (muzzleTipRight == null) muzzleTipRight = muzzleCenter.Find("MuzzleTip_R");
            }

            if (chargeArc == null && muzzleCenter != null)
            {
                chargeArc = muzzleCenter.GetComponent<LineRenderer>();
                if (chargeArc == null)
                {
                    chargeArc = muzzleCenter.gameObject.AddComponent<LineRenderer>();
                    chargeArc.positionCount = 2;
                    chargeArc.useWorldSpace = true;
                    chargeArc.startWidth = 0.06f;
                    chargeArc.endWidth = 0.06f;
                    chargeArc.material = new Material(Shader.Find("Sprites/Default"));
                    chargeArc.startColor = new Color(0.25f, 0.90f, 1.0f, 1f);
                    chargeArc.endColor = new Color(1.0f, 0.55f, 0.10f, 1f);
                }
                chargeArc.enabled = false;
            }
        }

        public void SetChargeArcVisual(bool active, float progress01)
        {
            if (chargeArc == null) return;
            chargeArc.enabled = active;
            if (!active) return;

            Vector3 leftPos = muzzleTipLeft != null ? muzzleTipLeft.position : GetMuzzleOrigin() + Vector3.up * 0.18f;
            Vector3 rightPos = muzzleTipRight != null ? muzzleTipRight.position : GetMuzzleOrigin() - Vector3.up * 0.18f;
            chargeArc.SetPosition(0, leftPos);
            chargeArc.SetPosition(1, rightPos);

            float width = Mathf.Lerp(0.03f, 0.14f, progress01);
            chargeArc.startWidth = width;
            chargeArc.endWidth = width;
        }

        public Vector3 GetMuzzleOrigin()
        {
            Vector3 p = muzzleCenter != null ? muzzleCenter.position : (transform.position + transform.forward * 0.9f);
            if (brain != null) p.z = brain.ZPositionLock;
            return p;
        }

        public FlyerPlasmaBolt FirePlasmaBolt(Vector3 targetWorldPos, float spreadDegrees = 0f)
        {
            Vector3 origin = GetMuzzleOrigin();
            Vector3 dir = targetWorldPos - origin;
            dir.z = 0f;
            if (dir.sqrMagnitude < 0.0001f)
            {
                dir = new Vector3(transform.forward.x >= 0f ? 1f : -1f, -0.25f, 0f);
            }
            dir.Normalize();

            if (Mathf.Abs(spreadDegrees) > 0.01f)
            {
                dir = Quaternion.Euler(0f, 0f, spreadDegrees) * dir;
                dir.z = 0f;
                dir.Normalize();
            }

            return FlyerPlasmaBolt.Spawn(origin, dir, brain, boltSpeed, boltDamage, boltPoiseDamage, false, 0f, 0f, 0f);
        }

        public FlyerPlasmaBolt FireHazardBolt(Vector3 targetWorldPos)
        {
            Vector3 origin = GetMuzzleOrigin();
            float zPlane = brain != null ? brain.ZPositionLock : origin.z;
            Vector3 groundTarget = targetWorldPos;
            groundTarget.z = zPlane;

            if (FlyerPlasmaBolt.TryFindWalkableGroundBelow(new Vector3(targetWorldPos.x, targetWorldPos.y + 1.0f, zPlane), 12f, zPlane, out Vector3 foundPoint, out _))
            {
                groundTarget = foundPoint;
            }
            else
            {
                groundTarget.y -= 1.0f;
            }

            Vector3 dir = groundTarget - origin;
            dir.z = 0f;
            if (dir.sqrMagnitude < 0.0001f) dir = Vector3.down;
            dir.Normalize();

            return FlyerPlasmaBolt.Spawn(origin, dir, brain, hazardBoltSpeed, boltDamage * 0.85f, boltPoiseDamage * 0.8f, true, hazardDuration, hazardRadius, hazardTickDamage, hazardVfxPrefab);
        }

        public void FireCloseShockScatter(Vector3 targetWorldPos)
        {
            Vector3 origin = GetMuzzleOrigin();
            Vector3 baseDir = targetWorldPos - origin;
            baseDir.z = 0f;
            if (baseDir.sqrMagnitude < 0.0001f)
            {
                baseDir = new Vector3(transform.forward.x >= 0f ? 1f : -1f, -0.2f, 0f);
            }
            baseDir.Normalize();

            float[] angles = new float[] { -closeScatterSpreadDegrees, 0f, closeScatterSpreadDegrees };
            for (int i = 0; i < angles.Length; i++)
            {
                Vector3 dir = Quaternion.Euler(0f, 0f, angles[i]) * baseDir;
                dir.z = 0f;
                dir.Normalize();
                FlyerPlasmaBolt.Spawn(origin, dir, brain, closeScatterSpeed, closeScatterDamage, boltPoiseDamage * 0.7f, false, 0f, 0f, 0f);
            }
        }
    }
}
