using System;
using TrackTycoon.Core.Day;
using Unity.Netcode;

namespace TrackTycoon.Gameplay.Session
{
    /// <summary>Everything the lot has only one of, as the host tells the other players about it.</summary>
    struct LotFacts : INetworkSerializeByMemcpy, IEquatable<LotFacts>
    {
        public int Day;
        public DayPhase Phase;
        /// <summary>Whole seconds, so that the clock is sent once a second and not all the time.</summary>
        public int SecondsLeft;
        public bool IsLocked;
        public int Money;
        public int Held;
        public int Karts;
        public int KartsOrdered;
        public int BarriersOrdered;
        public int Rider;
        public bool TruckIsOut;
        public bool HasOpened;

        public bool Equals(LotFacts other)
        {
            return Day == other.Day && Phase == other.Phase && SecondsLeft == other.SecondsLeft && IsLocked == other.IsLocked
                && Money == other.Money && Held == other.Held && Karts == other.Karts && KartsOrdered == other.KartsOrdered && BarriersOrdered == other.BarriersOrdered
                && Rider == other.Rider && TruckIsOut == other.TruckIsOut && HasOpened == other.HasOpened;
        }

        public override bool Equals(object other) => other is LotFacts facts && Equals(facts);

        public override int GetHashCode() => HashCode.Combine(Day, Phase, SecondsLeft, Money, Karts, Rider);
    }
}
