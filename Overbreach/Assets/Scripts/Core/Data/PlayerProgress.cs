using System;
using System.Collections.Generic;

namespace Core.Data
{
    [Serializable]
    public class PlayerProgress
    {
        public int Level;
        public int XP;

        public PlayerProgress()
        {
            Level = 1;
            XP    = 0;
        }
    }

    [Serializable]
    public class PlayerInventory
    {
        // Tüm kilitli/açık eşyaların ID'leri
        public List<string> UnlockedItems;

        // Older inventories predate Prism. Do not touch equipped decks or remove existing items.
        public void IncludePrism()
        {
            UnlockedItems ??= new List<string>();
            if(!UnlockedItems.Contains("twr_prism")) UnlockedItems.Add("twr_prism");
        }

        public PlayerInventory()
        {
            UnlockedItems = new List<string> { "twr_scorch", "twr_tesla", "twr_cryo", "twr_hawk", "twr_prism", "unit_golem", "unit_healerdrone", "unit_caraxes", "class_warrior" };
        }
    }

    [Serializable]
    public class Deck
    {
        public string       DeckName;
        public List<string> SelectedTowers = new List<string>();
        public List<string> SelectedUnits  = new List<string>();

        public Deck(string defaultName)
        {
            DeckName = defaultName;
        }
    }

    [Serializable]
    public class PlayerLoadout
    {
        public int        ActiveDeckIndex = 0;
        public List<Deck> Decks           = new List<Deck>();

        public PlayerLoadout()
        {
            Decks.Add(new Deck("Loadout 1"));
            Decks.Add(new Deck("Loadout 2"));
            Decks.Add(new Deck("Loadout 3"));
        }
    }

    [Serializable]
    public class PlayerSettings
    {
        public string Language;
        public float  MasterVol;
        public float  SFXVol;
        public float  UIVol;
        public float  MusicVol;
        public float  AmbienceVol;
        public float  VoiceChatVol;
        public float  NarratorVol;

        public PlayerSettings()
        {
            Language     = "TR";
            MasterVol    = 1.0f;
            SFXVol       = 1.0f;
            UIVol        = 1.0f;
            MusicVol     = 1.0f;
            AmbienceVol  = 1.0f;
            VoiceChatVol = 1.0f;
            NarratorVol  = 1.0f;
        }
    }
}
