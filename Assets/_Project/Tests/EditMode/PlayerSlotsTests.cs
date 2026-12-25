using NUnit.Framework;
using TrackTycoon.Core.Session;

namespace TrackTycoon.Tests
{
    public class PlayerSlotsTests
    {
        [Test]
        public void EveryoneGetsTheLowestFreeNumber()
        {
            var slots = new PlayerSlots(3);
            Assert.That((slots.Join(0), slots.Join(70), slots.Join(5)), Is.EqualTo((0, 1, 2)));
            Assert.That(slots.Leave(70), Is.EqualTo(1));
            Assert.That(slots.Of(70), Is.EqualTo(PlayerSlots.None));
            Assert.That(slots.Join(9), Is.EqualTo(1));
            Assert.That(slots.Of(5), Is.EqualTo(2), "Nobody else's number may change.");
        }

        [Test]
        public void AFullRoom_TakesNobody()
        {
            var slots = new PlayerSlots(2);
            slots.Join(1);
            Assert.That(slots.IsFull, Is.False);
            slots.Join(2);
            Assert.That(slots.IsFull, Is.True);
            Assert.That(slots.Join(3), Is.EqualTo(PlayerSlots.None));
            Assert.That(slots.Join(2), Is.EqualTo(1), "Whoever is in stays in.");
        }

        [Test]
        public void LeavingTwice_ChangesNothing()
        {
            var slots = new PlayerSlots(2);
            slots.Join(1);
            Assert.That(slots.Leave(1), Is.EqualTo(0));
            Assert.That(slots.Leave(1), Is.EqualTo(PlayerSlots.None));
        }
    }
}
