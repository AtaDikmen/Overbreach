using Enums;

namespace Classes
{
    // Bir "Perk" veya "Buff"ın matematiksel temsili
    public class StatModifier
    {
        public readonly float       Value;
        public readonly StatModType Type;
        public readonly int         Order;
        public readonly object      Source; // Bu buff kimden geldi? (Silmek için lazım olur)

        public StatModifier(float value, StatModType type, int order, object source = null)
        {
            Value  = value;
            Type   = type;
            Order  = order;
            Source = source;
        }

        public StatModifier(float value, StatModType type) : this(value, type, (int)type) { }
    }
}
