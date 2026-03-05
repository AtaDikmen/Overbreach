using Character.StateMachine.States;

namespace Character.StateMachine
{
    public class CharacterStateFactory
    {
        private CharacterStateMachine _context;

        public CharacterStateFactory(CharacterStateMachine currentContext)
        {
            _context = currentContext;
        }

        public CharacterState Grounded() { return new GroundedState(_context, this); }
        public CharacterState Jump()     { return new JumpState(_context, this); }
        public CharacterState Air()      { return new States.AirState(_context, this); }
    }
}
