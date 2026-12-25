using TrackTycoon.Core.Day;
using TrackTycoon.Gameplay.Day;
using TrackTycoon.Gameplay.Texts;
using UnityEngine;
using UnityEngine.UI;

namespace TrackTycoon.Player
{
    /// <summary>Shows which day it is and how long it stays open.</summary>
    public sealed class DayHud : MonoBehaviour
    {
        [SerializeField] DayManager day;
        [SerializeField] Text line;

        void LateUpdate()
        {
            int held = day.Business.HeldMoney;
            string till = GameText.Of("hud.till", day.Business.Money - held) + (held > 0 ? $" {GameText.Of("hud.held", held)}" : string.Empty);
            int stranded = day.Workshop.StrandedCount;
            string waiting = stranded > 0 ? $"   |   {GameText.Of("hud.stranded", stranded)}" : string.Empty;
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
                    return GameText.Of("hud.day-open", day.Day, $"{seconds / 60}:{seconds % 60:00}");
                case DayPhase.Closing:
                    return GameText.Of("hud.day-closing", day.Day);
                default:
                    return GameText.Of("hud.evening", day.Day);
            }
        }
    }
}
