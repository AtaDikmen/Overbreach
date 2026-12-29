using System;
using System.Collections.Generic;

namespace Core.Data
{
    [Serializable]
    public class PlayerProgress
    {
        public int Wins;
        public int Losses;
        public int Kills;
        public int Deaths;
        public int Assists;
        public int Matches => Wins + Losses;

        public void RecordMatch(bool won, int kills, int deaths, int assists)
        {
            if(won) Wins++;
            else Losses++;
            Kills   += kills;
            Deaths  += deaths;
            Assists += assists;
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
