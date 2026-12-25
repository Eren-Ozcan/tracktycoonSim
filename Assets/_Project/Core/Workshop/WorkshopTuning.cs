using System;

namespace TrackTycoon.Core.Workshop
{
    /// <summary>Fuel, damage, tools and barriers. Values live in the WorkshopSettings asset.</summary>
    [Serializable]
    public sealed class WorkshopTuning
    {
        /// <summary>Metres a kart drives on a full tank.</summary>
        public float TankMetres;
        /// <summary>Share of a full tank below which the gauge warns.</summary>
        public float LowFuel;
        public float RefuelSeconds;
        /// <summary>Seconds to repair a kart that is broken down completely.</summary>
        public float RepairSeconds;

        /// <summary>Chance to crash in the tightest corner there is, taken at walking pace. Speed can double it.</summary>
        public float CrashChance;
        /// <summary>How much faster the chance falls than the corner opens: 1 is in step with it.</summary>
        public float SharpnessPower;
        /// <summary>Share of a kart's strength lost in one crash.</summary>
        public float CrashDamage;
        /// <summary>What is left of that damage when a barrier catches the kart.</summary>
        public float BarrierDamageShare;
        /// <summary>How long a kart takes to get going again after a crash, and how fast it rolls until then.</summary>
        public float CrashSeconds;
        public float CrashSpeed;

        /// <summary>Speed of a broken kart on its way to the edge of the road, and how far it looks for a straight.</summary>
        public float LimpSpeed;
        public float LimpMetres;
        public float RopeLength;

        public int BarrierPrice;
    }
}
