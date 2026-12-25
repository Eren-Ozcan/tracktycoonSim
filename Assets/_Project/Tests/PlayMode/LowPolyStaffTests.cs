#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using NUnit.Framework;
using TrackTycoon.Core.Building;
using TrackTycoon.Core.Track;
using TrackTycoon.Core.Workshop;
using TrackTycoon.Gameplay.Karts;
using TrackTycoon.Gameplay.Session;
using TrackTycoon.Gameplay.Track;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace TrackTycoon.Tests
{
    /// <summary>What a player of the low-poly lot sees of three real guests who came in through the network.</summary>
    public class LowPolyStaffTests : LotTest
    {
        const string ThisComputer = "127.0.0.1";
        const ushort Port = 47773;
        /// <summary>Real seconds; the network does not follow the speed of the game.</summary>
        const float Patience = 10f;

        readonly List<NetworkManager> guests = new List<NetworkManager>();

        protected override string ScenePath => "Assets/_Project/Scenes/LowPolyLot.unity";

        [UnitySetUp]
        public IEnumerator OpenTheRoom()
        {
            SessionRequest.Next = SessionRequest.Room(ThisComputer, Port);
            yield return LoadLot();
            while (session.PlayerCount < session.Settings.MaxPlayers)
            {
                int players = session.PlayerCount;
                NetworkManager guest = Object.Instantiate(session.Settings.NetworkPrefab);
                guests.Add(guest);
                SessionTransport.Prepare(guest, SessionRequest.Join(ThisComputer, Port));
                guest.NetworkConfig.ConnectionApproval = true;
                guest.NetworkConfig.ConnectionData = Encoding.UTF8.GetBytes(session.Ticket());
                Assert.That(guest.StartClient(), Is.True);
                yield return Until(() => guest.IsConnectedClient && guest.LocalClient.PlayerObject != null && session.PlayerCount > players, $"Guest {players} did not come in: {guest.DisconnectReason}");
            }
        }

        [UnityTearDown]
        public IEnumerator SendGuestsHome()
        {
            foreach (NetworkManager guest in guests.Where(guest => guest != null))
            {
                Object.Destroy(guest.gameObject);
            }

            guests.Clear();
            yield return null;
        }

        protected static IEnumerator Until(Func<bool> done, string what)
        {
            float deadline = Time.realtimeSinceStartup + Patience;
            while (!done() && Time.realtimeSinceStartup < deadline)
            {
                yield return null;
            }

            Assert.That(done(), Is.True, what);
        }

        protected PlayerBody Person(int number) => session.Players.Single(player => player.Number == number);

        /// <summary>Everybody is moved by their own computer; the host then sees it.</summary>
        protected IEnumerator Stand(int number, Vector3 place, float yaw)
        {
            PlayerBody seen = Person(number);
            PlayerBody own = seen.IsOwner ? seen : guests.Single(guest => guest.LocalClientId == seen.OwnerClientId).LocalClient.PlayerObject.GetComponent<PlayerBody>();
            own.StandAt(place, Quaternion.Euler(0f, yaw, 0f));
            yield return Until(() => Vector3.Distance(seen.transform.position, place) < 0.02f && Mathf.Abs(Mathf.DeltaAngle(seen.transform.eulerAngles.y, yaw)) < 1f, $"Player {number} is not seen at {place}.");
        }

        protected IEnumerator Carry(int number, TrackPieceType type)
        {
            TrackPiece top = Object.FindObjectsByType<TrackPiece>(FindObjectsSortMode.None)
                .Where(piece => piece.Type == type && !site.IsFitted(piece))
                .OrderByDescending(piece => piece.transform.position.y)
                .First();
            Assert.That(site.RequestTake(number, top, Person(number).Hands), Is.EqualTo(BuildRefusal.None));
            yield return null;
            yield return null;
        }

        static MeshRenderer Part(PlayerBody person, string name) => person.transform.Find("Visual").Find(name).GetComponent<MeshRenderer>();

        void AssertPose(int number, string pose)
        {
            Assert.That(Part(Person(number), "Staff").GetComponent<MeshFilter>().sharedMesh.name, Is.EqualTo($"Staff{pose}Body"));
            Assert.That(Part(Person(number), "Staff Shirt").GetComponent<MeshFilter>().sharedMesh.name, Is.EqualTo($"Staff{pose}Shirt"));
        }

        [UnityTest]
        public IEnumerator Guests_WearTheirColour_AndShowWhatTheyDo()
        {
            var paint = new MaterialPropertyBlock();
            foreach (PlayerBody person in session.Players)
            {
                Part(person, "Staff Shirt").GetPropertyBlock(paint);
                // The colour comes back from the block with a rounding error, which == forgives.
                Assert.That(paint.GetColor("_BaseColor") == KartFleet.ColorOf(person.Number), Is.True, $"player {person.Number}");
                Assert.That(person.transform.Find("Visual").gameObject.activeSelf, Is.EqualTo(!person.IsOwner));
            }

            yield return Carry(1, TrackPieceType.LongStraight);
            Assert.That(session.PlayerKart.Use(2), Is.EqualTo(BuildRefusal.None));
            yield return null;
            yield return null;
            AssertPose(1, "Carry");
            AssertPose(2, "Sit");
            AssertPose(3, "Stand");
            Transform kart = session.PlayerKart.transform;
            Bounds legs = Part(Person(2), "Staff").bounds;
            Assert.That(legs.min.y, Is.GreaterThan(kart.position.y + 0.1f), "The legs come out below the kart.");

            Assert.That(site.RequestPutDown(1, new Vector3(-20f, 0f, -30f), 0f), Is.EqualTo(BuildRefusal.None));
            session.PlayerKart.RequestExit(2);
            yield return null;
            yield return null;
            AssertPose(1, "Stand");
            AssertPose(2, "Stand");
        }

        [UnityTest]
        public IEnumerator Guests_ShowThatTheirHandsAreFull()
        {
            yield return Carry(1, TrackPieceType.CornerRight);
            yield return Carry(2, TrackPieceType.CornerLeft);
            Assert.That(day.Workshop.RequestTake(3, ToolKind.Toolbox), Is.EqualTo(BuildRefusal.None));
            yield return null;
            yield return null;
            AssertPose(1, "CarryLeft");
            AssertPose(2, "CarryRight");
            AssertPose(3, "Hold");
            Assert.That(HookOf(ToolKind.Toolbox).Tool.IsChildOf(Person(3).transform), Is.True);

            Assert.That(site.RequestPutDown(1, new Vector3(-20f, 0f, -30f), 0f), Is.EqualTo(BuildRefusal.None));
            Assert.That(day.Workshop.RequestHangBack(3), Is.EqualTo(BuildRefusal.None));
            yield return GiveBarrier(1);
            AssertPose(1, "CarryBarrier");
            AssertPose(3, "Stand");
        }

        [UnityTest]
        public IEnumerator Driver_GetsOutOfAKartThatBrokeDown()
        {
            yield return BuildSmallestLap();
            yield return Strand(0, 1f);
            yield return null;
            Kart kart = day.Fleet.Find(0);
            GameObject driver = kart.transform.Find("Visual/KartDriver").gameObject;
            Assert.That(driver.activeSelf, Is.False, "Somebody still sits in the broken kart.");
            KartRecord[] karts = day.Workshop.Karts.ToArray();
            karts[0].Place = KartPlace.Limping;
            SetKarts(karts);
            yield return null;
            Assert.That(driver.activeSelf, Is.True, "Nobody drives the kart to the edge of the road.");
        }

        /// <summary>From the stack, where one is put first as if the truck had brought it.</summary>
        protected IEnumerator GiveBarrier(int number)
        {
            site.AddBarrier();
            Assert.That(site.RequestTakeFromStack(number), Is.EqualTo(BuildRefusal.None));
            yield return null;
            yield return null;
        }
    }
}
#endif
