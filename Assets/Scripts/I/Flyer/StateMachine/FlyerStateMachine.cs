using System;

namespace HUMAN.Flyer.StateMachine
{
    public class FlyerStateMachine
    {
        public IFlyerState CurrentState { get; private set; }
        public IFlyerState PreviousState { get; private set; }

        public event Action<IFlyerState> OnStateChanged;

        public void ChangeState(IFlyerState newState)
        {
            if (newState == null || newState == CurrentState) return;

            CurrentState?.Exit();
            PreviousState = CurrentState;
            CurrentState = newState;
            CurrentState.Enter();

            OnStateChanged?.Invoke(CurrentState);
        }

        public void Tick(float deltaTime) => CurrentState?.Tick(deltaTime);
        public void FixedTick(float fixedDeltaTime) => CurrentState?.FixedTick(fixedDeltaTime);
    }
}
