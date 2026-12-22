using System.Collections.Generic;
using UnityEngine;

namespace HUMAN.Flyer
{
    public class FlyerSquadCoordinator : MonoBehaviour
    {
        private static FlyerSquadCoordinator instance;
        private static bool isQuitting = false;

        public static bool HasInstance => instance != null && !isQuitting;

        public static FlyerSquadCoordinator Instance
        {
            get
            {
                if (isQuitting) return null;
                if (instance == null)
                {
                    instance = FindFirstObjectByType<FlyerSquadCoordinator>();
                    if (instance == null)
                    {
                        GameObject go = new GameObject("FlyerSquadCoordinator");
                        instance = go.AddComponent<FlyerSquadCoordinator>();
                    }
                }
                return instance;
            }
        }

        [SerializeField] private int maxSimultaneousAttackers = 3;
        [SerializeField] private float globalAttackStaggerInterval = 0.18f;

        public int MaxSimultaneousAttackers => maxSimultaneousAttackers;
        public int ActiveAttackerCount => activeAttackers.Count;

        private readonly List<FlyerBrain> registeredFlyers = new List<FlyerBrain>();
        private readonly HashSet<FlyerBrain> activeAttackers = new HashSet<FlyerBrain>();
        private float nextGlobalAttackAllowedTime = 0f;

        private static readonly float[] SlotAnglesDeg = new float[]
        {
            38f, 142f, 65f, 115f, 22f, 158f
        };

        private void Awake()
        {
            isQuitting = false;
            if (instance == null)
            {
                instance = this;
            }
            else if (instance != this)
            {
                Destroy(gameObject);
            }
        }

        private void OnApplicationQuit()
        {
            isQuitting = true;
        }

        private void OnDestroy()
        {
            if (instance == this)
            {
                instance = null;
            }
        }

        public void Register(FlyerBrain flyer)
        {
            if (flyer == null) return;
            CleanupNulls();
            if (!registeredFlyers.Contains(flyer))
            {
                registeredFlyers.Add(flyer);
            }
        }

        public void Unregister(FlyerBrain flyer)
        {
            if (flyer == null) return;
            registeredFlyers.Remove(flyer);
            activeAttackers.Remove(flyer);
        }

        public Vector2 GetAssignedSlotPosition(FlyerBrain flyer, Transform target, float orbitRadiusX, float orbitHeightOffset)
        {
            if (target == null)
            {
                return flyer != null ? new Vector2(flyer.transform.position.x, flyer.transform.position.y) : Vector2.zero;
            }

            CleanupNulls();
            int index = registeredFlyers.IndexOf(flyer);
            if (index < 0)
            {
                Register(flyer);
                index = registeredFlyers.IndexOf(flyer);
            }

            float angleDeg = SlotAnglesDeg[index % SlotAnglesDeg.Length];
            int ring = index / SlotAnglesDeg.Length;
            float rad = angleDeg * Mathf.Deg2Rad;
            float rx = orbitRadiusX + ring * 1.4f;
            float ry = orbitHeightOffset + ring * 0.9f;

            float offsetX = Mathf.Cos(rad) * rx;
            float offsetY = Mathf.Max(1.8f, Mathf.Sin(rad) * ry + 1.0f);

            return new Vector2(target.position.x + offsetX, target.position.y + offsetY);
        }

        public Vector2 GetSeparationVector(FlyerBrain flyer, float separationRadius)
        {
            if (flyer == null || separationRadius <= 0.01f) return Vector2.zero;

            CleanupNulls();
            Vector2 myPos = new Vector2(flyer.transform.position.x, flyer.transform.position.y);
            Vector2 push = Vector2.zero;
            float sqrRadius = separationRadius * separationRadius;

            for (int i = 0; i < registeredFlyers.Count; i++)
            {
                FlyerBrain other = registeredFlyers[i];
                if (other == null || other == flyer || !other.IsAlive) continue;

                Vector2 diff = myPos - new Vector2(other.transform.position.x, other.transform.position.y);
                float sqrMag = diff.sqrMagnitude;
                if (sqrMag < sqrRadius)
                {
                    if (sqrMag < 0.0001f)
                    {
                        diff = new Vector2((flyer.GetInstanceID() % 2 == 0) ? 1f : -1f, 0.5f);
                        sqrMag = diff.sqrMagnitude;
                    }
                    float dist = Mathf.Sqrt(sqrMag);
                    float strength = (separationRadius - dist) / separationRadius;
                    push += (diff / dist) * strength;
                }
            }

            return push;
        }

        public bool TryAcquireAttackToken(FlyerBrain flyer)
        {
            if (flyer == null) return false;
            CleanupNulls();

            if (activeAttackers.Contains(flyer)) return true;
            if (Time.time < nextGlobalAttackAllowedTime) return false;
            if (activeAttackers.Count >= Mathf.Max(1, maxSimultaneousAttackers)) return false;

            activeAttackers.Add(flyer);
            nextGlobalAttackAllowedTime = Time.time + globalAttackStaggerInterval;
            return true;
        }

        public void ReleaseAttackToken(FlyerBrain flyer)
        {
            if (flyer == null) return;
            activeAttackers.Remove(flyer);
        }

        private void CleanupNulls()
        {
            for (int i = registeredFlyers.Count - 1; i >= 0; i--)
            {
                if (registeredFlyers[i] == null || !registeredFlyers[i].IsAlive)
                {
                    if (registeredFlyers[i] != null) activeAttackers.Remove(registeredFlyers[i]);
                    registeredFlyers.RemoveAt(i);
                }
            }
            activeAttackers.RemoveWhere(f => f == null || !f.IsAlive);
        }
    }
}
