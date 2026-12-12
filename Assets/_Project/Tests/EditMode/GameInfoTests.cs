using NUnit.Framework;
using TrackTycoon.Core;

namespace TrackTycoon.Tests
{
    public class GameInfoTests
    {
        [Test]
        public void Title_IsSetAndTrimmed()
        {
            Assert.That(GameInfo.Title, Is.Not.Empty);
            Assert.That(GameInfo.Title, Is.EqualTo(GameInfo.Title.Trim()));
        }
    }
}
