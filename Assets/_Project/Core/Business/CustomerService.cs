using System;
using System.Collections.Generic;
using System.Linq;

namespace TrackTycoon.Core.Business
{
    /// <summary>
    /// Customers from arriving to leaving: queue, ticket, kart, session, verdict. Knows nothing of the scene.
    /// Selling tickets and handing out karts are requests made by players; nothing here does them by itself.
    /// </summary>
    public sealed class CustomerService
    {
        readonly BusinessTuning tuning;
        readonly Books books;
        readonly Random random;
        readonly List<Customer> customers = new List<Customer>();
        readonly int[] came = new int[Enum.GetValues(typeof(CustomerType)).Length];
        TrackCharacter track;
        float nextArrival;
        float gathered;
        float sinceHandOut;

        public CustomerService(BusinessTuning tuning, Books books, int seed)
        {
            this.tuning = tuning;
            this.books = books;
            random = new Random(seed);
        }

        public event Action<Customer> Arrived;

        /// <summary>Raised when somebody turns to go, with or without a verdict.</summary>
        public event Action<Customer> Left;

        /// <summary>Everyone on the lot in order of arrival, without those who are on their way out.</summary>
        public IReadOnlyList<Customer> Customers => customers;

        public IEnumerable<Customer> In(CustomerState state) => customers.Where(customer => customer.State == state);

        /// <summary>Whether the karts that were handed out may leave.</summary>
        public RiderState Riders { get; private set; }

        /// <summary>Starts a day on a track that will not change until it is over.</summary>
        public void Open(TrackCharacter character)
        {
            track = character;
            nextArrival = 0f;
            gathered = 0f;
            Riders = RiderState.None;
        }

        /// <param name="isOpen">False while closing: nobody new comes.</param>
        /// <param name="karts">Karts of the lot that can drive.</param>
        public void Tick(float deltaTime, bool isOpen, int karts)
        {
            nextArrival -= deltaTime;
            if (isOpen && nextArrival <= 0f && In(CustomerState.Queueing).Count() < tuning.QueueSpots)
            {
                nextArrival = tuning.ArrivalSeconds;
                CustomerType type = random.NextDouble() < tuning.FamilyShare ? CustomerType.Family : CustomerType.SpeedFan;
                var customer = new Customer(came.Sum(), type, came[(int)type]);
                came[(int)type]++;
                customers.Add(customer);
                Arrived?.Invoke(customer);
            }

            foreach (Customer customer in customers.ToArray())
            {
                if (customer.State == CustomerState.Driving)
                {
                    continue;
                }

                customer.Waited += deltaTime;
                if (customer.State != CustomerState.Seated && customer.Waited > 2f * tuning.TasteOf(customer.Type).PatienceSeconds)
                {
                    GiveUp(customer);
                }
            }

            int seated = In(CustomerState.Seated).Count();
            // While karts are out, the next session gathers nobody: the returning karts deserve a chance to be handed out.
            gathered = seated > 0 && !In(CustomerState.Driving).Any() ? gathered + deltaTime : 0f;
            sinceHandOut += deltaTime;
            bool enough = !isOpen || seated >= karts || gathered >= tuning.GatherSeconds;
            Riders = seated == 0 ? RiderState.None
                : enough && sinceHandOut >= tuning.BoardSeconds ? RiderState.Ready
                : RiderState.Boarding;
        }

        /// <summary>Sells a ticket to the first in the queue. False when nobody is there.</summary>
        public bool SellTicket()
        {
            Customer first = In(CustomerState.Queueing).FirstOrDefault();
            if (first == null)
            {
                return false;
            }

            first.State = CustomerState.HasTicket;
            books.SellTicket(tuning.TicketPrice);
            return true;
        }

        /// <summary>Gives a kart to whoever has held a ticket longest. False when nobody has one or the kart is taken.</summary>
        public bool HandOut(int kart)
        {
            Customer next = In(CustomerState.HasTicket).FirstOrDefault();
            if (next == null || customers.Any(customer => customer.Kart == kart))
            {
                return false;
            }

            next.State = CustomerState.Seated;
            next.Kart = kart;
            sinceHandOut = 0f;
            return true;
        }

        /// <summary>Everyone who sits in a kart drives off. Returns their karts.</summary>
        public List<int> StartSession()
        {
            var karts = new List<int>();
            foreach (Customer rider in In(CustomerState.Seated))
            {
                rider.State = CustomerState.Driving;
                karts.Add(rider.Kart);
                // The ticket just kept pays for the fuel, however empty the till is.
                books.KeepTicket(tuning.TicketPrice);
                books.TrySpend(Expense.Fuel, tuning.FuelPrice);
            }

            Riders = RiderState.None;
            gathered = 0f;
            return karts;
        }

        /// <summary>The riders get out and leave with their verdict.</summary>
        public void EndSession()
        {
            foreach (Customer rider in In(CustomerState.Driving).ToArray())
            {
                Leave(rider, Verdict.Of(tuning.TasteOf(rider.Type), track, rider.Waited, tuning.HappyFrom));
            }
        }

        /// <summary>The kart broke down on the track, so its rider gets out there and goes home.</summary>
        public void Strand(int kart)
        {
            Customer rider = In(CustomerState.Driving).FirstOrDefault(customer => customer.Kart == kart);
            if (rider != null)
            {
                Leave(rider, new Verdict(0f, Complaint.BrokeDown));
            }
        }

        /// <summary>
        /// Closing time. Riders finish; the others go home. Whoever has a ticket but no kart gets the money back.
        /// </summary>
        public void Close()
        {
            foreach (Customer customer in customers.ToArray())
            {
                if (customer.State == CustomerState.HasTicket)
                {
                    GiveUp(customer);
                }
                else if (customer.State == CustomerState.Queueing)
                {
                    // Came just before closing: no reason to complain, and not counted as a visitor.
                    customer.State = CustomerState.Leaving;
                    customers.Remove(customer);
                    Left?.Invoke(customer);
                }
            }
        }

        /// <summary>Goes home without having driven; a ticket is paid back.</summary>
        void GiveUp(Customer customer)
        {
            if (customer.State == CustomerState.HasTicket)
            {
                books.RefundTicket(tuning.TicketPrice);
            }

            Leave(customer, new Verdict(0f, Complaint.WaitedTooLong));
        }

        void Leave(Customer customer, Verdict verdict)
        {
            customer.Verdict = verdict;
            customer.State = CustomerState.Leaving;
            customer.Kart = -1;
            customers.Remove(customer);
            books.Today.AddVisitor(customer.Type, verdict);
            Left?.Invoke(customer);
        }

        /// <summary>
        /// Takes over the host's customers. Only for a copy that follows the host and never ticks. Customers keep
        /// their object for as long as they are known, so whoever shows them can hold on to it.
        /// </summary>
        /// <param name="records">In order of arrival. Those who are leaving stay in it for a while, to pass on their verdict.</param>
        public void Mirror(IEnumerable<CustomerRecord> records)
        {
            Dictionary<int, Customer> known = customers.ToDictionary(customer => customer.Id);
            customers.Clear();
            foreach (CustomerRecord record in records)
            {
                bool isKnown = known.TryGetValue(record.Id, out Customer customer);
                if (!isKnown && record.State == CustomerState.Leaving)
                {
                    // Already gone here, or left before this copy existed.
                    continue;
                }

                customer = customer ?? new Customer(record.Id, record.Type, record.Look);
                known.Remove(record.Id);
                customer.State = record.State;
                customer.Kart = record.Kart;
                customer.Verdict = record.Verdict;
                if (record.State != CustomerState.Leaving)
                {
                    customers.Add(customer);
                }

                if (!isKnown)
                {
                    Arrived?.Invoke(customer);
                }
            }

            foreach (Customer missed in known.Values)
            {
                missed.State = CustomerState.Leaving;
            }
        }
    }
}
