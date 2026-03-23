using System;
using Enums;
using UnityEngine;

namespace Classes
{
    [Serializable]
    public struct NarratorSubtitleData
    {
        public SoundType Type;
        [Tooltip("SoundDB'deki kliplerle aynı sıraya göre altyazıları girin.")]
        public string[] Subtitles;
    }
}
