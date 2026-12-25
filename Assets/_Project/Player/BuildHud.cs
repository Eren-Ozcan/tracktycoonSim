using TrackTycoon.Core.Building;
using TrackTycoon.Core.Day;
using TrackTycoon.Core.Workshop;
using TrackTycoon.Gameplay.Building;
using TrackTycoon.Gameplay.Business;
using TrackTycoon.Gameplay.Day;
using TrackTycoon.Gameplay.Session;
using TrackTycoon.Gameplay.Texts;
using TrackTycoon.Gameplay.Workshop;
using TrackTycoon.Player.Settings;
using UnityEngine;
using UnityEngine.UI;

namespace TrackTycoon.Player
{
    /// <summary>Tells the player what the hands can do right now.</summary>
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
            string text = player != null ? Describe() : session.End != SessionEnd.None ? GameText.Of(session.End) : string.Empty;
            if (hint.text != text)
            {
                hint.text = text;
            }
        }

        const string Gap = "   |   ";

        /// <summary>What a click does, or why it does nothing.</summary>
        static string Click(BuildRefusal refusal, string key, params object[] values)
        {
            return refusal == BuildRefusal.None ? On(Keys.Use, key, values) : GameText.Of(refusal);
        }

        /// <summary>The key, and what it does.</summary>
        static string On(KeyUse use, string key, params object[] values) => $"{Keys.NameOf(use)}: {GameText.Of(key, values)}";

        static string Two(string title, params string[] parts) => $"{title}\n{string.Join(Gap, parts)}";

        string Describe()
        {
            if (builder.Link != null && builder.Link.RecentRefusal != BuildRefusal.None)
            {
                return GameText.Of(builder.Link.RecentRefusal);
            }

            if (rider.IsRiding)
            {
                return Two(
                    GameText.Of("hud.speed", Mathf.RoundToInt(Mathf.Abs(rider.Kart.Speed) * 3.6f)),
                    $"{Keys.NameOf(Keys.Gas)} / {Keys.NameOf(Keys.Brake)}: {GameText.Of("hud.pedals")}",
                    $"{Keys.NameOf(Keys.SteerLeft)} / {Keys.NameOf(Keys.SteerRight)}: {GameText.Of("hud.steer")}",
                    On(Keys.GetOut, "hud.get-out"));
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
                return Two(
                    GameText.Of(builder.Carried.Type),
                    Click(builder.TargetRefusal, "hud.fit"),
                    GameText.Of("hud.rotate", Keys.NameOf(Keys.Rotate)),
                    builder.PutDownRefusal == BuildRefusal.None ? On(Keys.PutDown, "hud.put-down") : GameText.Of(builder.PutDownRefusal));
            }

            if (builder.CarriesBarrier)
            {
                return Two(GameText.Of("thing.barrier"), Click(builder.TargetRefusal, "hud.fit-barrier"), GameText.Of("hud.back-to-stack"));
            }

            if (builder.HeldTool.HasValue || builder.LookedAtBrokenKart != ToolRecord.NoKart)
            {
                return DescribeWork();
            }

            if (builder.LookedAtBarrier != null)
            {
                return Two(GameText.Of("thing.barrier"), Click(builder.Site.CanTakeOff(builder.PlayerNumber, builder.LookedAtBarrier), "hud.take-off"));
            }

            if (builder.LookedAtPiece == null)
            {
                return string.Empty;
            }

            return Two(
                GameText.Of(builder.LookedAtPiece.Type),
                Click(builder.Site.CanTake(builder.PlayerNumber, builder.LookedAtPiece), builder.Site.IsFitted(builder.LookedAtPiece) ? "hud.take-out" : "hud.take"));
        }

        string DescribeSwitch(DayManager day)
        {
            string title = GameText.Of("thing.switch");
            switch (day.Phase)
            {
                case DayPhase.Open: return Two(title, On(Keys.Use, "hud.close-day"));
                case DayPhase.Closing: return Two(title, GameText.Of("hud.closing"));
            }

            BuildRefusal refusal = day.CanOpen();
            switch (refusal)
            {
                case BuildRefusal.TrackNotClosed: return Two(title, GameText.Of("hud.road-not-ready", RoadText.Missing(day.Site.Validate())));
                case BuildRefusal.HandsFull when builder.Carried == null && !builder.CarriesBarrier: return Two(title, GameText.Of("hud.someone-carries"));
                default: return Two(title, Click(refusal, "hud.open-day", day.Day));
            }
        }

        static string DescribeOrder(OrderButton order)
        {
            DayManager day = order.Day;
            return Two(
                $"{GameText.Of(order.Type)}: {day.Business.Tuning.PiecePrice}",
                Click(day.CanOrder(), "hud.order"),
                GameText.Of("hud.truck-load", day.OrderedCount, day.TruckCapacity));
        }

        string DescribeKart(RideableKart kart) => Two(GameText.Of("thing.kart"), Click(kart.CanEnter(builder.PlayerNumber), "hud.get-in"));

        static string DescribeBooth(LotBusiness business) => Two(GameText.Of("thing.booth"), Click(business.CanSellTicket(), "hud.sell-ticket", business.Tuning.TicketPrice));

        string DescribeParkedKart(ParkedKart kart)
        {
            string title = NameOf(kart.Number, builder.Workshop[kart.Number]);
            if (kart.IsForWorkOf(builder.PlayerNumber))
            {
                bool isFuel = builder.HeldTool == ToolKind.FuelCan;
                return Two(title, builder.Workshop.CanWork(builder.PlayerNumber, kart.Number) == BuildRefusal.AlreadyWorking
                    ? GameText.Of(isFuel ? "hud.filling" : "hud.repairing")
                    : On(Keys.Use, isFuel ? "hud.fill" : "hud.repair"));
            }

            BuildRefusal refusal = kart.Business.CanHandOut(kart.Number);
            switch (refusal)
            {
                case BuildRefusal.KartInUse: return Two(title, GameText.Of("hud.kart-taken"));
                case BuildRefusal.NobodyWaits: return Two(title, GameText.Of("hud.no-ticket"));
                default: return Two(title, Click(refusal, "hud.hand-out"));
            }
        }

        /// <summary>Hands with a tool, or a broken kart in front of empty ones.</summary>
        string DescribeWork()
        {
            LotWorkshop workshop = builder.Workshop;
            int towed = workshop.TowedBy(builder.PlayerNumber);
            if (towed != ToolRecord.NoKart)
            {
                return Two(GameText.Of("hud.on-rope", towed + 1), GameText.Of("hud.tow-home"), On(Keys.PutDown, "hud.let-go"));
            }

            int broken = builder.LookedAtBrokenKart;
            if (broken != ToolRecord.NoKart)
            {
                return Two(NameOf(broken, workshop[broken]), builder.HeldTool == ToolKind.TowRope ? On(Keys.Use, "hud.tie") : GameText.Of("hud.needs-rope"));
            }

            ToolKind tool = builder.HeldTool.Value;
            return Two(GameText.Of(tool), On(Keys.Use, tool == ToolKind.TowRope ? "hud.use-rope" : "hud.use-tool"), GameText.Of("hud.back-to-hook"));
        }

        string DescribeHook(ToolHook hook)
        {
            string title = GameText.Of(hook.Kind);
            if (builder.HeldTool == hook.Kind)
            {
                bool isTowing = hook.Workshop.TowedBy(builder.PlayerNumber) != ToolRecord.NoKart;
                return Two(title, Click(isTowing ? BuildRefusal.KartOnRope : BuildRefusal.None, "hud.hang-back"));
            }

            return Two(title, Click(hook.Workshop.CanTake(builder.PlayerNumber, hook.Kind), "hud.take"));
        }

        string DescribePlace(ParkingPlace place)
        {
            string title = GameText.Of("thing.parking", place.Number + 1);
            BuildRefusal refusal = place.Workshop.CanPark(builder.PlayerNumber, place.Number);
            return refusal == BuildRefusal.None || refusal == BuildRefusal.NotItsPlace ? Two(title, Click(refusal, "hud.park")) : title;
        }

        string DescribeStack(BuildSite site)
        {
            string title = GameText.Of("thing.stack");
            return site.CarriesBarrier(builder.PlayerNumber)
                ? Two(title, On(Keys.Use, "hud.put-back"))
                : Two(title, Click(site.CanTakeFromStack(builder.PlayerNumber), "hud.take-barrier"));
        }

        static string DescribeBarrierOrder(DayManager day)
        {
            return Two(
                $"{GameText.Of("thing.barrier")}: {day.Workshop.Tuning.BarrierPrice}   ({GameText.Of("order.barrier-note")})",
                Click(day.CanOrderBarrier(), "hud.order"),
                GameText.Of("hud.truck-load", day.OrderedCount, day.TruckCapacity));
        }

        static string NameOf(int number, KartRecord kart)
        {
            return GameText.Of("hud.kart-state", number + 1, Mathf.RoundToInt(kart.Fuel * 100f), Mathf.RoundToInt(kart.Damage * 100f));
        }

        static string DescribeOffer(LotBusiness business)
        {
            string count = GameText.Of("hud.karts", business.Karts, business.Tuning.MaxKarts);
            return Two(
                $"{GameText.Of("thing.new-kart")}: {business.Tuning.KartPrice}",
                Click(business.CanBuyKart(), "hud.buy-kart"),
                business.KartsOrdered > 0 ? $"{count}, {GameText.Of("hud.on-the-way", business.KartsOrdered)}" : count);
        }
    }
}
