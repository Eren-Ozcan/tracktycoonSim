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
using TrackTycoon.Gameplay.Building;
using TrackTycoon.Gameplay.Karts;
using TrackTycoon.Gameplay.Session;
using TrackTycoon.Gameplay.Track;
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
