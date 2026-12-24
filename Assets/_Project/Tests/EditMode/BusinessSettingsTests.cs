using NUnit.Framework;
using TrackTycoon.Core.Business;
using TrackTycoon.Gameplay.Business;
using UnityEditor;

namespace TrackTycoon.Tests
{
    /// <summary>What has to hold in the asset, whatever the numbers are balanced to.</summary>
    public class BusinessSettingsTests
    {
        static BusinessTuning Tuning => AssetDatabase.LoadAssetAtPath<BusinessSettings>("Assets/_Project/Data/BusinessSettings.asset").Tuning;

        [Test]
        public void Ticket_PaysForTheFuel()
        {
            Assert.That(Tuning.FuelPrice, Is.LessThanOrEqualTo(Tuning.TicketPrice));
        }

        [Test]
        public void Waiting_CanSpoilTheBestTrack([Values] CustomerType type)
        {
            CustomerTaste taste = Tuning.TasteOf(type);
            var best = new TrackCharacter(taste.IdealDifficulty, 1f);
            Assert.That(Verdict.Of(taste, best, 0f, Tuning.HappyFrom).IsHappy, Is.True);
            Assert.That(Verdict.Of(taste, best, 2f * taste.PatienceSeconds, Tuning.HappyFrom).Complaint, Is.EqualTo(Complaint.WaitedTooLong));
        }

        [Test]
        public void Session_LeavesTimeToGetIn()
        {
            Assert.That(Tuning.BoardSeconds, Is.GreaterThan(0f).And.LessThan(Tuning.GatherSeconds));
        }
    }
}
