using System;
using Enums;
using UnityEngine;

namespace Classes
{
    /// <summary>
    /// Oyun içi global eventlerin toplandığı sınıf.
    /// Minyon AI'ı ile Ekonomi/XP sistemlerinin birbirine sıkı sıkıya bağlanmasını (Coupling) engeller.
    /// </summary>
    public static class GameplayEvents
    {
        // Parametreler: Ölen Minyonun Takımı, Ölüm Pozisyonu, Verilecek Altın, Verilecek XP
        public static Action<Team, Vector3, int, int> OnMinionDied;
    }
}
