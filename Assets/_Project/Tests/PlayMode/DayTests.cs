#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using NUnit.Framework;
using TrackTycoon.Core.Building;
using TrackTycoon.Core.Day;
using TrackTycoon.Core.Track;
using TrackTycoon.Gameplay.Day;
using TrackTycoon.Gameplay.Karts;
using TrackTycoon.Gameplay.Track;
using TrackTycoon.Player;
using UnityEngine;
using UnityEngine.TestTools;

namespace TrackTycoon.Tests
{
    public class DayTests : LotTest
    {
        const float LongestDay = 600f;

        IEnumerator WaitForEvening()
        {
            Time.captureDeltaTime = 0.1f;
            float deadline = Time.time + LongestDay;
            while (day.Phase != DayPhase.Evening && Time.time < deadline)
            {
                yield return null;
            }

            Time.captureDeltaTime = 0f;
            Assert.That(day.Phase, Is.EqualTo(DayPhase.Evening), "The day never ended.");
        }

        [UnityTest]
        [Timeout(600000)]
        public IEnumerator ThreeDaysInARow()
        {
            yield return BuildSmallestLap();
            var fleet = site.GetComponent<KartFleet>();
            for (int number = 1; number <= 3; number++)
            {
                Assert.That(day.Day, Is.EqualTo(number));
                yield return UseSwitch();
                yield return null;
                Assert.That(day.Phase, Is.EqualTo(DayPhase.Open));
                yield return ServeOneCustomer(kart: 0);
                yield return WaitForSession();

                // The road is locked, whichever piece the player looks at.
                fleet.enabled = false;
                TrackPiece road = site.GetComponentsInChildren<TrackPiece>().First(piece => piece.Type == TrackPieceType.Straight);
                foreach (Kart kart in fleet.Karts)
                {
                    kart.gameObject.SetActive(false);
                }

                yield return LookAt(MiddleOf(road.Type, road.Placement.Cell, road.Placement.Turns), 2f);
                Assert.That(builder.LookedAtPiece, Is.EqualTo(road));
                yield return Click(mouse.leftButton);
                Assert.That(builder.Carried, Is.Null);
                foreach (Kart kart in fleet.Karts)
                {
                    kart.gameObject.SetActive(true);
                }

                fleet.enabled = true;

                // The first day runs until its time is up, the others are closed early.
                if (number > 1)
                {
                    yield return UseSwitch();
                    Assert.That(day.Phase, Is.EqualTo(DayPhase.Closing), "The last session is still driven.");
                }

                yield return WaitForEvening();
                Assert.That(fleet.Karts, Is.Empty);
                Assert.That(site.IsLocked, Is.False);
            }

            Assert.That(day.Day, Is.EqualTo(4));
        }

        [UnityTest]
        [Timeout(300000)]
        public IEnumerator OrderedPieces_ComeWithTheTruckInTheEvening_AndCanBeFitted()
        {
            yield return BuildSmallestLap();
            OrderButton button = Object.FindObjectsByType<OrderButton>(FindObjectsSortMode.None)
                .First(order => order.Type == TrackPieceType.StartLine);
            for (int i = 0; i < day.TruckCapacity + 1; i++)
            {
                yield return Use(button, button.transform.position);
            }

            int affordable = business.Tuning.StartMoney / business.Tuning.PiecePrice;
            Assert.That(affordable, Is.LessThan(day.TruckCapacity));
            Assert.That(day.OrderedCount, Is.EqualTo(affordable), "No more than the money buys.");
            Assert.That(business.Money, Is.EqualTo(business.Tuning.StartMoney - affordable * business.Tuning.PiecePrice));
            yield return UseSwitch();
            yield return null;
            Assert.That(StartLines(), Is.EqualTo(1), "Nothing comes before the evening.");
            yield return UseSwitch();
            yield return WaitForEvening();

            var truck = Object.FindFirstObjectByType<DeliveryTruck>();
            Assert.That(truck.IsBusy, Is.True);
            Time.captureDeltaTime = 0.1f;
            float deadline = Time.time + 60f;
            while (truck.IsBusy && Time.time < deadline)
            {
                yield return null;
            }

            Time.captureDeltaTime = 0f;
            Assert.That(truck.IsBusy, Is.False);
            Assert.That(StartLines(), Is.EqualTo(1 + affordable));
            Assert.That(day.OrderedCount, Is.Zero);
            yield return TakeFromPile(TrackPieceType.StartLine);
            yield return FitAt(TrackPieceType.StartLine, new GridCell(-4, 8), 0);
            Assert.That(builder.Carried, Is.Null);
        }

        int StartLines() => Object.FindObjectsByType<TrackPiece>(FindObjectsSortMode.None).Count(piece => piece.Type == TrackPieceType.StartLine);

        [UnityTest]
        [Timeout(300000)]
        public IEnumerator Player_DrivesInTheEvening_AndNotInTheDay()
        {
            yield return BuildSmallestLap();
            var rider = builder.GetComponent<KartRider>();
            RideableKart kart = rider.Kart;
            Vector3 parked = kart.transform.position;

            yield return TakeFromPile(TrackPieceType.Straight);
            yield return Use(kart, kart.transform.position + Vector3.up * 0.3f);
            yield return null;
            Assert.That(rider.IsRiding, Is.False, "Hands are full.");
            yield return LookAt(new Vector3(-20f, 0f, -27f), 3f);
            yield return Click(mouse.rightButton);
            Assert.That(builder.Carried, Is.Null);

            yield return Use(kart, kart.transform.position + Vector3.up * 0.3f);
            yield return null;
            Assert.That(rider.IsRiding, Is.True);
            Assert.That(day.RequestOpen(), Is.EqualTo(BuildRefusal.KartInUse));

            input.Press(keyboard.wKey);
            yield return new WaitForSeconds(2f);
            Assert.That(kart.Speed, Is.GreaterThan(3f));
            Assert.That(Vector3.Distance(eyes.position, kart.Seat.position), Is.LessThan(0.01f));
            input.Press(keyboard.dKey);
            yield return new WaitForSeconds(1f);
            Assert.That(Vector3.SignedAngle(Vector3.forward, kart.transform.forward, Vector3.up), Is.GreaterThan(15f), "D steers right.");
            input.Release(keyboard.wKey);
            input.Release(keyboard.dKey);

            yield return Click(keyboard.eKey);
            yield return null;
            Assert.That(rider.IsRiding, Is.False);
            Assert.That(eyes.IsChildOf(builder.transform), Is.True);
            Assert.That(Vector3.Distance(builder.transform.position, kart.transform.position), Is.LessThan(4f));

            builder.GetComponent<FirstPersonController>().enabled = false;
            builder.GetComponent<CharacterController>().enabled = false;
            Assert.That(day.RequestOpen(), Is.EqualTo(BuildRefusal.None));
            yield return null;
            Assert.That(Vector3.Distance(kart.transform.position, parked), Is.LessThan(0.2f), "The kart is off the track before the day opens.");
            yield return Use(kart, kart.transform.position + Vector3.up * 0.3f);
            yield return null;
            Assert.That(rider.IsRiding, Is.False, "By day the track belongs to the customers.");
        }

        [UnityTest]
        public IEnumerator OverturnedKart_ComesBackOnItsWheels()
        {
            var kart = Object.FindFirstObjectByType<RideableKart>();
            kart.GetComponent<Kart>().Teleport(new Vector3(0f, 1f, 0f), Quaternion.Euler(0f, 40f, 180f));
            Time.captureDeltaTime = 0.05f;
            yield return new WaitForSeconds(5f);
            Assert.That(kart.transform.up.y, Is.GreaterThan(0.9f));
        }
    }
}
#endif
