using Character.Combat;
using UnityEngine;

namespace AI
{
    // A seat keeps its temperament across deaths, class changes and lobby redraws.
    internal readonly struct BotProfile
    {
        internal enum Style { Aggressive, Cautious, Supportive, Opportunist }
        internal enum Role { Frontline, Ranged, Sustain, Skirmisher, Siege, Other }

        internal readonly Style  Temperament;
        private readonly  Role   _role;
        private readonly  string _classId;

        internal static Style ForSeat(int seat) => (Style)(seat % 4);

        internal static Role RoleOf(string id) => id switch
                                                  {
                                                      "class_warrior" or "class_dragonknight" => Role.Frontline,
                                                      "class_archer" or "class_mage"          => Role.Ranged,
                                                      "class_druid" or "class_paladin"        => Role.Sustain,
                                                      "class_assassin" or "class_riftwalker"  => Role.Skirmisher,
                                                      "class_engineer" or "class_necromancer" => Role.Siege,
                                                      _                                       => Role.Other
                                                  };

        internal static int DraftScore(Role role, int sameClass, int sameRole) =>
            (int)role + sameRole * 10 + sameClass * 100;

        internal BotProfile(int seat, string classId)
        {
            Temperament = ForSeat(seat);
            _classId    = classId;
            _role       = RoleOf(classId);
        }

        internal float TradeChance(bool ranged, float healthLead, bool advantage)
        {
            float chance = Temperament switch
                           {
                               Style.Aggressive => 0.73f,
                               Style.Cautious   => 0.24f,
                               Style.Supportive => advantage ? 0.72f : 0.33f,
                               _                => healthLead >= 0.15f ? 0.83f : 0.27f
                           };
            return Mathf.Clamp(chance + (ranged ? 0.08f : 0f) + (advantage ? 0.15f : 0f)
                               + Mathf.Clamp(healthLead, -0.25f, 0.2f), 0.05f, 0.96f);
        }

        internal float Spacing => Temperament switch
                                  {
                                      Style.Cautious   => 2f,
                                      Style.Supportive => 1f,
                                      Style.Aggressive => -1f,
                                      _                => 0f
                                  };

        internal float KiteDistance  => 5f + Spacing + (_role == Role.Sustain ? 1f : 0f);
        internal float HealThreshold => Temperament == Style.Supportive ? 0.78f : 0.65f;

        internal float Caution(bool outnumbered) => Temperament switch
                                                    {
                                                        Style.Cautious    => 11f,
                                                        Style.Supportive  => outnumbered ? 9f : 4f,
                                                        Style.Opportunist => outnumbered ? 10f : 0f,
                                                        _                 => outnumbered ? 0f : -4f
                                                    };

        // Never extend the existing pursuit time, travel distance or defence leash.
        internal float Pursuit(bool finishing) => Temperament switch
                                                  {
                                                      Style.Cautious    => 0.65f,
                                                      Style.Supportive  => 0.72f,
                                                      Style.Opportunist => finishing ? 1f : 0.7f,
                                                      _                 => 1f
                                                  };

        internal float TargetBonus(float health, bool casting, bool focused, bool threateningAlly)
        {
            float score                                                   = focused ? 3f : 0f;
            if(Temperament == Style.Supportive && threateningAlly) score  += 4f;
            if(Temperament == Style.Opportunist && health <= 0.35f) score += 3f;
            if(Temperament == Style.Aggressive && casting) score          += 1.5f;
            if(_classId == "class_assassin" && health <= 0.35f) score     += 2f;
            if(_role == Role.Frontline && threateningAlly) score          += 2f;
            return score;
        }

        internal float TaskBonus(BotTeamPlan.Task task) => task switch
                                                           {
                                                               BotTeamPlan.Task.Assist => (_role == Role.Sustain ? 9f : 0f) +
                                                                                          (Temperament == Style.Supportive ? 8f : 0f),
                                                               BotTeamPlan.Task.Guard => (_classId == "class_engineer" ? 9f : 0f) +
                                                                                         (Temperament == Style.Cautious ? 5f : 0f),
                                                               BotTeamPlan.Task.Push => (_role is Role.Frontline or Role.Siege ? 6f : 0f) +
                                                                                        (Temperament == Style.Aggressive ? 5f : 0f),
                                                               _ => 0f
                                                           };

        private int Preference(PerkStat stat)
        {
            return stat switch
                   {
                       PerkStat.DruidAllyHeal or PerkStat.DruidGroveHeal or PerkStat.PaladinGuardHeal or
                           PerkStat.PaladinSacredHeal or PerkStat.EngineerRepairPower or PerkStat.EngineerMinionHeal or
                           PerkStat.RiftwalkerGateShield or PerkStat.DragonKnightBannerRadius =>
                           Temperament == Style.Supportive ? 4 : Temperament == Style.Cautious ? 2 : 0,
                       PerkStat.ArcherBounceRange or PerkStat.MageMeteorRange or PerkStat.PaladinArmor or
                           PerkStat.MageHealPerMark or PerkStat.EngineerCastRange or PerkStat.DruidCastRange or
                           PerkStat.AssassinRecall or PerkStat.RiftwalkerDoubleBlink or PerkStat.WarriorSwingRadius or
                           PerkStat.NecromancerSoulRange => Temperament == Style.Cautious ? 3 : 1,
                       PerkStat.AssassinExecution or PerkStat.AssassinBackstab or PerkStat.ArcherPiercePower or
                           PerkStat.MageDetonationPower or PerkStat.RiftwalkerSwapRange or PerkStat.WarriorRushReduction =>
                           Temperament == Style.Opportunist ? 4 : Temperament == Style.Aggressive ? 2 : 0,
                       _ => Temperament == Style.Aggressive ? 3 : 1
                   };
        }

        private int Rate(Perk perk)
        {
            if(perk == null) return -1;
            int best = 0;
            if(perk.Modifiers != null)
                foreach(var mod in perk.Modifiers)
                    best = Mathf.Max(best, Preference(mod.Stat));
            return best;
        }

        internal int Choose(Perk left, Perk right, int fallback)
        {
            int a = Rate(left), b = Rate(right);
            return a == b ? fallback : a > b ? 0 : 1;
        }
    }
}
