using TrackTycoon.Core.Day;
using TrackTycoon.Gameplay.Day;
using UnityEngine;
using UnityEngine.UI;

namespace TrackTycoon.Player
{
    /// <summary>Shows which day it is and how long it stays open. Texts move to localization in Step 8.</summary>
    public sealed class DayHud : MonoBehaviour
    {
        [SerializeField] DayManager day;
        [SerializeField] Text line;

        void LateUpdate()
        {
            int held = day.Business.HeldMoney;
            string till = $"Kasa: {day.Business.Money - held}" + (held > 0 ? $" (+{held} bekleyen bilet)" : string.Empty);
            int stranded = day.Workshop.StrandedCount;
            string waiting = stranded > 0 ? $"   |   Çekilmeyi bekleyen kart: {stranded}" : string.Empty;
            string text = $"{Describe()}   |   {till}{waiting}";
            if (line.text != text)
            {
                line.text = text;
            }
        }

        string Describe()
        {
            switch (day.Phase)
            {
                case DayPhase.Open:
                    int seconds = Mathf.CeilToInt(day.SecondsLeft);
                    return $"{day.Day}. gün   |   Açık   |   {seconds / 60}:{seconds % 60:00}";
                case DayPhase.Closing:
                    return $"{day.Day}. gün   |   Kapanıyor, son seans bitiyor";
                default:
                    return $"Akşam   |   Sırada {day.Day}. gün";
            }
        }
    }
}
