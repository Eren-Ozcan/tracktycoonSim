using TrackTycoon.Core.Business;
using UnityEngine;

namespace TrackTycoon.Gameplay.Business
{
    /// <summary>All prices and all numbers that decide what customers think.</summary>
    [CreateAssetMenu(menuName = "Track Tycoon/Business Settings")]
    public sealed class BusinessSettings : ScriptableObject
    {
        [SerializeField] BusinessTuning tuning = new BusinessTuning();

        public BusinessTuning Tuning => tuning;
    }
}
