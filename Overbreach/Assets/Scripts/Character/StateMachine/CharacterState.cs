namespace Character.StateMachine
{
    public abstract class CharacterState
    {
        protected CharacterStateMachine _ctx;
        protected CharacterStateFactory _factory;

        public CharacterState(CharacterStateMachine currentContext, CharacterStateFactory stateFactory)
        {
            _ctx     = currentContext;
            _factory = stateFactory;
        }

        public abstract void EnterState();

        public abstract void UpdateState();

        public abstract void ExitState();

        public abstract void CheckSwitchStates();

        protected void SwitchState(CharacterState newState)
        {
            _ctx.SwitchState(newState);
        }
    }
}
