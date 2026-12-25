using System.Collections.Generic;
using System.Linq;
using TrackTycoon.Core.Building;
using TrackTycoon.Core.Business;
using TrackTycoon.Core.Track;
using TrackTycoon.Core.Workshop;
using TrackTycoon.Gameplay.Building;
using TrackTycoon.Gameplay.Business;
using TrackTycoon.Gameplay.Day;
using TrackTycoon.Gameplay.Karts;
using Unity.Netcode;
using UnityEngine;

namespace TrackTycoon.Gameplay.Session
{
    /// <summary>
    /// Makes the lot of everyone who joined look like the host's. The host writes down what has changed; the
    /// others hand it to the same classes that rule on the host, which take it over without asking any rule.
    /// </summary>
    [DisallowMultipleComponent]
    // Before anything on the lot looks at its own state in this frame.
    [DefaultExecutionOrder(-30)]
    public sealed class LotMirror : NetworkBehaviour
    {
        /// <summary>How long somebody who left is still told of, so that their verdict reaches everyone.</summary>
        const float FarewellSeconds = 3f;

        struct Farewell
        {
            public CustomerRecord Record;
            public float Until;
        }

        readonly NetworkVariable<LotFacts> facts = new NetworkVariable<LotFacts>();
        NetworkList<PieceState> pieces;
        NetworkList<ForceNetworkSerializeByMemcpy<CustomerRecord>> customers;
        NetworkList<ForceNetworkSerializeByMemcpy<BarrierRecord>> barriers;
        NetworkList<ForceNetworkSerializeByMemcpy<KartRecord>> karts;
        NetworkList<ForceNetworkSerializeByMemcpy<ToolRecord>> tools;
        NetworkList<int> orders;
        NetworkList<int> lastDay;

        readonly List<Farewell> farewells = new List<Farewell>();
        readonly List<Mover> movers = new List<Mover>();
        LotSession lot;
        DaySummary publishedDay;
        bool isStale;
        bool isFirst = true;

        /// <summary>True on the computer of a player who joined, once the lot looks like the host's.</summary>
        public bool HasCaughtUp => !isFirst;

        LotBusiness Business => lot.Day.Business;

        void Awake()
        {
            pieces = new NetworkList<PieceState>();
            customers = new NetworkList<ForceNetworkSerializeByMemcpy<CustomerRecord>>();
            barriers = new NetworkList<ForceNetworkSerializeByMemcpy<BarrierRecord>>();
            karts = new NetworkList<ForceNetworkSerializeByMemcpy<KartRecord>>();
            tools = new NetworkList<ForceNetworkSerializeByMemcpy<ToolRecord>>();
            orders = new NetworkList<int>();
            lastDay = new NetworkList<int>();
        }

        public override void OnNetworkSpawn()
        {
            lot = LotSession.Of(NetworkManager);
            if (lot == null)
            {
                return;
            }

            if (IsServer)
            {
                Business.CustomerLeft += SayGoodbye;
                Publish();
                return;
            }

            facts.OnValueChanged += (before, now) => isStale = true;
            pieces.OnListChanged += change => isStale = true;
            customers.OnListChanged += change => isStale = true;
            barriers.OnListChanged += change => isStale = true;
            karts.OnListChanged += change => isStale = true;
            tools.OnListChanged += change => isStale = true;
            orders.OnListChanged += change => isStale = true;
            lastDay.OnListChanged += change => isStale = true;
            // A carried piece may be told of before the hands that carry it.
            lot.PlayerEntered += NoticePlayer;
            isStale = true;
        }

        public override void OnNetworkDespawn()
        {
            if (lot != null)
            {
                Business.CustomerLeft -= SayGoodbye;
                lot.PlayerEntered -= NoticePlayer;
            }
        }

        void NoticePlayer(PlayerBody body) => isStale = true;

        void SayGoodbye(Customer customer) => farewells.Add(new Farewell { Record = CustomerRecord.Of(customer), Until = Time.time + FarewellSeconds });

        void Update()
        {
            if (!IsSpawned || IsServer || lot == null || !isStale)
            {
                return;
            }

            isStale = false;
            LotFacts now = facts.Value;
            lot.Site.Mirror(ToList(pieces), ToValues(barriers), now.IsLocked);
            lot.Day.Workshop.Mirror(ToValues(karts), ToValues(tools));
            Business.Mirror(now.Money, now.Held, now.Karts, now.KartsOrdered, ToList(lastDay), ToValues(customers), isFirst);
            lot.PlayerKart.Mirror(now.Rider);
            lot.Day.Truck.Mirror(now.TruckIsOut);
            lot.Day.Mirror(now.Day, now.Phase, now.SecondsLeft, ToList(orders).Select(order => (TrackPieceType)order), now.BarriersOrdered, now.HasOpened, isFirst);
            isFirst = false;
        }

        // After everything on the lot has done its work for this frame.
        void LateUpdate()
        {
            if (IsSpawned && IsServer && lot != null)
            {
                Publish();
                SendMovers();
            }
        }

        void Publish()
        {
            DayManager day = lot.Day;
            facts.Value = new LotFacts
            {
                Day = day.Day,
                Phase = day.Phase,
                SecondsLeft = Mathf.CeilToInt(day.SecondsLeft),
                IsLocked = lot.Site.IsLocked,
                Money = Business.Money,
                Held = Business.HeldMoney,
                Karts = Business.Karts,
                KartsOrdered = Business.KartsOrdered,
                BarriersOrdered = day.BarriersOrdered,
                Rider = lot.PlayerKart.Rider,
                TruckIsOut = day.Truck.IsBusy,
                HasOpened = day.HasOpened,
            };
            farewells.RemoveAll(farewell => farewell.Until < Time.time);
            Write(pieces, lot.Site.Describe());
            WriteValues(barriers, lot.Site.Barriers);
            WriteValues(karts, day.Workshop.DescribeKarts());
            WriteValues(tools, day.Workshop.DescribeTools());
            WriteValues(customers, Business.Customers.Select(CustomerRecord.Of).Concat(farewells.Select(farewell => farewell.Record)));
            Write(orders, day.Ordered.Select(type => (int)type));
            if (publishedDay != Business.LastDay)
            {
                publishedDay = Business.LastDay;
                Write(lastDay, publishedDay.ToNumbers());
            }
        }

        static void WriteValues<T>(NetworkList<ForceNetworkSerializeByMemcpy<T>> list, IEnumerable<T> wanted) where T : unmanaged, System.IEquatable<T>
        {
            Write(list, wanted.Select(value => new ForceNetworkSerializeByMemcpy<T>(value)));
        }

        static List<T> ToValues<T>(NetworkList<ForceNetworkSerializeByMemcpy<T>> list) where T : unmanaged, System.IEquatable<T>
        {
            return ToList(list).ConvertAll(value => value.Value);
        }

        /// <summary>Touches only what is different, because only that is sent.</summary>
        static void Write<T>(NetworkList<T> list, IEnumerable<T> wanted) where T : unmanaged, System.IEquatable<T>
        {
            int count = 0;
            foreach (T value in wanted)
            {
                if (count == list.Count)
                {
                    list.Add(value);
                }
                else if (!list[count].Equals(value))
                {
                    list[count] = value;
                }

                count++;
            }

            while (list.Count > count)
            {
                list.RemoveAt(list.Count - 1);
            }
        }

        static List<T> ToList<T>(NetworkList<T> list) where T : unmanaged, System.IEquatable<T>
        {
            var copy = new List<T>(list.Count);
            for (int i = 0; i < list.Count; i++)
            {
                copy.Add(list[i]);
            }

            return copy;
        }

        /// <summary>Everything that drives has a mover, and the evening kart's belongs to whoever sits in it.</summary>
        void SendMovers()
        {
            if (movers.Count == 0)
            {
                movers.Add(Send(MoverKind.Truck, lot.Day.Truck.transform));
                movers.Add(Send(MoverKind.PlayerKart, lot.PlayerKart.transform));
            }

            foreach (Mover mover in movers.Where(mover => !mover.HasThing).ToList())
            {
                movers.Remove(mover);
                mover.NetworkObject.Despawn();
            }

            foreach ((Kart kart, int number) in lot.Day.Fleet.OnTheLot)
            {
                if (!movers.Any(mover => mover.Kart == kart))
                {
                    movers.Add(Send(MoverKind.RaceKart, kart.transform, number));
                }
            }

            Mover evening = movers.Find(mover => mover.Kind == MoverKind.PlayerKart);
            PlayerBody rider = lot.PlayerWithNumber(lot.PlayerKart.Rider);
            ulong driver = rider != null ? rider.OwnerClientId : NetworkManager.ServerClientId;
            if (evening.OwnerClientId != driver)
            {
                // The one who steers works out where the kart is, so it obeys them without delay.
                evening.NetworkObject.ChangeOwnership(driver);
            }
        }

        Mover Send(MoverKind kind, Transform thing, int number = 0)
        {
            Mover mover = Instantiate(lot.Settings.MoverPrefab);
            mover.StandFor(kind, thing, number);
            mover.NetworkObject.Spawn(destroyWithScene: true);
            return mover;
        }
    }
}
