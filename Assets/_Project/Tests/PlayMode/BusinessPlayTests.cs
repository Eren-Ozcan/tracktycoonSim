#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using NUnit.Framework;
using TrackTycoon.Core.Building;
using TrackTycoon.Core.Business;
using TrackTycoon.Core.Day;
using TrackTycoon.Gameplay.Business;
using UnityEngine;
using UnityEngine.TestTools;

namespace TrackTycoon.Tests
{
    public class BusinessPlayTests : LotTest
    {
        [UnityTest]
        [Timeout(600000)]
        public IEnumerator Customer_IsServedByHand_AndTheBoardShowsTheDay()
        {
            BusinessTuning prices = business.Tuning;
            var board = Object.FindFirstObjectByType<DayBoard>();
            yield return BuildSmallestLap();
            yield return UseSwitch();
            yield return ServeOneCustomer(kart: 0);
            Assert.That(business.Money, Is.EqualTo(prices.StartMoney + prices.TicketPrice));
            Customer customer = business.In(CustomerState.Seated).Single();
            yield return WaitForSession();
            Assert.That(business.Money, Is.EqualTo(prices.StartMoney + prices.TicketPrice - prices.FuelPrice));
            yield return null;
            Assert.That(ShownKarts(), Is.EqualTo(prices.StartKarts - 1), "One is out on the track.");

            // Nobody else is served, so whoever holds no ticket goes home.
            yield return UseSwitch();
            Time.captureDeltaTime = 0.1f;
            float deadline = Time.time + 300f;
            while (day.Phase != DayPhase.Evening && Time.time < deadline)
            {
                yield return null;
            }

            Assert.That(day.Phase, Is.EqualTo(DayPhase.Evening));
            yield return null;
            Assert.That(customer.State, Is.EqualTo(CustomerState.Leaving));
            Complaint expected = customer.Type == CustomerType.Family ? Complaint.None : Complaint.TooEasy;
            Assert.That(customer.Verdict.Value.Complaint, Is.EqualTo(expected), "The smallest lap is for families.");
            Assert.That(ShownKarts(), Is.EqualTo(prices.StartKarts));
            Assert.That(business.LastDay.Net, Is.EqualTo(prices.TicketPrice - prices.FuelPrice));
            Assert.That(board.Text, Does.Contain("1. GÜN").And.Contain($"+{prices.TicketPrice}"));

            deadline = Time.time + 90f;
            while (Object.FindObjectsByType<CustomerFigure>(FindObjectsSortMode.None).Length > 0 && Time.time < deadline)
            {
                yield return null;
            }

            Assert.That(Object.FindObjectsByType<CustomerFigure>(FindObjectsSortMode.None), Is.Empty, "Everybody goes home.");
        }

        [UnityTest]
        public IEnumerator Kart_CannotBeBought_WithoutTheMoney()
        {
            var offer = Object.FindFirstObjectByType<KartOffer>();
            yield return Use(offer, offer.transform.position + Vector3.up);
            Assert.That(business.CanBuyKart(), Is.EqualTo(BuildRefusal.NotEnoughMoney));
            Assert.That((business.Money, business.Karts), Is.EqualTo((business.Tuning.StartMoney, business.Tuning.StartKarts)));
        }

        [UnityTest]
        [Timeout(300000)]
        public IEnumerator BoughtKart_ComesInTheEvening()
        {
            BusinessTuning prices = business.Tuning;
            int usualPrice = prices.KartPrice;
            try
            {
                prices.KartPrice = 100;
                yield return BuildSmallestLap();
                var offer = Object.FindFirstObjectByType<KartOffer>();
                for (int i = 0; i < 3; i++)
                {
                    yield return Use(offer, offer.transform.position + Vector3.up);
                }

                int room = prices.MaxKarts - prices.StartKarts;
                Assert.That((business.KartsOrdered, business.Money), Is.EqualTo((room, prices.StartMoney - room * 100)), "No more than there is room for.");
                Assert.That(ShownKarts(), Is.EqualTo(prices.StartKarts));
                yield return UseSwitch();
                yield return UseSwitch();
                yield return null;
                yield return null;
                Assert.That(day.Phase, Is.EqualTo(DayPhase.Evening));
                Assert.That((business.Karts, ShownKarts()), Is.EqualTo((prices.MaxKarts, prices.MaxKarts)));
            }
            finally
            {
                prices.KartPrice = usualPrice;
            }
        }

        static int ShownKarts() => Object.FindObjectsByType<ParkedKart>(FindObjectsSortMode.None).Length;
    }
}
#endif
