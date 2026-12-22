using System;
using UnityEngine;
using HUMAN.Combat;

namespace HUMAN.Core
{
    public interface IEnemyStatusProvider
    {
        float CurrentHealth { get; }
        float MaxHealth { get; }
        bool IsAlive { get; }
        bool IsStaggered { get; }
        Transform Target { get; }
        PoiseSystem PoiseSystem { get; }

        event Action<float, float> OnHealthChanged;
        event Action OnDeath;
        event Action<bool> OnStaggerStateChanged;

        void EnsureInitialized();
    }
}
