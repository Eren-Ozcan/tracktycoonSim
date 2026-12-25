using System;
using System.Collections.Generic;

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

        /// <summary>Everything in a fixed order, to be sent or stored; <see cref="FromNumbers"/> reads it back.</summary>
        public int[] ToNumbers()
        {
            var numbers = new List<int> { TicketsSold, Income };
            foreach (int[] part in Parts)
            {
                numbers.AddRange(part);
            }

            return numbers.ToArray();
        }

        /// <summary>How many numbers <see cref="ToNumbers"/> writes.</summary>
        public static int NumberCount => new DaySummary().ToNumbers().Length;

        public static DaySummary FromNumbers(IReadOnlyList<int> numbers)
        {
            var summary = new DaySummary { TicketsSold = numbers[0], Income = numbers[1] };
            int next = 2;
            foreach (int[] part in summary.Parts)
            {
                for (int i = 0; i < part.Length; i++)
                {
                    part[i] = numbers[next++];
                }
            }

            return summary;
        }

        int[][] Parts => new[] { spent, happy, visitors, complaints };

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

        /// <summary>Takes over what the host's books say. Only for a copy that follows the host.</summary>
        public void Mirror(int money, int held)
        {
            Money = money;
            Held = held;
        }

        /// <summary>Goes on where a saved lot stopped, in the evening.</summary>
        public void Restore(int money, DaySummary today)
        {
            Money = money;
            Held = 0;
            Today = today;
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
