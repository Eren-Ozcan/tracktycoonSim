using NUnit.Framework;
using TrackTycoon.Core.Session;

namespace TrackTycoon.Tests
{
    public class RoomAddressTests
    {
        [TestCase("192.168.1.20", "192.168.1.20", 7777)]
        [TestCase("  10.0.0.5:9000 ", "10.0.0.5", 9000)]
        [TestCase("127.0.0.001", "127.0.0.1", 7777)]
        public void Address_IsUnderstood(string text, string address, int port)
        {
            Assert.That(RoomAddress.TryParse(text, 7777, out string found, out ushort foundPort), Is.True);
            Assert.That((found, (int)foundPort), Is.EqualTo((address, port)));
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("friend")]
        [TestCase("192.168.1")]
        [TestCase("192.168.1.256")]
        [TestCase("192.168.1.-2")]
        [TestCase("192.168.1.2.3")]
        [TestCase("192.168.1.2:")]
        [TestCase("192.168.1.2:0")]
        [TestCase("192.168.1.2:70000")]
        [TestCase("192.168.1.2:80:80")]
        public void AnythingElse_IsRefused(string text) => Assert.That(RoomAddress.TryParse(text, 7777, out _, out _), Is.False);
    }
}
