using System;
using System.Collections.Generic;
using System.Linq;
using TrackTycoon.Core.Building;
using TrackTycoon.Core.Day;
using TrackTycoon.Core.Track;
using TrackTycoon.Gameplay.Day;
using TrackTycoon.Gameplay.Session;
using TrackTycoon.Gameplay.Texts;
using UnityEngine.UIElements;

namespace TrackTycoon.Player.Screens
{
    /// <summary>
    /// Buys what the board on the lot sells, from wherever the player stands. It only buys: the truck brings the things
    /// the next evening, and hands carry them.
    /// </summary>
    sealed class OrderPage : Page
    {
        sealed class Offer
        {
            public Goods Goods;
            public TrackPieceType Type;
            public Label Note;
            public Button Buy;
        }

        readonly LotSession lot;
        readonly List<Offer> offers = new List<Offer>();
        Label money;
        Label answer;

        public OrderPage(LotSession lot)
        {
            this.lot = lot;
        }

        DayManager Day => lot.Day;

        public override void Build(VisualElement panel)
        {
            offers.Clear();
            panel.Add("title", GameText.Of("order.title"));
            money = panel.Add("text", string.Empty);
            VisualElement list = panel.AddScroll();
            foreach (TrackPieceType type in (TrackPieceType[])Enum.GetValues(typeof(TrackPieceType)))
            {
                AddOffer(list, Goods.Piece, type, GameText.Of(type), Day.Business.Tuning.PiecePrice);
            }

            AddOffer(list, Goods.Barrier, default, GameText.Of("thing.barrier"), Day.Workshop.Tuning.BarrierPrice);
            AddOffer(list, Goods.Kart, default, GameText.Of("thing.new-kart"), Day.Business.Tuning.KartPrice);
            answer = panel.Add("small", string.Empty);
            panel.AddButton("back", GameText.Of("ui.back"), () => Host.Close(this));
            Tick();
        }

        void AddOffer(VisualElement list, Goods goods, TrackPieceType type, string title, int price)
        {
            VisualElement row = list.AddRow();
            row.Add("row-title", title);
            row.Add("price", price.ToString());
            var offer = new Offer { Goods = goods, Type = type, Note = row.Add("note", string.Empty) };
            offer.Buy = row.AddButton(goods == Goods.Piece ? "buy-" + type : "buy-" + goods, GameText.Of("order.buy"), () => Buy(offer));
            offer.Buy.AddToClassList("buy");
            offers.Add(offer);
        }

        void Buy(Offer offer)
        {
            // What cannot be bought keeps its button, so the focus never jumps away.
            if (lot.Link != null && Day.CanOrder(offer.Goods) == BuildRefusal.None)
            {
                lot.Link.Order(offer.Goods, offer.Type);
            }
        }

        int CountOf(Offer offer)
        {
            switch (offer.Goods)
            {
                case Goods.Piece: return Day.Ordered.Count(type => type == offer.Type);
                case Goods.Barrier: return Day.BarriersOrdered;
                default: return Day.Business.KartsOrdered;
            }
        }

        public override void Tick()
        {
            Write(money, GameText.Of("order.money", Day.Business.Money - Day.Business.HeldMoney, Day.OrderedCount, Day.TruckCapacity));
            foreach (Offer offer in offers)
            {
                BuildRefusal refusal = Day.CanOrder(offer.Goods);
                int count = CountOf(offer);
                string ordered = count > 0 ? GameText.Of("order.count", count) : string.Empty;
                Write(offer.Note, refusal == BuildRefusal.None ? ordered : count > 0 ? $"{ordered}. {GameText.Of(refusal)}" : GameText.Of(refusal));
                offer.Buy.EnableInClassList("quiet", refusal != BuildRefusal.None);
            }

            BuildRefusal said = lot.Link != null ? lot.Link.RecentRefusal : BuildRefusal.None;
            Write(answer, said != BuildRefusal.None ? GameText.Of(said) : GameText.Of("order.when"));
        }

        static void Write(Label label, string text)
        {
            if (label.text != text)
            {
                label.text = text;
            }
        }
    }
}
