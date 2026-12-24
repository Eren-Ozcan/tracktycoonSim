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

        public override void Use(int player)
        {
            if (day.Phase == DayPhase.Evening)
            {
                day.RequestOpen();
            }
            else
            {
                day.RequestClose();
            }
        }

        void Refresh() => lever.localRotation = Quaternion.Euler(day.Phase == DayPhase.Open ? leverAngle : -leverAngle, 0f, 0f);
    }
}
