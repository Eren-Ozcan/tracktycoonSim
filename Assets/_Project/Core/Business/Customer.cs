using System;

namespace TrackTycoon.Core.Business
{
    /// <summary>Values are stored in scenes and prefabs: never renumber, only add.</summary>
    public enum CustomerType
    {
        Family = 0,
        SpeedFan = 1,
    }

    public enum CustomerState
    {
        Queueing,
        /// <summary>Has paid and waits for a kart.</summary>
        HasTicket,
        /// <summary>Sits in a kart that has not left yet.</summary>
        Seated,
        Driving,
        /// <summary>On the way out; the verdict is final.</summary>
        Leaving,
    }

    /// <summary>The karts that were handed out but have not left.</summary>
    public enum RiderState
    {
        None,
        /// <summary>Still getting in, or waiting for others.</summary>
        Boarding,
        Ready,
    }

    public enum Complaint
    {
        None,
        TooHard,
        TooEasy,
        TooSlow,
        WaitedTooLong,
        /// <summary>The kart broke down under them.</summary>
        BrokeDown,
    }

    /// <summary>What a customer thinks when leaving.</summary>
    public readonly struct Verdict
    {
        /// <summary>From 0 to 1.</summary>
        public readonly float Satisfaction;
        /// <summary>The one thing that bothered them most; None when they leave happy.</summary>
        public readonly Complaint Complaint;

        public Verdict(float satisfaction, Complaint complaint)
        {
            Satisfaction = satisfaction;
            Complaint = complaint;
        }

        public bool IsHappy => Complaint == Complaint.None;

        public static Verdict Of(CustomerTaste taste, TrackCharacter track, float waitedSeconds, float happyFrom)
        {
            float gap = track.Difficulty - taste.IdealDifficulty;
            float difficulty = Math.Clamp(1f - MathF.Abs(gap) / taste.DifficultyTolerance, 0f, 1f);
            float speed = taste.WantedSpeed > 0f ? Math.Min(1f, track.Speed / taste.WantedSpeed) : 1f;
            float wait = Math.Clamp(2f - waitedSeconds / taste.PatienceSeconds, 0f, 1f);

            float weights = taste.DifficultyWeight + taste.SpeedWeight + taste.WaitWeight;
            float satisfaction = (difficulty * taste.DifficultyWeight + speed * taste.SpeedWeight + wait * taste.WaitWeight) / weights;
            if (satisfaction >= happyFrom)
            {
                return new Verdict(satisfaction, Complaint.None);
            }

            float lostToDifficulty = (1f - difficulty) * taste.DifficultyWeight;
            float lostToSpeed = (1f - speed) * taste.SpeedWeight;
            float lostToWait = (1f - wait) * taste.WaitWeight;
            if (lostToWait >= lostToDifficulty && lostToWait >= lostToSpeed)
            {
                return new Verdict(satisfaction, Complaint.WaitedTooLong);
            }

            if (lostToSpeed > lostToDifficulty)
            {
                return new Verdict(satisfaction, Complaint.TooSlow);
            }

            return new Verdict(satisfaction, gap > 0f ? Complaint.TooHard : Complaint.TooEasy);
        }
    }

    /// <summary>One visitor of the lot. Only <see cref="CustomerService"/> changes it.</summary>
    public sealed class Customer
    {
        public Customer(int id, CustomerType type, int look)
        {
            Id = id;
            Type = type;
            Look = look;
        }

        /// <summary>Never given out twice, so every player's copy means the same customer by it.</summary>
        public int Id { get; }
        /// <summary>How many of this type came before. Counted instead of random, so that two of a kind in a row never look the same.</summary>
        public int Look { get; }
        public CustomerType Type { get; }
        public CustomerState State { get; internal set; } = CustomerState.Queueing;
        /// <summary>Seconds from arriving until the kart left.</summary>
        public float Waited { get; internal set; }
        /// <summary>The kart they sit in; -1 before they are given one.</summary>
        public int Kart { get; internal set; } = -1;
        /// <summary>Null until they leave, and for those who were sent home at closing time before they paid.</summary>
        public Verdict? Verdict { get; internal set; }
    }
}
