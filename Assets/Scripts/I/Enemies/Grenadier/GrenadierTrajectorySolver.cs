using System.Collections.Generic;
using UnityEngine;
using HUMAN.Core;

namespace HUMAN.Enemies.Grenadier
{
    public struct GrenadierTrajectorySolution
    {
        public bool IsValid;
        public Vector3 LaunchVelocity;
        public int BouncesUsed;
        public bool IsBankShot;
        public Vector3 FirstBouncePoint;
        public Vector3 PredictedImpactPoint;
        public float ClosestDistanceToTarget;
        public float FlightTime;
        public float Score;
        public Vector3[] SamplePoints;
    }

    public static class GrenadierTrajectorySolver
    {
        private const int MaxCandidatesBudget = 28;
        private const int MaxSimSteps = 68;
        private const float SimStepDt = 0.04f;
        private const float MinLaunchSpeed = 5.0f;
        private const float MaxLaunchSpeed = 20.5f;

        private struct SurfacePlane
        {
            public Vector3 Point;
            public Vector3 Normal;
        }

        private static readonly Vector3[] ProbeDirs =
        {
            Vector3.up,
            Vector3.left,
            Vector3.right,
            new Vector3(-0.707f, 0.707f, 0f),
            new Vector3(0.707f, 0.707f, 0f),
            new Vector3(-0.707f, -0.707f, 0f),
            new Vector3(0.707f, -0.707f, 0f)
        };

        public static GrenadierTrajectorySolution Solve(
            Vector3 origin,
            Vector3 targetPos,
            GameObject ownerRoot,
            int maxBounces,
            float hitTolerance,
            float minSelfClearance,
            float gravity,
            float capsuleRadius,
            float bounceRestitution,
            float linearDamping,
            float zLock)
        {
            origin.z = zLock;
            targetPos.z = zLock;
            Vector3 ownerCenter = ownerRoot != null ? (ownerRoot.transform.position + Vector3.up * 1.0f) : origin;
            ownerCenter.z = zLock;

            GrenadierTrajectorySolution best = new GrenadierTrajectorySolution
            {
                IsValid = false,
                Score = float.MaxValue
            };

            int candidatesUsed = 0;

            float[] directTimes = { 0.52f, 0.74f, 0.98f };
            for (int i = 0; i < directTimes.Length && candidatesUsed < MaxCandidatesBudget; i++)
            {
                Vector3 v0 = SolveBallisticVelocity(origin, targetPos, gravity, directTimes[i]);
                if (v0.sqrMagnitude < MinLaunchSpeed * MinLaunchSpeed || v0.sqrMagnitude > MaxLaunchSpeed * MaxLaunchSpeed) continue;
                candidatesUsed++;
                GrenadierTrajectorySolution cand = SimulateCandidate(
                    origin, v0, targetPos, ownerRoot, ownerCenter,
                    0, hitTolerance, minSelfClearance, gravity, capsuleRadius, bounceRestitution, linearDamping, zLock);
                if (cand.IsValid && cand.Score < best.Score)
                {
                    best = cand;
                }
            }

            if (best.IsValid && best.ClosestDistanceToTarget <= hitTolerance * 0.55f)
            {
                return best;
            }

            if (maxBounces <= 0)
            {
                return best;
            }

            List<SurfacePlane> planes = GatherReflectivePlanes(origin, targetPos, ownerRoot, zLock);
            for (int p = 0; p < planes.Count && candidatesUsed < MaxCandidatesBudget - 6; p++)
            {
                SurfacePlane plane = planes[p];
                Vector3 mirroredTarget = MirrorPoint(targetPos, plane.Point, plane.Normal);
                mirroredTarget.z = zLock;

                float[] mirrorTimes = { 0.78f, 1.08f };
                for (int t = 0; t < mirrorTimes.Length && candidatesUsed < MaxCandidatesBudget - 6; t++)
                {
                    Vector3 v0 = SolveBallisticVelocity(origin, mirroredTarget, gravity, mirrorTimes[t]);
                    float boost = Mathf.Lerp(1.0f, 1.0f / Mathf.Max(0.55f, bounceRestitution), 0.35f);
                    v0 *= boost;
                    v0.z = 0f;
                    float spd = v0.magnitude;
                    if (spd < MinLaunchSpeed || spd > MaxLaunchSpeed) continue;

                    candidatesUsed++;
                    GrenadierTrajectorySolution cand = SimulateCandidate(
                        origin, v0, targetPos, ownerRoot, ownerCenter,
                        maxBounces, hitTolerance, minSelfClearance, gravity, capsuleRadius, bounceRestitution, linearDamping, zLock);
                    if (cand.IsValid && cand.Score < best.Score)
                    {
                        best = cand;
                    }
                }
            }

            if (!best.IsValid && candidatesUsed < MaxCandidatesBudget)
            {
                float dirSign = targetPos.x >= origin.x ? 1f : -1f;
                float[] sweepAngles = { 52f, 68f, 80f, 102f, 118f, 134f, 36f };
                float[] sweepSpeeds = { 13.5f, 17.5f };

                for (int s = 0; s < sweepSpeeds.Length && candidatesUsed < MaxCandidatesBudget; s++)
                {
                    for (int a = 0; a < sweepAngles.Length && candidatesUsed < MaxCandidatesBudget; a++)
                    {
                        float rad = sweepAngles[a] * Mathf.Deg2Rad;
                        Vector3 v0 = new Vector3(Mathf.Cos(rad) * dirSign * sweepSpeeds[s], Mathf.Sin(rad) * sweepSpeeds[s], 0f);
                        candidatesUsed++;
                        GrenadierTrajectorySolution cand = SimulateCandidate(
                            origin, v0, targetPos, ownerRoot, ownerCenter,
                            maxBounces, hitTolerance, minSelfClearance, gravity, capsuleRadius, bounceRestitution, linearDamping, zLock);
                        if (cand.IsValid && cand.Score < best.Score)
                        {
                            best = cand;
                        }
                    }
                }
            }

            return best;
        }

        private static GrenadierTrajectorySolution SimulateCandidate(
            Vector3 origin,
            Vector3 launchVelocity,
            Vector3 targetPos,
            GameObject ownerRoot,
            Vector3 ownerCenter,
            int maxBounces,
            float hitTolerance,
            float minSelfClearance,
            float gravity,
            float capsuleRadius,
            float bounceRestitution,
            float linearDamping,
            float zLock)
        {
            Vector3 pos = origin;
            pos.z = zLock;
            Vector3 vel = new Vector3(launchVelocity.x, launchVelocity.y, 0f);

            int bouncesRemaining = maxBounces;
            int bouncesUsed = 0;
            bool hasBounced = false;
            Vector3 firstBouncePt = Vector3.zero;
            float settleTimer = GrenadierCapsule.DefaultSettleDelay;

            float bestDist = Vector2.Distance(pos, targetPos);
            Vector3 bestImpactPt = pos;
            float bestTime = 0f;
            int bestSampleCount = 1;

            List<Vector3> samples = new List<Vector3>(MaxSimSteps + 2);
            samples.Add(pos);

            float castRadius = capsuleRadius * 0.96f;
            float elapsed = 0f;

            for (int stepIdx = 0; stepIdx < MaxSimSteps; stepIdx++)
            {
                elapsed += SimStepDt;
                vel.y -= gravity * SimStepDt;
                if (linearDamping > 0.0001f)
                {
                    vel *= Mathf.Clamp01(1f - linearDamping * SimStepDt);
                }

                Vector3 step = vel * SimStepDt;
                float dist = step.magnitude;
                bool hitWall = false;

                if (dist > 0.0001f)
                {
                    Vector3 dir = step / dist;
                    RaycastHit[] hits = Physics.SphereCastAll(pos, castRadius, dir, dist + 0.03f, ~0, QueryTriggerInteraction.Ignore);
                    if (hits != null && hits.Length > 0)
                    {
                        System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
                        for (int h = 0; h < hits.Length; h++)
                        {
                            Collider col = hits[h].collider;
                            if (IsIgnoredCollider(col, ownerRoot)) continue;

                            Vector3 hitPt = hits[h].point != Vector3.zero ? hits[h].point : pos;
                            Vector3 norm = hits[h].normal.sqrMagnitude > 0.0001f ? hits[h].normal.normalized : Vector3.up;
                            norm.z = 0f;
                            if (norm.sqrMagnitude < 0.0001f) norm = Vector3.up;
                            norm.Normalize();

                            pos = new Vector3(hitPt.x + norm.x * (capsuleRadius + 0.02f), hitPt.y + norm.y * (capsuleRadius + 0.02f), zLock);
                            samples.Add(pos);
                            hitWall = true;

                            float dHit = Vector2.Distance(pos, targetPos);
                            if (dHit < bestDist)
                            {
                                bestDist = dHit;
                                bestImpactPt = pos;
                                bestTime = elapsed;
                                bestSampleCount = samples.Count;
                            }

                            if (bouncesRemaining > 0)
                            {
                                bouncesRemaining--;
                                bouncesUsed++;
                                if (!hasBounced)
                                {
                                    hasBounced = true;
                                    firstBouncePt = pos;
                                }
                                vel = Vector3.Reflect(vel, norm) * bounceRestitution;
                                vel.z = 0f;
                                if (vel.magnitude < 3.0f && norm.y > 0.5f)
                                {
                                    vel = new Vector3(Mathf.Sign(vel.x) * 3.8f, 4.5f, 0f);
                                }
                                if (bouncesRemaining == 0)
                                {
                                    settleTimer = GrenadierCapsule.DefaultSettleDelay;
                                }
                            }
                            else
                            {
                                stepIdx = MaxSimSteps;
                            }
                            break;
                        }
                    }
                }

                if (!hitWall)
                {
                    pos += step;
                    pos.z = zLock;
                    samples.Add(pos);
                }

                if (hasBounced && elapsed > 0.20f)
                {
                    if (Vector2.Distance(pos, ownerCenter) < minSelfClearance)
                    {
                        return new GrenadierTrajectorySolution { IsValid = false, Score = float.MaxValue };
                    }
                }

                float dNow = Vector2.Distance(pos, targetPos);
                if (dNow < bestDist)
                {
                    bestDist = dNow;
                    bestImpactPt = pos;
                    bestTime = elapsed;
                    bestSampleCount = samples.Count;
                }

                if (dNow <= 0.45f)
                {
                    break;
                }

                if (bouncesRemaining == 0 && maxBounces > 0 && hasBounced)
                {
                    settleTimer -= SimStepDt;
                    if (settleTimer <= 0f) break;
                }
            }

            if (bestDist > hitTolerance)
            {
                return new GrenadierTrajectorySolution { IsValid = false, Score = float.MaxValue };
            }

            Vector3[] trimmedSamples = new Vector3[Mathf.Clamp(bestSampleCount, 2, samples.Count)];
            for (int i = 0; i < trimmedSamples.Length; i++)
            {
                trimmedSamples[i] = samples[i];
            }

            float score = bestDist * 2.2f + bouncesUsed * 1.15f + bestTime * 0.35f;
            return new GrenadierTrajectorySolution
            {
                IsValid = true,
                LaunchVelocity = launchVelocity,
                BouncesUsed = bouncesUsed,
                IsBankShot = bouncesUsed > 0,
                FirstBouncePoint = firstBouncePt,
                PredictedImpactPoint = bestImpactPt,
                ClosestDistanceToTarget = bestDist,
                FlightTime = bestTime,
                Score = score,
                SamplePoints = trimmedSamples
            };
        }

        private static List<SurfacePlane> GatherReflectivePlanes(Vector3 origin, Vector3 targetPos, GameObject ownerRoot, float zLock)
        {
            List<SurfacePlane> planes = new List<SurfacePlane>(8);
            Vector3 mid = (origin + targetPos) * 0.5f;
            mid.z = zLock;
            Vector3[] anchors = { origin, targetPos, mid };

            for (int a = 0; a < anchors.Length; a++)
            {
                for (int d = 0; d < ProbeDirs.Length; d++)
                {
                    RaycastHit[] hits = Physics.RaycastAll(anchors[a], ProbeDirs[d], 10.5f, ~0, QueryTriggerInteraction.Ignore);
                    if (hits == null || hits.Length == 0) continue;
                    System.Array.Sort(hits, (x, y) => x.distance.CompareTo(y.distance));
                    for (int h = 0; h < hits.Length; h++)
                    {
                        if (IsIgnoredCollider(hits[h].collider, ownerRoot)) continue;
                        Vector3 n = hits[h].normal;
                        n.z = 0f;
                        if (n.sqrMagnitude < 0.01f) continue;
                        n.Normalize();
                        if (n.y > 0.85f) break;

                        Vector3 pt = hits[h].point;
                        pt.z = zLock;
                        if (!ContainsSimilarPlane(planes, pt, n))
                        {
                            planes.Add(new SurfacePlane { Point = pt, Normal = n });
                            if (planes.Count >= 6) return planes;
                        }
                        break;
                    }
                }
            }
            return planes;
        }

        private static bool ContainsSimilarPlane(List<SurfacePlane> planes, Vector3 pt, Vector3 norm)
        {
            for (int i = 0; i < planes.Count; i++)
            {
                if (Vector3.Dot(planes[i].Normal, norm) > 0.94f)
                {
                    float planeDist = Mathf.Abs(Vector3.Dot(pt - planes[i].Point, norm));
                    if (planeDist < 0.85f) return true;
                }
            }
            return false;
        }

        private static Vector3 MirrorPoint(Vector3 point, Vector3 planePoint, Vector3 planeNormal)
        {
            float signedDist = Vector3.Dot(point - planePoint, planeNormal);
            return point - 2f * signedDist * planeNormal;
        }

        private static Vector3 SolveBallisticVelocity(Vector3 origin, Vector3 target, float gravity, float flightTime)
        {
            float t = Mathf.Clamp(flightTime, 0.35f, 1.55f);
            float vx = (target.x - origin.x) / t;
            float vy = ((target.y - origin.y) + 0.5f * gravity * t * t) / t;
            return new Vector3(vx, vy, 0f);
        }

        private static bool IsIgnoredCollider(Collider col, GameObject ownerRoot)
        {
            if (col == null || col.isTrigger) return true;
            if (ownerRoot != null && col.transform.IsChildOf(ownerRoot.transform)) return true;
            if (col.transform.root != null && col.transform.root.CompareTag("Player")) return true;
            if (col.GetComponentInParent<IDamageable>() != null) return true;
            if (col.GetComponent<PlasmaBullet>() != null || col.GetComponentInParent<PlasmaBullet>() != null) return true;
            return false;
        }
    }
}
