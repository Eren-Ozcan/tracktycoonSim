using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using TrackTycoon.Core.Business;

namespace TrackTycoon.Tests
{
    public class LabelStackTests
    {
        const float Gap = 0.05f;
        const float Most = 3f;

        static Label At(float right, float ahead) => new Label { Right = right, Up = 0.5f, Ahead = ahead, HalfWidth = 0.6f, HalfHeight = 0.15f };

        static bool Covers(Label a, float liftA, Label b, float liftB)
        {
            return a.Right / a.Ahead - a.HalfWidth / a.Ahead < b.Right / b.Ahead + b.HalfWidth / b.Ahead
                && b.Right / b.Ahead - b.HalfWidth / b.Ahead < a.Right / a.Ahead + a.HalfWidth / a.Ahead
                && (a.Up + liftA - a.HalfHeight) / a.Ahead < (b.Up + liftB + b.HalfHeight) / b.Ahead
                && (b.Up + liftB - b.HalfHeight) / b.Ahead < (a.Up + liftA + a.HalfHeight) / a.Ahead;
        }

        [Test]
        public void LabelsThatDoNotTouch_StayWhereTheyAre()
        {
            Assert.That(LabelStack.Lifts(new[] { At(-1f, 5f), At(1f, 5f) }, Gap, Most), Is.All.Zero);
            Assert.That(LabelStack.Lifts(new Label[0], Gap, Most), Is.Empty);
        }

        [Test]
        public void InAGroup_TheNearestStays_AndNobodyIsCovered()
        {
            Label[] group = { At(0.2f, 7f), At(0f, 5f), At(-0.3f, 6f), At(0.1f, 9f) };
            float[] lifts = LabelStack.Lifts(group, Gap, Most);
            Assert.That(lifts[1], Is.Zero);
            Assert.That(new[] { lifts[0], lifts[2], lifts[3] }, Is.All.GreaterThan(0f));
            for (int i = 0; i < group.Length; i++)
            {
                for (int j = i + 1; j < group.Length; j++)
                {
                    Assert.That(Covers(group[i], lifts[i], group[j], lifts[j]), Is.False, $"{i} and {j}");
                }
            }
        }

        [Test]
        public void NobodyRisesOutOfSight_AndWhoeverIsBehindTheCameraDoesNotCount()
        {
            List<Label> crowd = Enumerable.Range(0, 30).Select(i => At(0f, 5f + i * 0.1f)).ToList();
            crowd.Add(At(0f, -2f));
            float[] lifts = LabelStack.Lifts(crowd, Gap, Most);
            Assert.That(lifts.Max(), Is.EqualTo(Most));
            Assert.That(lifts.Last(), Is.Zero);
        }
    }
}
