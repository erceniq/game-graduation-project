using UnityEngine;
using HUMAN.Core;

namespace HUMAN.Enemies.Common
{
    public static class EnemyEnvironmentHelper
    {
        public static bool IsHazardOrEntity(Collider col, Transform selfRoot)
        {
            if (col == null || col.isTrigger) return true;
            if (selfRoot != null && col.transform.IsChildOf(selfRoot)) return true;
            if (col.transform.root != null && col.transform.root.CompareTag("Player")) return true;
            if (col.GetComponentInParent<IDamageable>() != null) return true;
            if (col.name.IndexOf("Spike", System.StringComparison.OrdinalIgnoreCase) >= 0) return true;
            return false;
        }

        public static bool HasWalkableGroundAhead(Transform self, float dirX, float probeAhead = 0.85f, float downDist = 2.2f)
        {
            if (self == null) return false;
            float sign = Mathf.Sign(dirX);
            if (Mathf.Abs(sign) < 0.01f) sign = 1f;

            if (ProbeSingleGroundPoint(self, self.position + new Vector3(sign * probeAhead, 0.55f, 0f), downDist))
            {
                return true;
            }
            return ProbeSingleGroundPoint(self, self.position + new Vector3(sign * (probeAhead + 0.45f), 0.55f, 0f), downDist);
        }

        private static bool ProbeSingleGroundPoint(Transform self, Vector3 probe, float downDist)
        {
            probe.z = 0f;
            RaycastHit[] hits = Physics.RaycastAll(probe, Vector3.down, downDist, ~0, QueryTriggerInteraction.Ignore);
            if (hits == null || hits.Length == 0) return false;

            System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            for (int i = 0; i < hits.Length; i++)
            {
                Collider c = hits[i].collider;
                if (c == null || c.isTrigger) continue;
                if (self != null && c.transform.IsChildOf(self)) continue;
                if (c.transform.root != null && c.transform.root.CompareTag("Player")) continue;
                if (c.GetComponentInParent<IDamageable>() != null) continue;
                if (c.name.IndexOf("Spike", System.StringComparison.OrdinalIgnoreCase) >= 0) return false;
                if (hits[i].normal.y > 0.45f) return true;
            }
            return false;
        }

        public static bool HasWallAhead(Transform self, float dirX, float probeDist = 0.85f)
        {
            if (self == null) return false;
            Vector3 origin = self.position + Vector3.up * 0.88f;
            origin.z = 0f;
            Vector3 dir = new Vector3(Mathf.Sign(dirX), 0f, 0f);
            RaycastHit[] hits = Physics.SphereCastAll(origin, 0.18f, dir, probeDist, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < hits.Length; i++)
            {
                if (IsHazardOrEntity(hits[i].collider, self)) continue;
                if (Mathf.Abs(hits[i].normal.x) > 0.72f) return true;
            }
            return false;
        }

        public static bool TryFindSafeGroundSpot(Transform self, Vector3 candidate, float downDist, out Vector3 snappedPos)
        {
            snappedPos = candidate;
            candidate.z = 0f;
            RaycastHit[] hits = Physics.RaycastAll(candidate + Vector3.up * 1.2f, Vector3.down, downDist + 1.2f, ~0, QueryTriggerInteraction.Ignore);
            if (hits == null || hits.Length == 0) return false;

            System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            for (int i = 0; i < hits.Length; i++)
            {
                Collider c = hits[i].collider;
                if (c == null || c.isTrigger) continue;
                if (self != null && c.transform.IsChildOf(self)) continue;
                if (c.transform.root != null && c.transform.root.CompareTag("Player")) continue;
                if (c.GetComponentInParent<IDamageable>() != null) continue;
                if (c.name.IndexOf("Spike", System.StringComparison.OrdinalIgnoreCase) >= 0) return false;
                if (hits[i].normal.y <= 0.5f) continue;

                Vector3 checkCenter = new Vector3(hits[i].point.x, hits[i].point.y + 1.0f, 0f);
                Collider[] overlaps = Physics.OverlapSphere(checkCenter, 0.42f, ~0, QueryTriggerInteraction.Ignore);
                bool blocked = false;
                for (int k = 0; k < overlaps.Length; k++)
                {
                    if (!IsHazardOrEntity(overlaps[k], self))
                    {
                        blocked = true;
                        break;
                    }
                }
                if (blocked) continue;

                snappedPos = new Vector3(hits[i].point.x, hits[i].point.y + 0.05f, 0f);
                return true;
            }
            return false;
        }
    }
}
