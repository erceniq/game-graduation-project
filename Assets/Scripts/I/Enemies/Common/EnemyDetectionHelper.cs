using UnityEngine;
using HUMAN.Core;

namespace HUMAN.Enemies.Common
{
    public static class EnemyDetectionHelper
    {
        public static bool IsVisibleInMainCamera(Transform enemyTransform, float centerHeightOffset = 0.9f, float viewportMargin = 0.05f)
        {
            if (enemyTransform == null) return false;
            Camera cam = Camera.main;
            if (cam == null) return true;

            Vector3 worldPoint = enemyTransform.position + Vector3.up * centerHeightOffset;
            worldPoint.z = 0f;
            Vector3 vp = cam.WorldToViewportPoint(worldPoint);
            float m = Mathf.Clamp(viewportMargin, 0f, 0.45f);
            return vp.z > 0f && vp.x >= m && vp.x <= (1f - m) && vp.y >= m && vp.y <= (1f - m);
        }

        public static bool HasClearLineOfSight(Transform enemyTransform, Transform target, float heightOffset = 0.85f)
        {
            if (enemyTransform == null || target == null) return false;
            Vector3 start = new Vector3(enemyTransform.position.x, enemyTransform.position.y + heightOffset, 0f);
            Vector3 end = new Vector3(target.position.x, target.position.y + heightOffset, 0f);
            Vector3 delta = end - start;
            float dist = delta.magnitude;
            if (dist < 0.05f) return true;

            RaycastHit[] hits = Physics.RaycastAll(start, delta / dist, dist, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < hits.Length; i++)
            {
                Collider c = hits[i].collider;
                if (c == null) continue;
                Transform root = c.transform.root;
                if (root == enemyTransform.root || root == target.root) continue;
                if (c.GetComponentInParent<IDamageable>() != null) continue;
                return false;
            }
            return true;
        }

        public static bool CanAcquireTarget(
            Transform enemyTransform,
            Transform target,
            float detectionRadius,
            float maxVerticalDiff,
            bool requireCameraVisible,
            float viewportMargin,
            bool requireLineOfSight = false,
            float centerHeightOffset = 0.9f)
        {
            if (enemyTransform == null || target == null) return false;

            Vector2 a = new Vector2(enemyTransform.position.x, enemyTransform.position.y);
            Vector2 b = new Vector2(target.position.x, target.position.y);
            if (Vector2.Distance(a, b) > detectionRadius) return false;

            if (Mathf.Abs(target.position.y - enemyTransform.position.y) > maxVerticalDiff) return false;

            if (requireCameraVisible && !IsVisibleInMainCamera(enemyTransform, centerHeightOffset, viewportMargin))
            {
                return false;
            }

            if (requireLineOfSight && !HasClearLineOfSight(enemyTransform, target, centerHeightOffset))
            {
                return false;
            }

            return true;
        }
    }
}
