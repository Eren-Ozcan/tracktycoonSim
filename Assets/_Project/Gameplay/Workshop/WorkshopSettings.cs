using TrackTycoon.Core.Workshop;
using UnityEngine;

namespace TrackTycoon.Gameplay.Workshop
{
    /// <summary>All tunable numbers of fuel, damage, tools and barriers.</summary>
    [CreateAssetMenu(menuName = "Track Tycoon/Workshop Settings")]
    public sealed class WorkshopSettings : ScriptableObject
    {
        [SerializeField] WorkshopTuning tuning = new WorkshopTuning();

        public WorkshopTuning Tuning => tuning;
    }
}
