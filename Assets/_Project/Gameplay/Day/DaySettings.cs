using TrackTycoon.Core.Day;
using UnityEngine;

namespace TrackTycoon.Gameplay.Day
{
    /// <summary>All tunable numbers of the day cycle.</summary>
    [CreateAssetMenu(menuName = "Track Tycoon/Day Settings")]
    public sealed class DaySettings : ScriptableObject
    {
        [SerializeField] DayTuning tuning = new DayTuning();

        public DayTuning Tuning => tuning;
    }
}
