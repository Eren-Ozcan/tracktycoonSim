using System;

namespace TrackTycoon.Core.Business
{
    /// <summary>What a customer type wants from a track. Values live in the BusinessSettings asset.</summary>
    [Serializable]
    public sealed class CustomerTaste
    {
        /// <summary>The track they came for, from 0 (easy) to 1 (hard).</summary>
        public float IdealDifficulty;
        /// <summary>How far from the ideal a track may be before it gives them nothing.</summary>
        public float DifficultyTolerance;
        /// <summary>Speed score from which a track is fast enough for them; 0 when they do not care.</summary>
        public float WantedSpeed;
        /// <summary>Seconds they wait for a kart without minding. After twice as long they leave, ticket or not.</summary>
        public float PatienceSeconds;

        public float DifficultyWeight;
        public float SpeedWeight;
        /// <summary>Has to be more than 1 - HappyFrom; otherwise nobody minds waiting on a track they like.</summary>
        public float WaitWeight;
    }

    /// <summary>Turns corners and speeds of a track into scores from 0 to 1.</summary>
    [Serializable]
    public sealed class TrackScale
    {
        /// <summary>Points for a corner of the tightest kind; wider ones count in proportion to their curvature.</summary>
        public float CornerPoints;
        /// <summary>Extra points when a corner turns the other way than the one before it.</summary>
        public float DirectionChangePoints;
        public float EasyPoints;
        public float HardPoints;
        /// <summary>Average metres per second over a lap that score 0 and 1.</summary>
        public float SlowSpeed;
        public float FastSpeed;
    }

    /// <summary>Prices, customers and starting values. Values live in the BusinessSettings asset.</summary>
    [Serializable]
    public sealed class BusinessTuning
    {
        public int StartMoney;
        public int StartKarts;
        public int MaxKarts;
        public int TicketPrice;
        /// <summary>For one kart and one session. Paid out of the ticket, so it must not cost more than one.</summary>
        public int FuelPrice;
        public int PiecePrice;
        public int KartPrice;

        public float ArrivalSeconds;
        public int QueueSpots;
        /// <summary>Share of families among the customers; the others are speed fans.</summary>
        public float FamilyShare;
        /// <summary>A session starts this long after the first kart was handed out, or at once when all are taken.</summary>
        public float GatherSeconds;
        /// <summary>Time to walk to the kart and get in; no session starts sooner after a kart was handed out.</summary>
        public float BoardSeconds;
        /// <summary>Satisfaction from which a customer leaves happy, without a complaint.</summary>
        public float HappyFrom;

        public CustomerTaste Family = new CustomerTaste();
        public CustomerTaste SpeedFan = new CustomerTaste();
        public TrackScale Track = new TrackScale();

        public CustomerTaste TasteOf(CustomerType type) => type == CustomerType.Family ? Family : SpeedFan;
    }
}
