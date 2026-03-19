using Character.StateMachine.States;

namespace Character.StateMachine
{
    public class CharacterStateFactory
    {
        private CharacterStateMachine _context;

        private CharacterState _groundedState;
        private CharacterState _jumpState;
        private CharacterState _airState;
        private CharacterState _deadState;
        private CharacterState _dashState;

        public CharacterStateFactory(CharacterStateMachine currentContext)
        {
            _context = currentContext;
        }

        public CharacterState Grounded() => _groundedState ??= new GroundedState(_context, this);
        public CharacterState Jump()     => _jumpState ??= new JumpState(_context, this);
        public CharacterState Air()      => _airState ??= new AirState(_context, this);
        public CharacterState Dead()     => _deadState ??= new DeadState(_context, this);
        public CharacterState Dash()     => _dashState ??= new DashState(_context, this);
    }
}
