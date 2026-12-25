using System.Collections.Generic;
using System.Linq;
using TrackTycoon.Core.Building;
using TrackTycoon.Core.Day;
using TrackTycoon.Core.Track;
using TrackTycoon.Gameplay.Building;
using TrackTycoon.Gameplay.Business;
using TrackTycoon.Gameplay.Day;
using TrackTycoon.Gameplay.Session;
using UnityEngine;
using UnityEngine.UI;

namespace TrackTycoon.Player
{
    /// <summary>Tells the player what the hands can do right now. Texts move to localization in Step 8.</summary>
    public sealed class BuildHud : MonoBehaviour
    {
        [SerializeField] Text hint;
        [SerializeField] LotSession session;

        Builder builder;
        KartRider rider;

        void LateUpdate()
        {
            LotPlayer player = LotPlayer.Local;
            builder = player != null ? player.Builder : null;
            rider = player != null ? player.Rider : null;
            string text = player != null ? Describe() : DescribeEnd(session.End);
            if (hint.text != text)
            {
                hint.text = text;
            }
        }

        static string DescribeEnd(SessionEnd end)
        {
            switch (end)
            {
                case SessionEnd.None: return string.Empty;
                case SessionEnd.NotOpened: return "Oda açılamadı";
                case SessionEnd.NotFound: return "Odaya ulaşılamadı";
                case SessionEnd.Full: return "Oda dolu";
                case SessionEnd.OtherVersion: return "Odadaki oyun sürümü farklı";
                default: return "Oda kapandı";
            }
        }

        string Describe()
        {
            if (builder.Link != null && builder.Link.RecentRefusal != BuildRefusal.None)
            {
                return Explain(builder.Link.RecentRefusal);
            }

            if (rider.IsRiding)
            {
                return $"{Mathf.Abs(rider.Kart.Speed) * 3.6f:0} km/sa\nW / S: gaz, fren   |   A / D: direksiyon   |   E: in";
            }

            switch (builder.LookedAtUsable)
            {
                case KartSwitch lever: return DescribeSwitch(lever.Day);
                case OrderButton order: return DescribeOrder(order);
                case RideableKart kart: return DescribeKart(kart);
                case TicketBooth booth: return DescribeBooth(booth.Business);
                case ParkedKart kart: return DescribeParkedKart(kart);
                case KartOffer offer: return DescribeOffer(offer.Business);
            }

            if (builder.Carried != null)
            {
                string fit = builder.TargetRefusal == BuildRefusal.None
                    ? "Sol tık: tak"
                    : Explain(builder.TargetRefusal);
                string putDown = builder.PutDownRefusal == BuildRefusal.None
                    ? "Sağ tık: yere bırak"
                    : Explain(builder.PutDownRefusal);
                return $"{NameOf(builder.Carried.Type)}\n{fit}   |   R / tekerlek: döndür   |   {putDown}";
            }

            if (builder.LookedAtPiece == null)
            {
                return string.Empty;
            }

            BuildRefusal refusal = builder.Site.CanTake(builder.PlayerNumber, builder.LookedAtPiece);
            string take = builder.Site.IsFitted(builder.LookedAtPiece) ? "Sol tık: sök" : "Sol tık: al";
            return $"{NameOf(builder.LookedAtPiece.Type)}\n{(refusal == BuildRefusal.None ? take : Explain(refusal))}";
        }

        string DescribeSwitch(DayManager day)
        {
            switch (day.Phase)
            {
                case DayPhase.Open: return "Şalter\nSol tık: kapıyı kapat, son seans bitsin";
                case DayPhase.Closing: return "Şalter\nSon seans bitiyor";
            }

            BuildRefusal refusal = day.CanOpen();
            switch (refusal)
            {
                case BuildRefusal.None: return $"Şalter\nSol tık: {day.Day}. günü aç";
                case BuildRefusal.TrackNotClosed: return "Şalter\nPist hazır değil: " + string.Join(", ", Missing(day.Site.Validate()));
                case BuildRefusal.HandsFull when builder.Carried == null: return "Şalter\nBiri hâlâ parça taşıyor";
                default: return "Şalter\n" + Explain(refusal);
            }
        }

        static string DescribeOrder(OrderButton order)
        {
            BuildRefusal refusal = order.Day.CanOrder();
            string action = refusal == BuildRefusal.None ? "Sol tık: sipariş et, sonraki akşam gelir" : Explain(refusal);
            return $"{NameOf(order.Type)}: {order.Day.Business.Tuning.PiecePrice}\n{action}   |   Kamyonda {order.Day.OrderedCount}/{order.Day.TruckCapacity}";
        }

        string DescribeKart(RideableKart kart)
        {
            BuildRefusal refusal = kart.CanEnter(builder.PlayerNumber);
            return "Kart\n" + (refusal == BuildRefusal.None ? "Sol tık: bin" : Explain(refusal));
        }

        static string DescribeBooth(LotBusiness business)
        {
            return $"Bilet gişesi\n{(business.CanSellTicket() == BuildRefusal.None ? $"Sol tık: bilet kes, {business.Tuning.TicketPrice}" : "Sırada kimse yok")}";
        }

        static string DescribeParkedKart(ParkedKart kart)
        {
            switch (kart.Business.CanHandOut(kart.Number))
            {
                case BuildRefusal.None: return "Kiralık kart\nSol tık: sıradaki müşteriye ver";
                case BuildRefusal.KartInUse: return "Kiralık kart\nMüşteri bindi, seans başlıyor";
                default: return "Kiralık kart\nBileti olan müşteri yok";
            }
        }

        static string DescribeOffer(LotBusiness business)
        {
            BuildRefusal refusal = business.CanBuyKart();
            string action = refusal == BuildRefusal.None ? "Sol tık: satın al, sonraki akşam gelir" : Explain(refusal);
            string coming = business.KartsOrdered > 0 ? $", {business.KartsOrdered} yolda" : string.Empty;
            return $"Yeni kart: {business.Tuning.KartPrice}\n{action}   |   {business.Karts}/{business.Tuning.MaxKarts} kart{coming}";
        }

        static IEnumerable<string> Missing(TrackReport report)
        {
            return report.Issues.GroupBy(issue => issue.Kind).Select(group =>
            {
                switch (group.Key)
                {
                    case TrackIssueKind.NoPieces: return "hiç parça yok";
                    case TrackIssueKind.OpenEnd: return $"{group.Count()} açık uç";
                    case TrackIssueKind.SeparatePiece: return $"{group.Count()} parça piste bağlı değil";
                    case TrackIssueKind.MissingStartLine: return "başlangıç çizgisi yok";
                    case TrackIssueKind.ExtraStartLine: return "birden fazla başlangıç çizgisi var";
                    default: return "üst üste parça var";
                }
            });
        }

        static string Explain(BuildRefusal refusal)
        {
            switch (refusal)
            {
                case BuildRefusal.TrackLocked: return "Gündüz pist değişmez";
                case BuildRefusal.OutsideLot: return "Arsanın dışı";
                case BuildRefusal.Overlap: return "Burada başka parça var";
                case BuildRefusal.LoosePieceInTheWay: return "Önce yerdeki paketi kaldır";
                case BuildRefusal.PieceInUse: return "Bunu başkası taşıyor";
                case BuildRefusal.OnTheRoad: return "Yola bırakılmaz";
                case BuildRefusal.NoRoom: return "Bırakacak yer yok";
                case BuildRefusal.DayIsOpen: return "Yalnız akşam";
                case BuildRefusal.KartInUse: return "Kartta biri var";
                case BuildRefusal.HandsFull: return "Önce elindekini bırak";
                case BuildRefusal.TruckFull: return "Kamyon dolu";
                case BuildRefusal.NotEnoughMoney: return "Para yetmiyor";
                case BuildRefusal.EnoughKarts: return "Daha fazla kart sığmaz";
                case BuildRefusal.TooFar: return "Çok uzak";
                case BuildRefusal.Outdated: return "Az önce değişti";
                default: return "Olmaz";
            }
        }

        static string NameOf(TrackPieceType type)
        {
            switch (type)
            {
                case TrackPieceType.Straight: return "Düzlük";
                case TrackPieceType.LongStraight: return "Uzun düzlük";
                case TrackPieceType.CornerLeft: return "Sol viraj";
                case TrackPieceType.CornerRight: return "Sağ viraj";
                case TrackPieceType.WideCorner: return "Geniş viraj";
                default: return "Başlangıç çizgisi";
            }
        }
    }
}
