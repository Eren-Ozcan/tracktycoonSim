using System.Collections.Generic;
using System.Linq;
using TrackTycoon.Core.Building;
using TrackTycoon.Core.Day;
using TrackTycoon.Core.Track;
using TrackTycoon.Gameplay.Building;
using TrackTycoon.Gameplay.Day;
using UnityEngine;
using UnityEngine.UI;

namespace TrackTycoon.Player
{
    /// <summary>Tells the player what the hands can do right now. Texts move to localization in Step 8.</summary>
    public sealed class BuildHud : MonoBehaviour
    {
        [SerializeField] Builder builder;
        [SerializeField] KartRider rider;
        [SerializeField] Text hint;

        void LateUpdate()
        {
            string text = Describe();
            if (hint.text != text)
            {
                hint.text = text;
            }
        }

        string Describe()
        {
            if (rider.IsRiding)
            {
                return $"{Mathf.Abs(rider.Kart.Speed) * 3.6f:0} km/sa\nW / S: gaz, fren   |   A / D: direksiyon   |   E: in";
            }

            switch (builder.LookedAtUsable)
            {
                case KartSwitch lever: return DescribeSwitch(lever.Day);
                case OrderButton order: return DescribeOrder(order);
                case RideableKart kart: return DescribeKart(kart);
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

        static string DescribeSwitch(DayManager day)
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
                default: return "Şalter\n" + Explain(refusal);
            }
        }

        static string DescribeOrder(OrderButton order)
        {
            bool full = order.Day.OrderedCount >= order.Day.TruckCapacity;
            string action = full ? Explain(BuildRefusal.TruckFull) : "Sol tık: sipariş et, sonraki akşam gelir";
            return $"{NameOf(order.Type)}\n{action}   |   Kamyonda {order.Day.OrderedCount}/{order.Day.TruckCapacity}";
        }

        string DescribeKart(RideableKart kart)
        {
            BuildRefusal refusal = kart.CanEnter(builder.PlayerNumber);
            return "Kart\n" + (refusal == BuildRefusal.None ? "Sol tık: bin" : Explain(refusal));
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
