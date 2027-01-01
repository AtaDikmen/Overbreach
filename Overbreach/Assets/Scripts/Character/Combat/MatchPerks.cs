using System;
using Enums;
using UnityEngine;

namespace Character.Combat
{
    // Explicit IDs keep existing assets stable when adding new stats.
    public enum PerkStat
    {
        WarriorSwingRadius       = 100,
        WarriorBladePower        = 101,
        WarriorSlashPower        = 102,
        WarriorRushReduction     = 103,
        WarriorSlamRadius        = 104,
        WarriorSlamAngle         = 105,
        ArcherArrowPower         = 200,
        ArcherBounces            = 201,
        ArcherBounceRange        = 202,
        ArcherRetention          = 203,
        ArcherChargeTime         = 204,
        ArcherPiercePower        = 205,
        MageOrbPower             = 300,
        MageDetonationPower      = 301,
        MageMarkPower            = 302,
        MageHealPerMark          = 303,
        MageHealPerMarkCap       = 353,
        MageMeteorRate           = 304,
        MageMeteorRange          = 305,
        EngineerRepairPower      = 400,
        EngineerPulsePower       = 401,
        EngineerMinionHeal       = 402,
        EngineerCastRange        = 403,
        EngineerShots            = 404,
        EngineerArcFraction      = 405,
        NecromancerSoulRange     = 500,
        NecromancerSoulLifetime  = 501,
        NecromancerDrainPower    = 502,
        NecromancerCursePower    = 503,
        NecromancerSpiritCount   = 504,
        NecromancerSpiritPower   = 505,
        DruidThornPower          = 600,
        DruidCastRange           = 601,
        DruidAllyHeal            = 602,
        DruidHealPerHit          = 603,
        DruidHealPerHitCap       = 653,
        DruidGroveHeal           = 604,
        DruidGroveDamage         = 605,
        PaladinGuardRadius       = 700,
        PaladinArmor             = 701,
        PaladinGuardHeal         = 702,
        PaladinGuardDamage       = 703,
        PaladinSacredHeal        = 704,
        PaladinSacredDamage      = 705,
        AssassinBackstab         = 800,
        AssassinFlurry           = 801,
        AssassinRecall           = 802,
        AssassinVanish           = 803,
        AssassinExecution        = 804,
        AssassinChainKill        = 805,
        RiftwalkerVoidPower      = 900,
        RiftwalkerVoidSpeed      = 901,
        RiftwalkerSwapRange      = 902,
        RiftwalkerDoubleBlink    = 903,
        RiftwalkerGateDuration   = 904,
        RiftwalkerGateShield     = 905,
        DragonKnightFuryGain     = 1000,
        DragonKnightPower        = 1001,
        DragonKnightBannerRadius = 1002,
        DragonKnightDuration     = 1003,
        DragonKnightSoulEater    = 1004,
        DragonKnightNightmare    = 1005,
    }

    public enum PerkOperation { Set, Add, Multiply }

    [Serializable]
    public struct PerkModifier
    {
        public          PerkStat      Stat;
        public          PerkOperation Operation;
        [Min(0)] public float         Value;
    }

    [Serializable]
    public sealed class Perk
    {
        public            string         Title;
        [TextArea] public string         Description;
        public            string         EnglishTitle;
        [TextArea] public string         EnglishDescription;
        public            SkillType      Skill;
        public            PerkModifier[] Modifiers;

        public string Describe(bool turkish)
        {
            var text    = turkish ? Description : EnglishDescription;
            var culture = System.Globalization.CultureInfo.GetCultureInfo(turkish ? "tr-TR" : "en-US");
            for(int i = 0; i < Modifiers.Length; i++)
            {
                float value = Modifiers[i].Value;
                text = text.Replace("{" + i + "}", value.ToString("0.##", culture))
                           .Replace("{" + i + "%}", (value * 100f).ToString("0.##", culture))
                           .Replace("{" + i + "+}", ((value - 1f) * 100f).ToString("0.##", culture));
            }
            return text;
        }
    }

    [Serializable]
    public sealed class PerkTier
    {
        [Min(1)] public int  XpCost;
        public          Perk Left, Right;
    }

    // Selection state belongs to the character. Class assets are shared and read-only in play.
    public sealed class MatchPerks
    {
        private readonly PerkTier[] _tiers;
        private readonly Perk[]     _selected;
        private          int        _levelStart;

        public int   Xp                  { get; private set; }
        public int   Level               { get; private set; } = 1;
        public int   SelectedCount       { get; private set; }
        public int   PendingLevel        => SelectedCount + 2;
        public bool  Pending             => PendingLevel <= Level;
        public bool  AtCap               => Level > _tiers.Length;
        public int   LevelXp             => Xp - _levelStart;
        public int   LevelCost           => AtCap ? 0 : _tiers[Level - 1].XpCost;
        public float Progress            => AtCap ? 1f : (float)LevelXp / LevelCost;
        public Perk  Selected(int index) => _selected[index];

        public Perk Option(int slot)
        {
            if(!Pending || slot is < 0 or > 1) return null;
            var tier = _tiers[SelectedCount];
            return slot == 0 ? tier.Left : tier.Right;
        }

        public MatchPerks(PerkTier[] tiers)
        {
            _tiers    = tiers;
            _selected = new Perk[tiers.Length];
        }

        public void SetTotalXp(int total)
        {
            if(AtCap || total <= Xp) return;
            Xp = total;
            while(!AtCap && LevelXp >= LevelCost)
            {
                _levelStart += LevelCost;
                Level++;
            }
            if(AtCap) Xp = _levelStart;
        }

        internal int Choices { get; private set; }

        internal void Restore(int xp, int bits)
        {
            SetTotalXp(xp);
            while(Pending)
            {
                int choice = (bits >> (SelectedCount * 2)) & 3;
                if(choice == 0 || !TryChoose(PendingLevel, choice - 1)) break;
            }
        }

        public bool TryChoose(int level, int slot)
        {
            var choice = Option(slot);
            if(choice == null || level != PendingLevel) return false;
            Choices                    |= (slot + 1) << (SelectedCount * 2);
            _selected[SelectedCount++] =  choice;
            return true;
        }

        public bool Has(PerkStat stat)
        {
            for(int i = 0; i < SelectedCount; i++)
                foreach(var mod in _selected[i].Modifiers)
                    if(mod.Stat == stat)
                        return true;
            return false;
        }

        public float Modify(PerkStat stat, float value)
        {
            for(int i = 0; i < SelectedCount; i++)
                foreach(var mod in _selected[i].Modifiers)
                {
                    if(mod.Stat != stat) continue;
                    value = mod.Operation switch
                            {
                                PerkOperation.Add      => value + mod.Value,
                                PerkOperation.Multiply => value * mod.Value,
                                _                      => mod.Value
                            };
                }
            return value;
        }
    }
}
