using System.Collections.Generic;
using System.Linq;
using TrackTycoon.Core.Building;
using TrackTycoon.Core.Day;
using TrackTycoon.Core.Track;
using TrackTycoon.Core.Workshop;
using TrackTycoon.Gameplay.Building;
using TrackTycoon.Gameplay.Business;
using TrackTycoon.Gameplay.Day;
using TrackTycoon.Gameplay.Session;
using TrackTycoon.Gameplay.Workshop;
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
                case BarrierOrder order: return DescribeBarrierOrder(order.Day);
                case BarrierStack stack: return DescribeStack(stack.Site);
                case ToolHook hook: return DescribeHook(hook);
                case ParkingPlace place: return DescribePlace(place);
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

            if (builder.CarriesBarrier)
            {
                return "Bariyer\n" + (builder.TargetRefusal == BuildRefusal.None ? "Sol tık: viraja tak" : Explain(builder.TargetRefusal))
                    + "   |   Bırakmak için yığınına götür";
            }

            if (builder.HeldTool.HasValue || builder.LookedAtBrokenKart != ToolRecord.NoKart)
            {
                return DescribeWork();
            }

            if (builder.LookedAtBarrier != null)
            {
                BuildRefusal off = builder.Site.CanTakeOff(builder.PlayerNumber, builder.LookedAtBarrier);
                return "Bariyer\n" + (off == BuildRefusal.None ? "Sol tık: sök" : Explain(off));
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
                case BuildRefusal.HandsFull when builder.Carried == null && !builder.CarriesBarrier: return "Şalter\nBiri hâlâ parça taşıyor";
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

        string DescribeParkedKart(ParkedKart kart)
        {
            string title = NameOf(kart.Number, builder.Workshop[kart.Number]) + "\n";
            if (kart.IsForWorkOf(builder.PlayerNumber))
            {
                bool isFuel = builder.HeldTool == ToolKind.FuelCan;
                return title + (builder.Workshop.CanWork(builder.PlayerNumber, kart.Number) == BuildRefusal.AlreadyWorking
                    ? isFuel ? "Dolduruluyor, yanında kal" : "Tamir ediliyor, yanında kal"
                    : isFuel ? "Sol tık: yakıt doldur" : "Sol tık: tamir et");
            }

            BuildRefusal refusal = kart.Business.CanHandOut(kart.Number);
            switch (refusal)
            {
                case BuildRefusal.None: return title + "Sol tık: sıradaki müşteriye ver";
                case BuildRefusal.KartInUse: return title + "Müşteri bindi, seans başlıyor";
                case BuildRefusal.NobodyWaits: return title + "Bileti olan müşteri yok";
                default: return title + Explain(refusal);
            }
        }

        /// <summary>Hands with a tool, or a broken kart in front of empty ones.</summary>
        string DescribeWork()
        {
            LotWorkshop workshop = builder.Workshop;
            int towed = workshop.TowedBy(builder.PlayerNumber);
            if (towed != ToolRecord.NoKart)
            {
                return $"Kart {towed + 1} halatta\nGarajdaki kendi yerine götür   |   Sağ tık: burada bırak";
            }

            int broken = builder.LookedAtBrokenKart;
            if (broken != ToolRecord.NoKart)
            {
                return NameOf(broken, workshop[broken]) + "\n"
                    + (builder.HeldTool == ToolKind.TowRope ? "Sol tık: halata bağla" : "Garaja çekmek için halat gerekir");
            }

            switch (builder.HeldTool.Value)
            {
                case ToolKind.FuelCan: return "Yakıt bidonu\nGarajdaki bir karta sol tıkla   |   Bırakmak için panoya as";
                case ToolKind.Toolbox: return "Takım çantası\nGarajdaki bir karta sol tıkla   |   Bırakmak için panoya as";
                default: return "Halat\nPistte kalan karta sol tıkla   |   Bırakmak için panoya as";
            }
        }

        string DescribeHook(ToolHook hook)
        {
            if (builder.HeldTool == hook.Kind)
            {
                bool isTowing = hook.Workshop.TowedBy(builder.PlayerNumber) != ToolRecord.NoKart;
                return NameOf(hook.Kind) + "\n" + (isTowing ? Explain(BuildRefusal.KartOnRope) : "Sol tık: yerine as");
            }

            BuildRefusal refusal = hook.Workshop.CanTake(builder.PlayerNumber, hook.Kind);
            return NameOf(hook.Kind) + "\n" + (refusal == BuildRefusal.None ? "Sol tık: al" : Explain(refusal));
        }

        string DescribePlace(ParkingPlace place)
        {
            BuildRefusal refusal = place.Workshop.CanPark(builder.PlayerNumber, place.Number);
            switch (refusal)
            {
                case BuildRefusal.None: return $"Kart {place.Number + 1} yeri\nSol tık: buraya park et";
                case BuildRefusal.NotItsPlace: return $"Kart {place.Number + 1} yeri\n{Explain(refusal)}";
                default: return $"Kart {place.Number + 1} yeri";
            }
        }

        string DescribeStack(BuildSite site)
        {
            if (site.CarriesBarrier(builder.PlayerNumber))
            {
                return "Bariyer yığını\nSol tık: geri bırak";
            }

            BuildRefusal refusal = site.CanTakeFromStack(builder.PlayerNumber);
            return "Bariyer yığını\n" + (refusal == BuildRefusal.None ? "Sol tık: bariyer al" : Explain(refusal));
        }

        static string DescribeBarrierOrder(DayManager day)
        {
            BuildRefusal refusal = day.CanOrderBarrier();
            string action = refusal == BuildRefusal.None ? "Sol tık: sipariş et, sonraki akşam gelir" : Explain(refusal);
            return $"Bariyer: {day.Workshop.Tuning.BarrierPrice}   (virajda kaza hasarını azaltır)\n{action}   |   Kamyonda {day.OrderedCount}/{day.TruckCapacity}";
        }

        static string NameOf(ToolKind tool)
        {
            switch (tool)
            {
                case ToolKind.FuelCan: return "Yakıt bidonu";
                case ToolKind.Toolbox: return "Takım çantası";
                default: return "Halat";
            }
        }

        static string NameOf(int number, KartRecord kart) => $"Kart {number + 1}   (yakıt %{kart.Fuel * 100f:0}, hasar %{kart.Damage * 100f:0})";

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
                case BuildRefusal.BarrierOnIt: return "Önce bariyerini sök";
                case BuildRefusal.NoCornerHere: return "Bariyer yalnız viraja takılır";
                case BuildRefusal.HasBarrier: return "Bu virajda bariyer var";
                case BuildRefusal.StackEmpty: return "Yığında bariyer yok, panodan sipariş et";
                case BuildRefusal.KartOnIt: return "Önce üstündeki kartı çek";
                case BuildRefusal.KartBroken: return "Bozuk, önce tamir et";
                case BuildRefusal.TankEmpty: return "Deposu boş, önce yakıt doldur";
                case BuildRefusal.KartNotHere: return "Kart garajda değil";
                case BuildRefusal.ToolInUse: return "Bunu başkası kullanıyor";
                case BuildRefusal.WrongTool: return "Bunun için başka alet gerekir";
                case BuildRefusal.NothingToDo: return "Yapacak iş yok";
                case BuildRefusal.AlreadyWorking: return "Zaten yapılıyor";
                case BuildRefusal.KartOnRope: return "Önce halattaki kartı bırak";
                case BuildRefusal.NotItsPlace: return "Burası başka kartın yeri";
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
