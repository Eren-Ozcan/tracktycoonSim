using System;

namespace TrackTycoon.Core.Building
{
    public enum BarrierPlace
    {
        /// <summary>On the stack where the truck unloads them.</summary>
        Stacked,
        Carried,
        Fitted,
    }

    /// <summary>One barrier. Plain numbers, so it can be sent as it is. Values that do not matter for its place are zero.</summary>
    public struct BarrierRecord : IEquatable<BarrierRecord>
    {
        public BarrierPlace Place;
        /// <summary>The player who carries it.</summary>
        public int Carrier;
        /// <summary>The number of the corner piece it is fitted to.</summary>
        public int Corner;

        public bool Equals(BarrierRecord other) => Place == other.Place && Carrier == other.Carrier && Corner == other.Corner;
        public override bool Equals(object other) => other is BarrierRecord record && Equals(record);
        public override int GetHashCode() => HashCode.Combine(Place, Carrier, Corner);
    }
}
