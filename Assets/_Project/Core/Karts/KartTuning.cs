using System;

namespace TrackTycoon.Core.Karts
{
    /// <summary>What a kart can physically do. Values live in the KartSettings asset. Metres and seconds.</summary>
    [Serializable]
    public sealed class KartSpecs
    {
        public float Length;
        public float Width;
        public float TopSpeed;
        public float ReverseSpeed;
        public float Acceleration;
        public float Braking;
        /// <summary>Largest sideways acceleration the tyres can give before the kart slides.</summary>
        public float Grip;
        /// <summary>1 / tightest turning radius.</summary>
        public float MaxCurvature;
    }

    /// <summary>How AI drivers behave. Values live in the KartSettings asset. Metres and seconds.</summary>
    [Serializable]
    public sealed class DriverTuning
    {
        /// <summary>Sideways acceleration drivers plan corners with; below the kart's grip to leave a margin.</summary>
        public float CorneringAcceleration;
        /// <summary>Deceleration drivers plan braking points with; below the kart's braking.</summary>
        public float PlannedBraking;
        /// <summary>The slowest driver's share of the planned speed; the fastest drives at 1.</summary>
        public float SlowestPace;

        public float LookAhead;
        public float LookAheadPerSpeed;

        /// <summary>Free space kept to the kart in front.</summary>
        public float FollowGap;
        /// <summary>Distance from the road centre while two karts are side by side.</summary>
        public float LaneOffset;
        /// <summary>Distance from the road centre to the middle of a broken kart, which stands on the right.</summary>
        public float EdgeOffset;
        /// <summary>Sideways speed when changing lane.</summary>
        public float LaneChangeSpeed;
        /// <summary>A pass may begin when the free space to the kart in front is below this.</summary>
        public float PassStartGap;
        /// <summary>Straight road needed ahead of the slower kart for a pass to begin.</summary>
        public float PassMinStraight;
        /// <summary>Speed of a kart that is letting another one by, as a share of its planned speed.</summary>
        public float YieldPace;

        /// <summary>Standing still this long while wanting to move counts as stuck.</summary>
        public float StuckSeconds;
        public float ReverseSeconds;
        /// <summary>Tries at reversing free before the kart is put back on the road.</summary>
        public int ReverseAttempts;
        /// <summary>Longest time off the road before the kart is put back on it.</summary>
        public float OffRoadSeconds;
        /// <summary>Longest time without any progress, whatever the reason, before the kart is put back.</summary>
        public float IdleSeconds;
    }
}
