using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;

namespace HUMAN.FlyerSwarm
{
    [BurstCompile]
    public struct BoidsSimulationJob : IJobParallelFor
    {
        [ReadOnly] public NativeArray<float3> CurrentPositions;
        [ReadOnly] public NativeArray<float3> CurrentVelocities;
        [ReadOnly] public NativeArray<byte> AliveFlags;
        [ReadOnly] public NativeArray<byte> DroneRoles;
        [ReadOnly] public NativeArray<float3> RepulsorPoints;
        [ReadOnly] public int RepulsorCount;
        [ReadOnly] public float3 TargetPoint;
        [ReadOnly] public float3 AttackTargetPoint;
        [ReadOnly] public byte IsCloseEngulf;
        [ReadOnly] public float DeltaTime;
        [ReadOnly] public float ElapsedTime;
        [ReadOnly] public BoidsConfig Config;

        [WriteOnly] public NativeArray<float3> NextPositions;
        [WriteOnly] public NativeArray<float3> NextVelocities;
        [WriteOnly] public NativeArray<Matrix4x4> InstanceMatrices;

        public void Execute(int index)
        {
            if (AliveFlags[index] == 0)
            {
                NextPositions[index] = CurrentPositions[index];
                NextVelocities[index] = float3.zero;
                InstanceMatrices[index] = float4x4.Scale(0f);
                return;
            }

            float3 pos = CurrentPositions[index];
            float3 vel = CurrentVelocities[index];
            byte role = DroneRoles[index];
            bool isSwooping = role == 1;
            bool isReturning = role == 2;

            float neighborRadiusSq = Config.neighborRadius * Config.neighborRadius;
            float separationRadiusSq = Config.separationRadius * Config.separationRadius;

            float3 separationSum = float3.zero;
            float3 alignmentSum = float3.zero;
            float3 cohesionSum = float3.zero;
            int neighborCount = 0;
            int separationCount = 0;

            int count = CurrentPositions.Length;
            for (int j = 0; j < count; j++)
            {
                if (j == index || AliveFlags[j] == 0) continue;

                float3 diff = pos - CurrentPositions[j];
                float distSq = math.lengthsq(diff);
                if (distSq < 0.00001f || distSq > neighborRadiusSq) continue;

                alignmentSum += CurrentVelocities[j];
                cohesionSum += CurrentPositions[j];
                neighborCount++;

                if (distSq < separationRadiusSq)
                {
                    float invDist = math.rsqrt(distSq);
                    separationSum += diff * (invDist * invDist);
                    separationCount++;
                }
            }

            float3 accel = float3.zero;
            bool isEngulfing = IsCloseEngulf != 0;
            float effectiveMaxSpeed = isSwooping
                ? (Config.maxSpeed * math.max(1.5f, Config.swoopSpeedMultiplier))
                : (isEngulfing ? Config.maxSpeed * 1.15f : Config.maxSpeed);

            if (separationCount > 0)
            {
                float3 desired = math.normalizesafe(separationSum / separationCount) * effectiveMaxSpeed;
                float sepScale = isSwooping ? 0.35f : (isEngulfing ? 0.72f : 1.0f);
                accel += ClampMagnitude(desired - vel, Config.maxSteerForce) * (Config.separationWeight * sepScale);
            }

            if (isSwooping)
            {
                float3 toAttack = AttackTargetPoint - pos;
                float dist = math.length(toAttack);
                if (dist > 0.01f)
                {
                    float3 diveDesired = (toAttack / dist) * effectiveMaxSpeed;
                    accel += ClampMagnitude(diveDesired - vel, Config.maxSteerForce * 2.8f) * 4.2f;
                }
                accel.z -= (pos.z - Config.zCenter) * 22.0f;
            }
            else
            {
                if (neighborCount > 0)
                {
                    float invN = 1f / neighborCount;
                    float3 avgVel = alignmentSum * invN;
                    float3 alignDesired = math.normalizesafe(avgVel) * effectiveMaxSpeed;
                    accel += ClampMagnitude(alignDesired - vel, Config.maxSteerForce) * Config.alignmentWeight;

                    float3 centerOfMass = cohesionSum * invN;
                    float3 toCenter = centerOfMass - pos;
                    float3 cohDesired = math.normalizesafe(toCenter) * effectiveMaxSpeed;
                    accel += ClampMagnitude(cohDesired - vel, Config.maxSteerForce) * Config.cohesionWeight;
                }

                float phase = index * 0.37f;
                float3 waveOffset = isEngulfing
                    ? new float3(
                        math.sin(ElapsedTime * 2.8f + phase) * 2.6f,
                        math.cos(ElapsedTime * 3.4f + phase * 1.3f) * 1.35f + 1.35f,
                        math.sin(ElapsedTime * 1.5f + phase * 0.7f) * (Config.zBandHalfWidth * 0.45f)
                    )
                    : new float3(
                        math.sin(ElapsedTime * 1.4f + phase) * 1.8f,
                        math.cos(ElapsedTime * 2.1f + phase * 1.3f) * 0.9f,
                        math.sin(ElapsedTime * 0.9f + phase * 0.7f) * (Config.zBandHalfWidth * 0.65f)
                    );
                float3 baseGoal = isEngulfing ? AttackTargetPoint : TargetPoint;
                float3 goalPt = isReturning ? (TargetPoint + new float3(0f, 2.2f, 0f)) : (baseGoal + waveOffset);
                float3 toTarget = goalPt - pos;
                float targetDist = math.length(toTarget);
                if (targetDist > 0.01f)
                {
                    float pullScale = isReturning ? 2.6f : (isEngulfing ? math.clamp(targetDist * 0.38f, 0.85f, 2.8f) : math.clamp(targetDist * 0.25f, 0.35f, 2.2f));
                    float3 targetDesired = (toTarget / targetDist) * effectiveMaxSpeed;
                    accel += ClampMagnitude(targetDesired - vel, Config.maxSteerForce) * (Config.targetWeight * pullScale);
                }

                float scatterSq = Config.scatterRadius * Config.scatterRadius;
                for (int r = 0; r < RepulsorCount; r++)
                {
                    float3 away = pos - RepulsorPoints[r];
                    float dSq = math.lengthsq(away);
                    if (dSq < scatterSq)
                    {
                        float3 dir = dSq > 0.0001f ? (away * math.rsqrt(dSq)) : new float3(0f, 1f, 0f);
                        float falloff = 1f - math.sqrt(dSq) / math.max(0.01f, Config.scatterRadius);
                        float repScale = (isEngulfing && r == 0) ? 0.45f : 1.0f;
                        accel += dir * (Config.scatterForce * repScale * (0.4f + falloff * 1.6f));
                    }
                }

                float zOffset = pos.z - Config.zCenter;
                if (math.abs(zOffset) > Config.zBandHalfWidth)
                {
                    float excess = math.abs(zOffset) - Config.zBandHalfWidth;
                    accel.z -= math.sign(zOffset) * excess * Config.zContainmentWeight * 4.5f;
                }
                else
                {
                    accel.z -= zOffset * Config.zContainmentWeight * 0.45f;
                }

                if (pos.y < Config.minAltitude)
                {
                    accel.y += (Config.minAltitude - pos.y) * 18.0f;
                }
                else if (pos.y > Config.maxAltitude)
                {
                    accel.y -= (pos.y - Config.maxAltitude) * 14.0f;
                }
            }

            float3 newVel = vel + accel * DeltaTime;
            float speed = math.length(newVel);
            if (speed < 0.001f)
            {
                newVel = new float3(1f, 0f, 0f) * Config.minSpeed;
                speed = Config.minSpeed;
            }
            else if (speed > effectiveMaxSpeed)
            {
                newVel = (newVel / speed) * effectiveMaxSpeed;
                speed = effectiveMaxSpeed;
            }
            else if (speed < Config.minSpeed)
            {
                newVel = (newVel / speed) * Config.minSpeed;
                speed = Config.minSpeed;
            }

            float3 newPos = pos + newVel * DeltaTime;
            float floorLimit = isSwooping ? 0.55f : (isEngulfing ? 1.1f : (Config.minAltitude - 0.5f));
            if (newPos.y < floorLimit)
            {
                newPos.y = floorLimit;
                if (newVel.y < 0f) newVel.y = math.abs(newVel.y) * 0.5f;
            }

            NextPositions[index] = newPos;
            NextVelocities[index] = newVel;

            float3 fwd = newVel / math.max(0.0001f, speed);
            float bankAngle = math.clamp(-accel.x * 0.03f, -0.65f, 0.65f);
            quaternion lookRot = quaternion.LookRotationSafe(fwd, new float3(0f, 1f, 0f));
            quaternion bankRot = quaternion.AxisAngle(new float3(0f, 0f, 1f), bankAngle);
            quaternion finalRot = math.mul(lookRot, bankRot);

            float s = isSwooping ? (Config.droneScale * 1.22f) : Config.droneScale;
            InstanceMatrices[index] = float4x4.TRS(newPos, finalRot, new float3(s, s, s));
        }

        private static float3 ClampMagnitude(float3 v, float maxLen)
        {
            float lenSq = math.lengthsq(v);
            float maxSq = maxLen * maxLen;
            if (lenSq > maxSq && lenSq > 0.00001f)
            {
                return v * (maxLen * math.rsqrt(lenSq));
            }
            return v;
        }
    }
}
