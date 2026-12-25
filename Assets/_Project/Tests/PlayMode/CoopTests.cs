#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using NUnit.Framework;
using TrackTycoon.Core.Building;
using TrackTycoon.Core.Day;
using TrackTycoon.Core.Session;
using TrackTycoon.Core.Track;
using TrackTycoon.Core.Workshop;
using TrackTycoon.Gameplay.Building;
using TrackTycoon.Gameplay.Business;
using TrackTycoon.Gameplay.Day;
using TrackTycoon.Gameplay.Karts;
using TrackTycoon.Gameplay.Session;
using TrackTycoon.Gameplay.Track;
using TrackTycoon.Gameplay.Workshop;
using TrackTycoon.Player;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace TrackTycoon.Tests
{
    /// <summary>
    /// A room with guests, all inside one process: the messages really go through the network of this computer,
    /// but everybody shares one clock and there is no delay. Two kinds of guests: a bare one that only has a
    /// connection, and one with a lot of its own in a second scene.
    /// </summary>
    public class CoopTests : LotTest
    {
        const string ThisComputer = "127.0.0.1";
        const ushort Port = 47772;
        /// <summary>Real seconds; the network does not follow the speed of the game.</summary>
        const float Patience = 10f;
        const float Moment = 0.4f;

        readonly List<NetworkManager> bareGuests = new List<NetworkManager>();
        LotSession guest;

        [UnitySetUp]
        public IEnumerator OpenTheRoom()
        {
            SessionRequest.Next = SessionRequest.Room(ThisComputer, Port);
            yield return LoadLot();
        }

        [UnityTearDown]
        public IEnumerator SendGuestsHome()
        {
            foreach (NetworkManager manager in bareGuests.Where(manager => manager != null))
            {
                UnityEngine.Object.Destroy(manager.gameObject);
            }

            bareGuests.Clear();
            if (guest != null)
            {
                guest.Close();
            }

            yield return null;
        }

        static IEnumerator Until(Func<bool> done, string what)
        {
            float deadline = Time.realtimeSinceStartup + Patience;
            while (!done() && Time.realtimeSinceStartup < deadline)
            {
                yield return null;
            }

            Assert.That(done(), Is.True, what);
        }

        static IEnumerator WaitAMoment()
        {
            float end = Time.realtimeSinceStartup + Moment;
            while (Time.realtimeSinceStartup < end)
            {
                yield return null;
            }
        }

        NetworkManager Knock(string ticket = null)
        {
            NetworkManager manager = UnityEngine.Object.Instantiate(session.Settings.NetworkPrefab);
            SessionTransport.Prepare(manager, SessionRequest.Join(ThisComputer, Port));
            manager.NetworkConfig.ConnectionApproval = true;
            manager.NetworkConfig.ConnectionData = Encoding.UTF8.GetBytes(ticket ?? session.Ticket());
            bareGuests.Add(manager);
            Assert.That(manager.StartClient(), Is.True);
            return manager;
        }

        IEnumerator ComeIn(int players)
        {
            NetworkManager manager = Knock();
            yield return Until(() => manager.IsConnectedClient && session.PlayerCount == players, $"Guest did not come in as player {players}: {manager.DisconnectReason}");
            Assert.That(manager.GetComponent<UnityTransport>().GetLocalEndpoint().IsLoopback, Is.True, "A guest on this computer is heard on this computer only.");
        }

        PlayerBody BodyAtHost(NetworkManager manager) => session.PlayerOf(manager.LocalClientId);

        static LotLink LinkOf(NetworkManager manager) => manager.SpawnManager.SpawnedObjectsList.Select(thing => thing.GetComponent<LotLink>()).First(link => link != null);

        /// <summary>Only the guest's own computer moves the guest, so the host learns of it through the network.</summary>
        IEnumerator Stand(NetworkManager manager, Vector3 place)
        {
            place.y = 0f;
            manager.LocalClient.PlayerObject.GetComponent<PlayerBody>().StandAt(place, Quaternion.identity);
            yield return Until(() => Vector3.Distance(BodyAtHost(manager).transform.position, place) < 0.05f, "The host does not see the guest move.");
        }

        TrackPiece TopOf(TrackPieceType type) => site.Describe()
            .Select((state, number) => (state, number))
            .Where(piece => piece.state.Type == type && piece.state.Place == PiecePlace.Loose)
            .OrderByDescending(piece => piece.state.Position.y)
            .Select(piece => site.PieceAt(piece.number))
            .First();

        IEnumerator JoinWithALot()
        {
            SessionRequest.Next = SessionRequest.Join(ThisComputer, Port);
            // Physics of its own: both lots lie in the same place and must not push each other.
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath, new LoadSceneParameters(LoadSceneMode.Additive, LocalPhysicsMode.Physics3D));
            guest = SceneManager.GetSceneAt(SceneManager.sceneCount - 1).GetRootGameObjects()
                .Select(root => root.GetComponent<LotSession>())
                .First(found => found != null);
            Assert.That(guest, Is.Not.EqualTo(session));
            var numbers = new List<int>();
            guest.PlayerEntered += body => numbers.Add(body.Number);
            yield return Until(() => guest.Link != null && guest.Link.GetComponent<LotMirror>().HasCaughtUp && guest.PlayerCount == 2, "The guest never saw the lot.");
            // Heard from inside OnNetworkSpawn, so these are the first numbers the guest ever read.
            Assert.That(numbers, Is.EquivalentTo(new[] { 0, 1 }), "The numbers have to be right from the first moment.");
            Assert.That(GuestNetwork.GetComponent<UnityTransport>().GetLocalEndpoint().IsLoopback, Is.True, "A guest on this computer is heard on this computer only.");
        }

        IEnumerator BothLotsAgree(string when)
        {
            float deadline = Time.realtimeSinceStartup + Patience;
            while (LotDigest.Of(guest) != LotDigest.Of(session) && Time.realtimeSinceStartup < deadline)
            {
                yield return null;
            }

            Assert.That(LotDigest.Of(guest), Is.EqualTo(LotDigest.Of(session)), when);
        }

        NetworkManager GuestNetwork => guest.Link.NetworkManager;

        /// <summary>Sends a request as the guest's own game would and waits for the host's answer.</summary>
        IEnumerator Ask(Action<LotLink> request)
        {
            request(guest.Link);
            Assert.That(guest.Link.IsWaiting, Is.True, "Nothing was sent.");
            yield return Until(() => !guest.Link.IsWaiting, "The host never answered.");
        }

        [UnityTest]
        public IEnumerator GuestWhoIsGoneBeforeComingIn_LeavesNoTrace()
        {
            int entered = 0;
            session.PlayerEntered += body => entered++;
            NetworkManager manager = Knock();
            yield return Until(() => session.Expected == 1, "The knock was never heard.");
            ulong client = NetworkManager.Singleton.PendingClients.Keys.Single();
            Assert.That(session.SlotOf(client), Is.EqualTo(1), "The place is held for the guest.");
            // Between the host's yes and the guest's arrival, which is one frame later.
            UnityEngine.Object.DestroyImmediate(manager.gameObject);
            yield return Until(() => session.Expected == 0, "The host still expects the guest.");
            yield return WaitAMoment();
            Assert.That(entered, Is.Zero, "An empty body came in.");
            Assert.That(session.SlotOf(client), Is.EqualTo(PlayerSlots.None));
            Assert.That(NetworkManager.Singleton.ConnectedClientsIds.Count, Is.EqualTo(1));

            for (int players = 2; players <= session.Settings.MaxPlayers; players++)
            {
                yield return ComeIn(players);
            }

            Assert.That(session.Players.Select(player => player.Number), Is.EquivalentTo(new[] { 0, 1, 2, 3 }), "The place was free again.");
        }

        [UnityTest]
        public IEnumerator RefusedGuest_NeitherTakesNorFreesAPlace()
        {
            NetworkManager stranger = Knock("another version");
            yield return Until(() => !stranger.IsListening, "The stranger was not sent away.");
            Assert.That(stranger.DisconnectReason, Is.EqualTo("version"));
            Assert.That(session.PlayerCount, Is.EqualTo(1));
            for (int players = 2; players <= session.Settings.MaxPlayers; players++)
            {
                yield return ComeIn(players);
            }

            NetworkManager[] inside = bareGuests.Skip(1).ToArray();
            int[] before = inside.Select(manager => BodyAtHost(manager).Number).ToArray();
            NetworkManager late = Knock();
            yield return Until(() => !late.IsListening, "The fifth player was not sent away.");
            Assert.That(late.DisconnectReason, Is.EqualTo("full"));
            yield return WaitAMoment();
            Assert.That(session.PlayerCount, Is.EqualTo(session.Settings.MaxPlayers));
            Assert.That(inside.Select(manager => session.SlotOf(manager.LocalClientId)), Is.EqualTo(before), "Everybody keeps their number.");

            int freed = before[1];
            UnityEngine.Object.Destroy(inside[1].gameObject);
            yield return Until(() => session.PlayerCount == session.Settings.MaxPlayers - 1, "The host did not notice who left.");
            yield return ComeIn(session.Settings.MaxPlayers);
            Assert.That(BodyAtHost(bareGuests.Last()).Number, Is.EqualTo(freed));
        }

        [UnityTest]
        public IEnumerator GuestOrders_AndTheHostPays()
        {
            yield return JoinWithALot();
            yield return Ask(link => link.Order(Goods.Barrier));
            yield return Ask(link => link.Order(Goods.Piece, TrackPieceType.WideCorner));
            Assert.That((day.BarriersOrdered, day.Ordered.Single()), Is.EqualTo((1, TrackPieceType.WideCorner)));
            yield return BothLotsAgree("ordered");
            int ordered = day.OrderedCount;
            // Numbers that no screen would ever send.
            yield return Ask(link => link.Order((Goods)99));
            Assert.That(guest.Link.LastAnswer, Is.EqualTo(BuildRefusal.Outdated));
            yield return Ask(link => link.Order(Goods.Piece, (TrackPieceType)99));
            Assert.That((guest.Link.LastAnswer, day.OrderedCount), Is.EqualTo((BuildRefusal.Outdated, ordered)));
        }

        [UnityTest]
        public IEnumerator TwoGuestsWantTheSamePiece_OneGetsIt()
        {
            yield return ComeIn(2);
            yield return ComeIn(3);
            TrackPiece piece = TopOf(TrackPieceType.Straight);
            foreach (NetworkManager manager in bareGuests)
            {
                yield return Stand(manager, piece.transform.position + Vector3.back);
            }

            int number = site.NumberOf(piece);
            LotLink[] links = bareGuests.Select(LinkOf).ToArray();
            foreach (LotLink link in links)
            {
                link.TakeRpc(number);
            }

            yield return WaitAMoment();
            int[] players = bareGuests.Select(manager => BodyAtHost(manager).Number).ToArray();
            Assert.That(links.Select(link => link.LastAnswer), Is.EquivalentTo(new[] { BuildRefusal.None, BuildRefusal.PieceInUse }));
            int winner = Array.FindIndex(links, link => link.LastAnswer == BuildRefusal.None);
            Assert.That(site.CarriedBy(players[winner]), Is.EqualTo(piece));
            Assert.That(site.CarriedBy(players[1 - winner]), Is.Null, "The other hand is empty.");
            Assert.That(piece.transform.IsChildOf(BodyAtHost(bareGuests[winner]).Hands), Is.True);
        }

        [UnityTest]
        public IEnumerator Host_ChecksEveryRequestAgain()
        {
            yield return ComeIn(2);
            NetworkManager manager = bareGuests[0];
            LotLink link = LinkOf(manager);
            int me = BodyAtHost(manager).Number;
            TrackPiece piece = TopOf(TrackPieceType.Straight);
            int number = site.NumberOf(piece);

            yield return Stand(manager, new Vector3(30f, 0f, 30f));
            yield return Answer(link, () => link.TakeRpc(number), BuildRefusal.TooFar, "from the other end of the lot");
            Assert.That(site.CarriedBy(me), Is.Null);
            yield return Stand(manager, piece.transform.position + Vector3.back);
            yield return Answer(link, () => link.TakeRpc(-1), BuildRefusal.Outdated, "a piece that does not exist");
            yield return Answer(link, () => link.TakeRpc(number), BuildRefusal.None, "a piece within reach");
            Assert.That(site.CarriedBy(me), Is.EqualTo(piece));
            Assert.That(site.CarriedBy(builder.PlayerNumber), Is.Null, "The one who asked gets it, nobody else.");

            yield return Answer(link, () => link.FitRpc(4, 9, 0), BuildRefusal.TooFar, "a cell at the other end");
            yield return Answer(link, () => link.FitRpc(int.MaxValue, int.MinValue, int.MaxValue), BuildRefusal.TooFar, "a cell that cannot exist");
            yield return Answer(link, () => link.PutDownRpc(new Vector3(float.NaN, 0f, 0f), 0f), BuildRefusal.TooFar, "nowhere");
            yield return Answer(link, () => link.PutDownRpc(BodyAtHost(manager).transform.position, float.PositiveInfinity), BuildRefusal.TooFar, "no direction");
            Assert.That(site.CarriedBy(me), Is.EqualTo(piece));

            yield return Answer(link, () => link.UseRpc(session.Usables.Count, 0), BuildRefusal.Outdated, "a thing that does not exist");
            KartSwitch lever = session.Usables.OfType<KartSwitch>().Single();
            int leverNumber = session.Usables.ToList().IndexOf(lever);
            yield return Answer(link, () => link.UseRpc(leverNumber, lever.Look), BuildRefusal.TooFar, "the switch from the piles");
            yield return Stand(manager, lever.transform.position + Vector3.back);
            yield return Answer(link, () => link.UseRpc(leverNumber, (int)DayPhase.Open), BuildRefusal.Outdated, "closing a day that is not open");
            yield return Answer(link, () => link.UseRpc(leverNumber, lever.Look), BuildRefusal.HandsFull, "opening with a piece in somebody's hands");
            Assert.That(day.Phase, Is.EqualTo(DayPhase.Evening));
        }

        IEnumerator Answer(LotLink link, Action send, BuildRefusal expected, string what)
        {
            send();
            yield return WaitAMoment();
            Assert.That(link.LastAnswer, Is.EqualTo(expected), what);
        }

        [UnityTest]
        [Timeout(300000)]
        public IEnumerator GuestWhoComesInTheMiddleOfTheDay_SeesTheHostsLot()
        {
            yield return BuildSmallestLap();
            yield return UseSwitch();
            yield return ServeOneCustomer(kart: 1);
            yield return WaitForSession();
            yield return JoinWithALot();
            yield return BothLotsAgree("in the middle of a session");
            Assert.That(guest.Day.Phase, Is.EqualTo(DayPhase.Open));
            Assert.That(guest.Day.SecondsLeft, Is.EqualTo(day.SecondsLeft).Within(2f));
            Assert.That(guest.Site.IsLocked, Is.True);

            Kart real = day.Fleet.Karts.Single();
            Kart copy = guest.Day.Fleet.Karts.Single();
            Vector3 start = copy.transform.position;
            Assert.That(copy.IsFollowing, Is.True);
            yield return Until(() => Vector3.Distance(copy.transform.position, start) > 5f, "The copy of the kart does not drive.");
            Assert.That(Vector3.Distance(copy.transform.position, real.transform.position), Is.LessThan(4f), "It is where the host's kart was a moment ago.");

            day.RequestClose();
            Time.captureDeltaTime = 0.05f;
            float deadline = Time.time + 300f;
            while (day.Phase != DayPhase.Evening && Time.time < deadline)
            {
                yield return null;
            }

            Time.captureDeltaTime = 0f;
            Assert.That(day.Phase, Is.EqualTo(DayPhase.Evening));
            yield return BothLotsAgree("in the evening after it");
            Assert.That(guest.Day.Fleet.Karts, Is.Empty);
            Assert.That(guest.Day.Business.LastDay.Net, Is.EqualTo(business.LastDay.Net));
        }

        [UnityTest]
        [Timeout(300000)]
        public IEnumerator Guest_BuildsOnTheHostsLot_AndSeesTheHostBuild()
        {
            yield return JoinWithALot();
            yield return BothLotsAgree("on the empty lot");
            PlayerBody self = guest.PlayerOf(GuestNetwork.LocalClientId);
            Assert.That(LotPlayer.Local.Body, Is.EqualTo(session.Players[0]), "There is still one person at this computer.");

            TrackPiece piece = TopOf(TrackPieceType.Straight);
            int number = site.NumberOf(piece);
            yield return Stand(GuestNetwork, piece.transform.position + Vector3.back);
            yield return Ask(link => link.Take(guest.Site.PieceAt(number)));
            Assert.That(guest.Link.LastAnswer, Is.EqualTo(BuildRefusal.None));
            yield return BothLotsAgree("with a piece in the guest's hands");
            Assert.That(guest.Site.CarriedBy(1).transform.IsChildOf(self.Hands), Is.True);

            yield return Stand(GuestNetwork, MiddleOf(TrackPieceType.Straight, new GridCell(1, 1), 0) + Vector3.back * 5f);
            yield return Ask(link => link.Fit(new GridCell(1, 1), 0));
            Assert.That(guest.Link.LastAnswer, Is.EqualTo(BuildRefusal.None));
            yield return BothLotsAgree("after the guest fitted it");
            Assert.That(site.IsFitted(piece), Is.True);
            Assert.That(guest.Site.PieceAt(number).transform.localScale, Is.EqualTo(Vector3.one));

            TrackPiece second = TopOf(TrackPieceType.CornerLeft);
            Assert.That(site.RequestTake(0, second, builder.GetComponent<PlayerBody>().Hands), Is.EqualTo(BuildRefusal.None));
            yield return BothLotsAgree("with a piece in the host's hands");
            PlayerBody hostAtGuest = guest.Players.Single(player => player.Number == 0);
            Assert.That(guest.Site.PieceAt(site.NumberOf(second)).transform.IsChildOf(hostAtGuest.Hands), Is.True);
            Assert.That(site.RequestPutDown(0, new Vector3(-20f, 0f, -30f), 90f), Is.EqualTo(BuildRefusal.None));
            yield return BothLotsAgree("after the host laid it down");
        }

        [UnityTest]
        [Timeout(300000)]
        public IEnumerator GuestWhoLeaves_LosesNothingOfTheLot()
        {
            yield return JoinWithALot();
            int pieces = site.Describe().Count();
            TrackPiece piece = TopOf(TrackPieceType.WideCorner);
            int number = site.NumberOf(piece);
            yield return Stand(GuestNetwork, piece.transform.position + Vector3.back);
            yield return Ask(link => link.Take(guest.Site.PieceAt(number)));
            Assert.That(site.CarriedBy(1), Is.EqualTo(piece));
            var feet = new Vector3(-5f, 0f, -30f);
            yield return Stand(GuestNetwork, feet);
            guest.Close();
            yield return Until(() => session.PlayerCount == 1, "The host did not notice that the guest left.");
            Assert.That(piece != null, Is.True, "The piece vanished with the hands.");
            Assert.That(site.SomeoneCarries, Is.False);
            Assert.That(site.Describe().Count(), Is.EqualTo(pieces));
            Assert.That(site.Describe().ElementAt(number).Place, Is.EqualTo(PiecePlace.Loose));
            Vector3 way = piece.transform.TransformPoint(site.KitMiddle(piece.Type) / site.Settings.KitScale) - feet;
            Assert.That(new Vector2(way.x, way.z).magnitude, Is.LessThan(2f), "It lies where the guest stood.");
        }

        [UnityTest]
        [Timeout(300000)]
        public IEnumerator GuestInTheKart_DrivesIt_AndFreesItWhenLeaving()
        {
            yield return JoinWithALot();
            var kart = session.PlayerKart.GetComponent<Kart>();
            var copy = guest.PlayerKart.GetComponent<Kart>();
            yield return Until(() => copy.IsFollowing, "The guest's kart follows the host's while nobody drives.");
            yield return Stand(GuestNetwork, kart.transform.position + Vector3.back * 2f);
            yield return Ask(link => link.Use(guest.PlayerKart));
            Assert.That(session.PlayerKart.Rider, Is.EqualTo(1));
            yield return Until(() => guest.PlayerKart.Rider == 1 && !copy.IsFollowing && kart.IsFollowing, "The guest never got the wheel.");
            Assert.That(day.RequestOpen(), Is.EqualTo(BuildRefusal.KartInUse));

            // Its physics stand still in this test, so it is put there instead of driven.
            var place = new Vector3(10f, 0.05f, -35f);
            copy.Teleport(place, Quaternion.Euler(0f, 90f, 0f));
            yield return Until(() => Vector3.Distance(kart.transform.position, place) < 0.1f, "The host does not see the guest drive.");
            yield return Ask(link => link.Take(guest.Site.PieceAt(0)));
            Assert.That(guest.Link.LastAnswer, Is.EqualTo(BuildRefusal.KartInUse), "Both hands are on the wheel.");

            guest.Close();
            yield return Until(() => session.PlayerCount == 1, "The host did not notice that the guest left.");
            Assert.That(session.PlayerKart.HasRider, Is.False);
            yield return Until(() => !kart.IsFollowing, "Nobody moves the kart any more.");
            Assert.That(Vector3.Distance(kart.transform.position, place), Is.LessThan(1f), "It stays where it was left.");
        }

        T GuestThing<T>(Func<T, bool> which) where T : Gameplay.Usable => guest.Usables.OfType<T>().Single(which);

        IEnumerator GuestUses(Gameplay.Usable thing)
        {
            yield return Stand(GuestNetwork, thing.transform.position + Vector3.back * 1.2f);
            yield return Ask(link => link.Use(thing));
        }

        IEnumerator GuestTakes(ToolKind kind)
        {
            yield return GuestUses(GuestThing<ToolHook>(hook => hook.Kind == kind));
            Assert.That(guest.Link.LastAnswer, Is.EqualTo(BuildRefusal.None));
            Assert.That(day.Workshop.HeldBy(1), Is.EqualTo(kind));
        }

        [UnityTest]
        [Timeout(300000)]
        public IEnumerator GuestWhoComesLate_SeesTheBrokenKart_AndTheBarrier()
        {
            yield return BuildSmallestLap();
            site.AddBarrier();
            site.AddBarrier();
            Assert.That(site.RequestTakeFromStack(0), Is.EqualTo(BuildRefusal.None));
            Assert.That(site.RequestFitBarrier(0, new GridCell(0, 3)), Is.EqualTo(BuildRefusal.None));
            yield return Strand(2, 1f);
            SetKarts(new KartRecord { Fuel = 0.3f, Damage = 0.7f });
            yield return UseSwitch();
            yield return JoinWithALot();
            yield return BothLotsAgree("with a broken kart on the track and a barrier fitted");
            Kart real = day.Fleet.Find(2);
            yield return Until(() => guest.Day.Fleet.Find(2) != null, "The guest sees no broken kart.");
            yield return WaitAMoment();
            Kart copy = guest.Day.Fleet.Find(2);
            Assert.That(Vector3.Distance(copy.transform.position, real.transform.position), Is.LessThan(0.1f));
            Assert.That(guest.Site.HasBarrier(guest.Site.CornerAt(new GridCell(0, 3)).Placement), Is.True);
            Barrier theirs = guest.Site.BarrierWithNumber(0);
            Barrier ours = site.BarrierWithNumber(0);
            Assert.That(guest.Site.Barriers.Count, Is.EqualTo(2));
            Assert.That(Vector3.Distance(theirs.transform.position, ours.transform.position), Is.LessThan(0.01f));
            Assert.That(guest.Day.Workshop[0].Damage, Is.EqualTo(0.7f).Within(0.01f));
        }

        [UnityTest]
        [Timeout(300000)]
        public IEnumerator GuestSeesAKartBreakDown_AndTowsItHome()
        {
            yield return BuildSmallestLap();
            SetKarts(new KartRecord { Fuel = 40f / day.Workshop.Tuning.TankMetres });
            yield return UseSwitch();
            yield return ServeOneCustomer(kart: 0);
            yield return JoinWithALot();
            Time.captureDeltaTime = 0.05f;
            float deadline = Time.time + 120f;
            while (day.Workshop[0].Place != KartPlace.Stranded && Time.time < deadline)
            {
                yield return null;
            }

            Time.captureDeltaTime = 0f;
            Assert.That(day.Workshop[0].Place, Is.EqualTo(KartPlace.Stranded), "The kart never ran dry.");
            yield return Until(() => guest.Day.Workshop[0].Place == KartPlace.Stranded, "The guest does not know that it broke down.");
            Kart real = day.Fleet.Find(0);
            Kart copy = guest.Day.Fleet.Find(0);
            float since = Time.realtimeSinceStartup;
            yield return Until(() => Vector3.Distance(copy.transform.position, real.transform.position) < 0.01f, "The guest's kart never comes to rest where the host's stands.");
            Debug.Log($"COOP the broken kart stood in the same place after {Time.realtimeSinceStartup - since:0.00} s");

            yield return GuestTakes(ToolKind.TowRope);
            yield return Stand(GuestNetwork, real.transform.position + Vector3.back * 1.5f);
            yield return Ask(link => link.Tow(0));
            Assert.That(guest.Link.LastAnswer, Is.EqualTo(BuildRefusal.None));
            yield return Until(() => !copy.IsSolid, "The guest would bump into the kart on the rope.");
            yield return GuestUses(GuestThing<ParkingPlace>(place => place.Number == 0));
            Assert.That(guest.Link.LastAnswer, Is.EqualTo(BuildRefusal.None));
            yield return Until(() => guest.Day.Fleet.Find(0) == null, "The guest still sees the kart outside.");
            yield return BothLotsAgree("after the guest brought the kart home");
        }

        [UnityTest]
        [Timeout(300000)]
        public IEnumerator GuestFillsAKart_WhileTheHostRepairsIt()
        {
            yield return JoinWithALot();
            SetKarts(new KartRecord { Fuel = 0f, Damage = 1f });
            yield return GuestTakes(ToolKind.FuelCan);
            Assert.That(HookOf(ToolKind.FuelCan).Tool.IsChildOf(BodyAtHostOf(1).Hands), Is.True, "The host sees the can in the guest's hands.");
            yield return Use(HookOf(ToolKind.Toolbox), HookOf(ToolKind.Toolbox).transform.position);
            yield return BothLotsAgree("with a tool in everybody's hands");
            ParkedKart kart = session.Usables.OfType<ParkedKart>().Single(parked => parked.Number == 0);
            yield return GuestUses(GuestThing<ParkedKart>(parked => parked.Number == 0));
            Assert.That(guest.Link.LastAnswer, Is.EqualTo(BuildRefusal.None));
            yield return Use(kart, kart.transform.position + Vector3.up * 0.3f);
            Assert.That((day.Workshop[ToolKind.FuelCan].Kart, day.Workshop[ToolKind.Toolbox].Kart), Is.EqualTo((0, 0)), "Both work at the same time.");
            yield return Until(() => guest.Day.Workshop[0].Fuel >= 1f && guest.Day.Workshop[0].Damage <= 0f, "The guest never sees the kart ready.");
            yield return BothLotsAgree("after the work");
        }

        [UnityTest]
        public IEnumerator TwoGuestsReachForTheSameTool_OneGetsIt()
        {
            yield return ComeIn(2);
            yield return ComeIn(3);
            ToolHook hook = HookOf(ToolKind.TowRope);
            int number = session.Usables.ToList().IndexOf(hook);
            foreach (NetworkManager manager in bareGuests)
            {
                yield return Stand(manager, hook.transform.position + Vector3.back);
            }

            int look = hook.Look;
            LotLink[] links = bareGuests.Select(LinkOf).ToArray();
            foreach (LotLink link in links)
            {
                link.UseRpc(number, look);
            }

            yield return WaitAMoment();
            Assert.That(links.Count(link => link.LastAnswer == BuildRefusal.None), Is.EqualTo(1));
            int winner = Array.FindIndex(links, link => link.LastAnswer == BuildRefusal.None);
            int[] players = bareGuests.Select(manager => BodyAtHost(manager).Number).ToArray();
            Assert.That(day.Workshop[ToolKind.TowRope].Holder, Is.EqualTo(players[winner]));
            Assert.That(day.Workshop.HeldBy(players[1 - winner]), Is.Null, "The other hand is empty.");
        }

        [UnityTest]
        [Timeout(300000)]
        public IEnumerator GuestWhoLeavesWithATool_LeavesTheToolBehind()
        {
            yield return JoinWithALot();
            yield return GuestTakes(ToolKind.Toolbox);
            Transform tool = HookOf(ToolKind.Toolbox).Tool;
            yield return Until(() => tool.IsChildOf(BodyAtHostOf(1).Hands), "The host does not see the tool in the guest's hands.");
            guest.Close();
            yield return Until(() => session.PlayerCount == 1, "The host did not notice that the guest left.");
            yield return null;
            Assert.That(tool != null, Is.True, "The tool vanished with the hands.");
            Assert.That(tool.IsChildOf(HookOf(ToolKind.Toolbox).transform), Is.True);
            Assert.That(day.Workshop[ToolKind.Toolbox], Is.EqualTo(ToolRecord.OnItsHook));
        }

        [UnityTest]
        [Timeout(300000)]
        public IEnumerator GuestWhoLeavesWhileTowing_LeavesTheKart_OutOfTheWay()
        {
            yield return BuildSmallestLap();
            yield return Strand(2, 1f);
            yield return UseSwitch();
            yield return JoinWithALot();
            yield return GuestTakes(ToolKind.TowRope);
            Kart kart = day.Fleet.Find(2);
            yield return Stand(GuestNetwork, kart.transform.position + Vector3.back * 1.5f);
            yield return Ask(link => link.Tow(2));
            Assert.That(guest.Link.LastAnswer, Is.EqualTo(BuildRefusal.None));
            Vector3 middle = site.transform.TransformPoint(new Vector3(0f, 0f, day.Fleet.Line.PointAt(4f).Z));
            yield return Stand(GuestNetwork, middle);
            yield return BothLotsAgree("while the guest tows");
            guest.Close();
            yield return Until(() => session.PlayerCount == 1, "The host did not notice that the guest left.");
            yield return null;
            Assert.That(kart != null, Is.True);
            Assert.That(day.Workshop[2].Place, Is.EqualTo(KartPlace.Stranded));
            Assert.That(day.Workshop[ToolKind.TowRope], Is.EqualTo(ToolRecord.OnItsHook));
            Assert.That(kart.IsSolid, Is.True);
            Vector3 local = site.transform.InverseTransformPoint(kart.transform.position);
            float lateral = day.Fleet.Line.Locate(new TrackPoint(local.x, local.z), 0f, day.Fleet.Line.Length * 0.5f).Lateral;
            Assert.That(lateral, Is.GreaterThan(kart.Settings.Driver.EdgeOffset - 0.1f), "By day it may not stay in the middle of the road.");
        }

        [UnityTest]
        [Timeout(300000)]
        public IEnumerator GuestWithoutTheMoney_BuysNothing()
        {
            yield return JoinWithALot();
            business.PayForTrack(business.Money - 10);
            yield return BothLotsAgree("with an almost empty till");
            foreach (Gameplay.Usable thing in new Gameplay.Usable[]
            {
                GuestThing<KartOffer>(offer => true),
                GuestThing<OrderButton>(order => order.Type == TrackPieceType.Straight),
                GuestThing<BarrierOrder>(order => true),
            })
            {
                yield return GuestUses(thing);
                Assert.That(guest.Link.LastAnswer, Is.EqualTo(BuildRefusal.NotEnoughMoney), thing.name);
            }

            Assert.That((business.Money, business.KartsOrdered, day.OrderedCount), Is.EqualTo((10, 0, 0)));
            yield return BothLotsAgree("after three refusals");
        }

        PlayerBody BodyAtHostOf(int number) => session.Players.Single(player => player.Number == number);

        [UnityTest]
        public IEnumerator HostClosesTheRoom_GuestIsTold()
        {
            yield return JoinWithALot();
            session.Close();
            yield return Until(() => !guest.IsRunning, "The guest still believes in the room.");
            Assert.That(guest.End, Is.EqualTo(SessionEnd.Closed));
            yield return null;
            Assert.That(guest.PlayerCount, Is.Zero);
            Assert.That(UnityEngine.Object.FindObjectsByType<PlayerBody>(FindObjectsSortMode.None), Is.Empty);
            Assert.That(UnityEngine.Object.FindObjectsByType<Mover>(FindObjectsSortMode.None), Is.Empty);
        }
    }
}
#endif
