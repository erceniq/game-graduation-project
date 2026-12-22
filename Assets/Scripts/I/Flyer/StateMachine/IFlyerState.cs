namespace HUMAN.Flyer.StateMachine
{
    public interface IFlyerState
    {
        void Enter();
        void Tick(float deltaTime);
        void FixedTick(float fixedDeltaTime);
        void Exit();
    }
}
