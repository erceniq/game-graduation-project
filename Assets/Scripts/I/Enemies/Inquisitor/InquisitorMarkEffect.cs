using UnityEngine;
using HUMAN.Core;

namespace HUMAN.Enemies.Inquisitor
{
    public class InquisitorMarkEffect : MonoBehaviour, IIncomingDamageModifier
    {
        private float remainingTimer = 0f;
        private float damageMultiplier = 1.35f;
        private LineRenderer markRing;

        public bool IsMarked => remainingTimer > 0f;
        public float DamageMultiplier => damageMultiplier;
        public float RemainingDuration => remainingTimer;

        public void ApplyMark(float duration, float multiplier)
        {
            remainingTimer = Mathf.Max(remainingTimer, duration);
            damageMultiplier = Mathf.Max(1.0f, multiplier);
            EnsureRing();
            if (markRing != null) markRing.enabled = true;
        }

        public float ModifyIncomingDamage(float baseDamage)
        {
            if (remainingTimer <= 0f) return baseDamage;
            return baseDamage * damageMultiplier;
        }

        private void EnsureRing()
        {
            if (markRing != null) return;
            GameObject go = new GameObject("InquisitorMarkRing");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(0f, 2.35f, 0f);
            markRing = go.AddComponent<LineRenderer>();
            markRing.useWorldSpace = false;
            markRing.loop = true;
            markRing.startWidth = 0.06f;
            markRing.endWidth = 0.06f;
            markRing.material = new Material(Shader.Find("Sprites/Default"));
            markRing.startColor = new Color(1.0f, 0.18f, 0.12f, 0.95f);
            markRing.endColor = new Color(1.0f, 0.78f, 0.15f, 0.95f);
            int segs = 24;
            markRing.positionCount = segs;
            for (int i = 0; i < segs; i++)
            {
                float a = (i / (float)segs) * Mathf.PI * 2f;
                markRing.SetPosition(i, new Vector3(Mathf.Cos(a) * 0.42f, Mathf.Sin(a) * 0.14f, 0f));
            }
            markRing.enabled = false;
        }

        private void Update()
        {
            if (remainingTimer <= 0f)
            {
                if (markRing != null && markRing.enabled) markRing.enabled = false;
                return;
            }

            remainingTimer = Mathf.Max(0f, remainingTimer - Time.deltaTime);
            if (markRing != null)
            {
                markRing.transform.Rotate(0f, 120f * Time.deltaTime, 0f, Space.Self);
                if (remainingTimer <= 0f) markRing.enabled = false;
            }
        }
    }
}
