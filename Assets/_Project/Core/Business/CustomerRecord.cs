using System;

namespace TrackTycoon.Core.Business
{
    /// <summary>What a copy of the lot has to know of a customer. Plain numbers, so it can be sent as it is.</summary>
    public struct CustomerRecord : IEquatable<CustomerRecord>
    {
        const int NoVerdict = -1;

        public int Id;
        public CustomerType Type;
        /// <summary>How many of this type came before; decides the looks.</summary>
        public int Look;
        public CustomerState State;
        public int Kart;
        public float Satisfaction;
        /// <summary>A <see cref="Complaint"/>, or -1 while there is no verdict.</summary>
        public int Complaint;

        public static CustomerRecord Of(Customer customer) => new CustomerRecord
        {
            Id = customer.Id,
            Type = customer.Type,
            Look = customer.Look,
            State = customer.State,
            Kart = customer.Kart,
            Satisfaction = customer.Verdict?.Satisfaction ?? 0f,
            Complaint = customer.Verdict.HasValue ? (int)customer.Verdict.Value.Complaint : NoVerdict,
        };

        public Verdict? Verdict => Complaint == NoVerdict ? (Verdict?)null : new Verdict(Satisfaction, (Complaint)Complaint);

        public bool Equals(CustomerRecord other)
        {
            return Id == other.Id && Type == other.Type && Look == other.Look && State == other.State && Kart == other.Kart
                && Satisfaction == other.Satisfaction && Complaint == other.Complaint;
        }

        public override bool Equals(object other) => other is CustomerRecord record && Equals(record);

        public override int GetHashCode() => HashCode.Combine(Id, State, Kart, Complaint);
    }
}
