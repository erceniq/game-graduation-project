namespace HUMAN.Enemy.StateMachine
{

    public interface IEnemyState
    {
        void Enter();
        void Tick(float deltaTime);
        void FixedTick(float fixedDeltaTime);
        void Exit();
    }
}
