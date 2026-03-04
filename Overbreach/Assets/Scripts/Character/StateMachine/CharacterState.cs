namespace Character.StateMachine
{
    // State'ler için temel şablonumuz
    public abstract class CharacterState
    {
        protected CharacterStateMachine _ctx;     // Karakterin ana kontrolcüsüne referans
        protected CharacterStateFactory _factory; // Diğer state'lere geçiş yapabilmek için

        public CharacterState(CharacterStateMachine currentContext, CharacterStateFactory stateFactory)
        {
            _ctx     = currentContext;
            _factory = stateFactory;
        }

        // State'e ilk girildiğinde çalışır (Örn: Animasyonu başlat)
        public abstract void EnterState();

        // Her karede çalışır (Örn: Input kontrolü)
        public abstract void UpdateState();

        // State'den çıkarken çalışır (Örn: Parametreleri sıfırla)
        public abstract void ExitState();

        // State içinde başka bir State'e geçiş şartlarını kontrol eder
        public abstract void CheckSwitchStates();

        // Yardımcı metot: State'leri başlatmak için
        protected void SwitchState(CharacterState newState)
        {
            _ctx.SwitchState(newState);
        }
    }
}
