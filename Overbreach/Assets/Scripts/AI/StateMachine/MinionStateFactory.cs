using AI.StateMachine.States;

namespace AI.StateMachine
{
    public class MinionStateFactory
    {
        private readonly MinionAICore _context;

        private MinionState _moveState;
        private MinionState _attackState;
        private MinionState _idleState;
        private MinionState _deadState;
        private MinionState _healerState;

        public MinionStateFactory(MinionAICore currentContext)
        {
            _context = currentContext;
        }

        public MinionState Move()   => _moveState ??= new MinionMoveState(_context, this);
        public MinionState Attack() => _attackState ??= new MinionAttackState(_context, this);
        public MinionState Idle()   => _idleState ??= new MinionIdleState(_context, this);
        public MinionState Dead()   => _deadState ??= new MinionDeadState(_context, this);

        public MinionState Healer() => _healerState ??= new MinionHealerState(_context, this);
    }
}
