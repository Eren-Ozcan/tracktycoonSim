using System;
using System.Collections.Generic;
using System.Linq;
using TrackTycoon.Core.Business;
using TrackTycoon.Gameplay.Day;
using TrackTycoon.Gameplay.Texts;
using UnityEngine;

namespace TrackTycoon.Gameplay.Business
{
    /// <summary>The board on the lot that shows how the last day went.</summary>
    public sealed class DayBoard : MonoBehaviour
    {
        /// <summary>More do not fit beside each other on the board.</summary>
        const int ComplaintsInARow = 3;

        [SerializeField] DayManager day;
        [SerializeField] LotBusiness business;
        [SerializeField] TextMesh title;
        [SerializeField] TextMesh labels;
        [SerializeField] TextMesh amounts;
        [SerializeField] TextMesh customers;

        public string Text => string.Join("\n", title.text, labels.text, amounts.text, customers.text);

        void Start()
        {
            day.PhaseChanged += Refresh;
            GameText.Changed += Refresh;
            Refresh();
        }

        void OnDestroy()
        {
            GameText.Changed -= Refresh;
            if (day != null)
            {
                day.PhaseChanged -= Refresh;
            }
        }

        void Refresh()
        {
            DaySummary last = business.LastDay;
            if (last == null)
            {
                title.text = GameText.Of("board.title");
                labels.text = GameText.Of("board.empty");
                amounts.text = string.Empty;
                customers.text = string.Empty;
                return;
            }

            // The counter moves on when a day is over, so it is always one ahead of the finished day.
            title.text = GameText.Of("board.day", day.Day - 1);

            labels.text = GameText.Of("board.lines", last.TicketsSold);
            int[] lines = { last.Income, -last.Spent(Expense.Fuel), -last.Spent(Expense.Pieces), -last.Spent(Expense.Karts), last.Net };
            amounts.text = string.Join("\n", lines.Select(amount => amount.ToString("+0;-0;0")));
            string complaints = InRows(((Complaint[])Enum.GetValues(typeof(Complaint)))
                .Where(complaint => complaint != Complaint.None && last.Complaints(complaint) > 0)
                .Select(complaint => $"{GameText.Of(complaint)} {last.Complaints(complaint)}").ToList());
            customers.text = GameText.Of("board.happy", Share(last, CustomerType.Family), Share(last, CustomerType.SpeedFan)) + "\n"
                + (complaints.Length > 0 ? GameText.Of("board.complaints", complaints) : GameText.Of("board.no-complaints"));
        }

        internal static string InRows(IReadOnlyList<string> complaints)
        {
            return string.Concat(complaints.Select((complaint, i) => i == 0 ? complaint : (i % ComplaintsInARow == 0 ? ",\n" : ", ") + complaint));
        }

        static string Share(DaySummary summary, CustomerType type) => $"{summary.Happy(type)}/{summary.Visitors(type)}";
    }
}
