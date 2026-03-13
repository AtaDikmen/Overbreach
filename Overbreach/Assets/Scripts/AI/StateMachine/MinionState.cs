namespace AI.StateMachine
{
    public abstract class MinionState
    {
        protected MinionAICore _ctx;
        protected MinionStateFactory     _factory;

        public MinionState(MinionAICore currentContext, MinionStateFactory stateFactory)
        {
            _ctx     = currentContext;
            _factory = stateFactory;
        }

        public abstract void EnterState();
        public abstract void UpdateState();
        public abstract void ExitState();
        public abstract void CheckSwitchStates();

        protected void SwitchState(MinionState newState)
        {
            _ctx.SwitchState(newState);
        }
    }
}
