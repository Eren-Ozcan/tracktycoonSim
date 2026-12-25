#if UNITY_EDITOR
using System.Globalization;
using System.Linq;
using System.Text;
using TrackTycoon.Core.Building;
using TrackTycoon.Core.Business;
using TrackTycoon.Core.Workshop;
using TrackTycoon.Gameplay.Building;
using TrackTycoon.Gameplay.Business;
using TrackTycoon.Gameplay.Session;
using UnityEngine;

namespace TrackTycoon.Tests
{
    /// <summary>
    /// Everything two players have to agree on, as text: when the texts are equal, so are the lots. Without the
    /// clock and without places that are always on their way.
    /// </summary>
    static class LotDigest
    {
        public static string Of(LotSession lot)
        {
            var text = new StringBuilder();
            LotBusiness business = lot.Day.Business;
            text.AppendLine($"day {lot.Day.Day} {lot.Day.Phase}, locked {lot.Site.IsLocked}, lap {lot.Site.Validate().IsValid}");
            text.AppendLine($"money {business.Money}, held {business.HeldMoney}, karts {business.Karts} + {business.KartsOrdered}");
            text.AppendLine($"ordered [{string.Join(", ", lot.Day.Ordered)}] and {lot.Day.BarriersOrdered} barriers, truck out {lot.Day.Truck.IsBusy}");
            text.AppendLine($"rider {lot.PlayerKart.Rider}, players [{string.Join(", ", lot.Players.Select(player => player.Number).OrderBy(number => number))}]");
            text.AppendLine($"on the track [{string.Join(", ", lot.Day.Fleet.OnTheLot.Select(kart => kart.Number).OrderBy(number => number))}]");
            text.AppendLine($"parked [{string.Join(", ", lot.Usables.OfType<ParkedKart>().Where(kart => kart.isActiveAndEnabled).Select(kart => kart.Number).OrderBy(number => number))}]");
            text.AppendLine($"last day [{(business.LastDay == null ? "none" : string.Join(", ", business.LastDay.ToNumbers()))}]");
            text.AppendLine(lot.gameObject.scene.GetRootGameObjects().Select(root => root.GetComponentInChildren<DayBoard>()).First(board => board != null).Text);
            foreach (Customer customer in business.Customers)
            {
                text.AppendLine($"customer {customer.Id} {customer.Type} look {customer.Look} {customer.State} kart {customer.Kart}");
            }

            foreach (KartRecord kart in lot.Day.Workshop.DescribeKarts())
            {
                // Fuel burns all the time while a kart drives.
                string fuel = kart.Place == KartPlace.Driving ? "some" : kart.Fuel.ToString("0.00", CultureInfo.InvariantCulture);
                text.AppendLine($"kart {kart.Place}, fuel {fuel}, damage {kart.Damage.ToString("0.00", CultureInfo.InvariantCulture)}");
            }

            text.AppendLine($"tools [{string.Join(", ", lot.Day.Workshop.DescribeTools().Select(tool => $"{tool.Holder} on {tool.Kart}"))}]");
            text.AppendLine($"barriers [{string.Join(", ", lot.Site.Barriers.Select(barrier => $"{barrier.Place} by {barrier.Carrier} at {barrier.Corner}"))}]");
            int index = 0;
            foreach (PieceState piece in lot.Site.Describe())
            {
                string where = piece.Place == PiecePlace.Loose
                    ? $"{piece.Position.ToString("0.00", CultureInfo.InvariantCulture)} yaw {Mathf.RoundToInt(piece.Yaw) % 360}"
                    : piece.Place == PiecePlace.Carried ? $"by {piece.Carrier}" : $"{piece.CellX}, {piece.CellZ} turned {piece.Turns}";
                text.AppendLine($"piece {index++} {piece.Type} {piece.Place} {where}");
            }

            return text.ToString();
        }
    }
}
#endif
