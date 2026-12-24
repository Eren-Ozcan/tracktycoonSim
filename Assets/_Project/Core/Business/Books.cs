using System;

namespace TrackTycoon.Core.Business
{
    public enum Expense
    {
        Fuel,
        Pieces,
        Karts,
    }

    /// <summary>Money and customers of one day, for the board in the evening.</summary>
    public sealed class DaySummary
    {
        readonly int[] spent = new int[Enum.GetValues(typeof(Expense)).Length];
        readonly int[] happy = new int[Enum.GetValues(typeof(CustomerType)).Length];
        readonly int[] visitors = new int[Enum.GetValues(typeof(CustomerType)).Length];
        readonly int[] complaints = new int[Enum.GetValues(typeof(Complaint)).Length];

        public int TicketsSold { get; internal set; }
        /// <summary>Ticket money that was kept; refunds are already taken off.</summary>
        public int Income { get; internal set; }
        public int Expenses => spent[(int)Expense.Fuel] + spent[(int)Expense.Pieces] + spent[(int)Expense.Karts];
        public int Net => Income - Expenses;

        public int Spent(Expense expense) => spent[(int)expense];
        public int Visitors(CustomerType type) => visitors[(int)type];
        public int Happy(CustomerType type) => happy[(int)type];
        public int Complaints(Complaint complaint) => complaints[(int)complaint];

        internal void AddSpent(Expense expense, int amount) => spent[(int)expense] += amount;

        internal void AddVisitor(CustomerType type, Verdict verdict)
        {
            visitors[(int)type]++;
            if (verdict.IsHappy)
            {
                happy[(int)type]++;
            }
            else
            {
                complaints[(int)verdict.Complaint]++;
            }
        }
    }

    /// <summary>
    /// The only place where money changes. What is bought in the evening counts for the day that follows it.
    /// </summary>
    public sealed class Books
    {
        public Books(int startMoney)
        {
            Money = startMoney;
        }

        public int Money { get; private set; }
        /// <summary>Ticket money of customers who have not driven yet. It may have to be given back.</summary>
        public int Held { get; private set; }
        /// <summary>What may be spent.</summary>
        public int Available => Money - Held;
        public DaySummary Today { get; private set; } = new DaySummary();

        public void SellTicket(int price)
        {
            Money += price;
            Held += price;
            Today.TicketsSold++;
            Today.Income += price;
        }

        public void RefundTicket(int price)
        {
            Money -= price;
            Held -= price;
            Today.TicketsSold--;
            Today.Income -= price;
        }

        /// <summary>The customer drives off: from now on the ticket is not given back.</summary>
        public void KeepTicket(int price) => Held -= price;

        /// <summary>False, and nothing is spent, when there is not enough money.</summary>
        public bool TrySpend(Expense expense, int amount)
        {
            if (amount > Available)
            {
                return false;
            }

            Money -= amount;
            Today.AddSpent(expense, amount);
            return true;
        }

        /// <summary>Hands over the finished day and starts an empty one.</summary>
        public DaySummary CloseDay()
        {
            DaySummary finished = Today;
            Today = new DaySummary();
            return finished;
        }
    }
}
