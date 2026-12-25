using System.Linq;
using TrackTycoon.Core.Track;
using TrackTycoon.Gameplay.Texts;

namespace TrackTycoon.Player
{
    /// <summary>Says in words what a road still needs before it is one closed lap.</summary>
    static class RoadText
    {
        public static string Missing(TrackReport report)
        {
            return string.Join(", ", report.Issues.GroupBy(issue => issue.Kind).Select(group => GameText.Of(GameText.KeyOf(group.Key), group.Count())));
        }
    }
}
