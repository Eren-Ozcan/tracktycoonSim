using System;
using System.Linq;
using TrackTycoon.Core.Business;
using TrackTycoon.Gameplay.Day;
using UnityEngine;

namespace TrackTycoon.Gameplay.Business
{
    /// <summary>The board on the lot that shows how the last day went. Texts move to localization in Step 8.</summary>
    public sealed class DayBoard : MonoBehaviour
    {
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
            Refresh();
        }

        void OnDestroy()
        {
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
                title.text = "GÜN SONU";
                labels.text = "İlk günden sonra\nburada hesap durur.";
                amounts.text = string.Empty;
                customers.text = string.Empty;
                return;
            }

            // The counter moves on when a day is over, so it is always one ahead of the finished day.
            title.text = $"{day.Day - 1}. GÜN";

            labels.text = $"Bilet ({last.TicketsSold})\nYakıt\nPist parçası\nYeni kart\nGünün sonucu";
            int[] lines = { last.Income, -last.Spent(Expense.Fuel), -last.Spent(Expense.Pieces), -last.Spent(Expense.Karts), last.Net };
            amounts.text = string.Join("\n", lines.Select(amount => amount.ToString("+0;-0;0")));
            string complaints = string.Join(", ", ((Complaint[])Enum.GetValues(typeof(Complaint)))
                .Where(complaint => complaint != Complaint.None && last.Complaints(complaint) > 0)
                .Select(complaint => $"{CustomerFigure.Describe(complaint)} {last.Complaints(complaint)}"));
            customers.text = $"Mutlu aile {Share(last, CustomerType.Family)}, hız meraklısı {Share(last, CustomerType.SpeedFan)}\n"
                + (complaints.Length > 0 ? $"Şikâyet: {complaints}" : "Şikâyet yok");
        }

        static string Share(DaySummary summary, CustomerType type) => $"{summary.Happy(type)}/{summary.Visitors(type)}";
    }
}
