using TrackTycoon.Core.Building;
using TrackTycoon.Core.Day;
using TrackTycoon.Gameplay.Day;
using UnityEngine;

namespace TrackTycoon.Gameplay.Building
{
    /// <summary>The switch on the lot that opens the day and closes it early.</summary>
    public sealed class KartSwitch : Usable
    {
        [SerializeField] DayManager day;
        [SerializeField] Transform lever;
        [SerializeField] float leverAngle = 35f;

        public DayManager Day => day;
        public override int Look => (int)day.Phase;

        void Start()
        {
            day.PhaseChanged += Refresh;
            Refresh();
        }

        void OnDestroy()
        {
            if (day != null)
            {
                day.PhaseChanged -= Refresh;
            }
        }

        public override BuildRefusal Use(int player) => day.Phase == DayPhase.Evening ? day.RequestOpen() : day.RequestClose();

        void Refresh() => lever.localRotation = Quaternion.Euler(day.Phase == DayPhase.Open ? leverAngle : -leverAngle, 0f, 0f);
    }
}
