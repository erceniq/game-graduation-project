using System;
using UnityEngine;

namespace HUMAN.FlyerSwarm
{
    [Serializable]
    public struct BoidsConfig
    {
        public float neighborRadius;
        public float separationRadius;
        public float separationWeight;
        public float alignmentWeight;
        public float cohesionWeight;
        public float targetWeight;
        public float minSpeed;
        public float maxSpeed;
        public float maxSteerForce;
        public float zCenter;
        public float zBandHalfWidth;
        public float zContainmentWeight;
        public float minAltitude;
        public float maxAltitude;
        public float scatterRadius;
        public float scatterForce;
        public float droneScale;
        public float swoopSpeedMultiplier;

        public static BoidsConfig Default => new BoidsConfig
        {
            neighborRadius = 2.6f,
            separationRadius = 0.85f,
            separationWeight = 2.4f,
            alignmentWeight = 1.35f,
            cohesionWeight = 1.15f,
            targetWeight = 1.55f,
            minSpeed = 5.0f,
            maxSpeed = 11.0f,
            maxSteerForce = 22.0f,
            zCenter = 0f,
            zBandHalfWidth = 1.6f,
            zContainmentWeight = 3.2f,
            minAltitude = 1.8f,
            maxAltitude = 11.0f,
            scatterRadius = 2.6f,
            scatterForce = 16.0f,
            droneScale = 1.0f,
            swoopSpeedMultiplier = 2.10f
        };
    }
}
