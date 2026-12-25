using System;

namespace TrackTycoon.Core.Workshop
{
    public enum KartPlace
    {
        /// <summary>In its place in the garage, also while a customer gets in.</summary>
        Parked,
        Driving,
        /// <summary>Broken down and on its way to the edge of the road.</summary>
        Limping,
        /// <summary>Stands somewhere on the lot and waits for a tow.</summary>
        Stranded,
        Towed,
    }

    /// <summary>One kart as the rules, the interface and the other players see it. Plain numbers, so it can be sent as it is.</summary>
    public struct KartRecord : IEquatable<KartRecord>
    {
        /// <summary>Share of a full tank.</summary>
        public float Fuel;
        /// <summary>0 is as new, 1 is broken down.</summary>
        public float Damage;
        public KartPlace Place;

        public bool Equals(KartRecord other) => Fuel == other.Fuel && Damage == other.Damage && Place == other.Place;
        public override bool Equals(object other) => other is KartRecord record && Equals(record);
        public override int GetHashCode() => HashCode.Combine(Fuel, Damage, Place);
    }

    /// <summary>Values are stored in scenes: never renumber, only add.</summary>
    public enum ToolKind
    {
        FuelCan = 0,
        Toolbox = 1,
        TowRope = 2,
    }

    /// <summary>There is one tool of each kind: who has it, and which kart it works on or pulls.</summary>
    public struct ToolRecord : IEquatable<ToolRecord>
    {
        public const int Nobody = -1;
        public const int NoKart = -1;

        public static readonly ToolRecord OnItsHook = new ToolRecord { Holder = Nobody, Kart = NoKart };

        public int Holder;
        public int Kart;

        public bool Equals(ToolRecord other) => Holder == other.Holder && Kart == other.Kart;
        public override bool Equals(object other) => other is ToolRecord record && Equals(record);
        public override int GetHashCode() => HashCode.Combine(Holder, Kart);
    }
}
