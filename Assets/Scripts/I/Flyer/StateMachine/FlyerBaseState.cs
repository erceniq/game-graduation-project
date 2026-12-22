namespace HUMAN.Flyer.StateMachine
{
    public abstract class FlyerBaseState : IFlyerState
    {
        protected readonly FlyerBrain brain;
        protected readonly FlyerStateMachine stateMachine;

        protected FlyerBaseState(FlyerBrain brain, FlyerStateMachine stateMachine)
        {
            this.brain = brain;
            this.stateMachine = stateMachine;
        }

        public virtual void Enter() { }
        public virtual void Tick(float deltaTime) { }
        public virtual void FixedTick(float fixedDeltaTime) { }
        public virtual void Exit() { }
    }
}
