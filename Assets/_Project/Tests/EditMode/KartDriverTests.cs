using System.Collections.Generic;
using NUnit.Framework;
using TrackTycoon.Core.Karts;
using TrackTycoon.Core.Track;
using TrackTycoon.Gameplay.Karts;
using UnityEditor;

namespace TrackTycoon.Tests
{
    public class KartDriverTests
    {
        const float Step = 0.02f;

        KartSettings settings;
        RacingLine line;
        SpeedPlan plan;

        [SetUp]
        public void SetUp()
        {
            settings = AssetDatabase.LoadAssetAtPath<KartSettings>("Assets/_Project/Data/KartSettings.asset");
            // An oval with two 20 m straights.
            var pieces = new List<PlacedTrackPiece> { new PlacedTrackPiece(TrackPieceType.StartLine, new GridCell(0, 0), 0) };
            foreach (TrackPieceType type in new[]
            {
                TrackPieceType.LongStraight, TrackPieceType.LongStraight, TrackPieceType.CornerRight, TrackPieceType.CornerRight,
                TrackPieceType.Straight, TrackPieceType.LongStraight, TrackPieceType.LongStraight, TrackPieceType.CornerRight, TrackPieceType.CornerRight,
            })
            {
                pieces.Add(PlacedTrackPiece.JoinedTo(pieces[pieces.Count - 1].Exit, type));
            }

            TrackReport report = TrackValidator.Validate(pieces);
            Assert.That(report.IsValid, Is.True);
            line = new RacingLine(pieces, report);
            plan = new SpeedPlan(line, settings.Specs, settings.Driver);
        }

        KartDriver NewDriver() => new KartDriver(line, plan, settings.Specs, settings.Driver, 1f, 1f);

        KartMotion StandingAt(float distance, float lateral = 0f) => new KartMotion
        {
            Position = line.PointAt(distance, lateral),
            Forward = line.DirectionAt(distance),
        };

        static readonly TrafficOrder FreeRoad = new TrafficOrder { PaceFactor = 1f, SpeedLimit = float.MaxValue };

        static float SecondsUntil(DriverState state, KartDriver driver, KartMotion motion, TrafficOrder order, bool clearBehind, float limit)
        {
            for (float seconds = 0f; seconds < limit; seconds += Step)
            {
                driver.Observe(motion);
                driver.Drive(motion, order, clearBehind, Step);
                if (driver.State == state)
                {
                    return seconds;
                }
            }

            return float.MaxValue;
        }

        [Test]
        public void StuckKart_ReversesFirst_ThenAsksForRescue()
        {
            KartDriver driver = NewDriver();
            float reversing = SecondsUntil(DriverState.Reversing, driver, StandingAt(1f), FreeRoad, true, 60f);
            float rescue = SecondsUntil(DriverState.NeedsRescue, driver, StandingAt(1f), FreeRoad, true, 60f);
            Assert.That(reversing, Is.LessThan(settings.Driver.StuckSeconds + 0.5f));
            Assert.That(rescue, Is.LessThan(settings.Driver.IdleSeconds + 0.5f));

            driver.OnRescued(5f);
            Assert.That(driver.State, Is.EqualTo(DriverState.Driving));
        }

        [Test]
        public void StuckKart_WithSomethingBehindIt_DoesNotReverse()
        {
            KartDriver driver = NewDriver();
            Assert.That(SecondsUntil(DriverState.Reversing, driver, StandingAt(1f), FreeRoad, false, settings.Driver.StuckSeconds * 0.9f), Is.EqualTo(float.MaxValue));
            Assert.That(SecondsUntil(DriverState.NeedsRescue, driver, StandingAt(1f), FreeRoad, false, 2f), Is.LessThan(2f));
        }

        [Test]
        public void KartWaitingInAQueue_IsNotStuck()
        {
            var queueing = new TrafficOrder { PaceFactor = 1f, SpeedLimit = 0f };
            KartDriver driver = NewDriver();
            float limit = settings.Driver.IdleSeconds * 0.9f;
            Assert.That(SecondsUntil(DriverState.Reversing, driver, StandingAt(1f), queueing, true, limit), Is.EqualTo(float.MaxValue));
            Assert.That(driver.State, Is.EqualTo(DriverState.Driving));
        }

        [Test]
        public void KartThatStaysOffTheRoad_AsksForRescue()
        {
            KartDriver driver = NewDriver();
            float rescue = SecondsUntil(DriverState.NeedsRescue, driver, StandingAt(1f, 3f), FreeRoad, true, 60f);
            Assert.That(rescue, Is.EqualTo(settings.Driver.OffRoadSeconds).Within(0.5f));
        }

        TrafficOrder[] Orders(TrafficDirector traffic, params TrafficState[] karts)
        {
            var orders = new TrafficOrder[karts.Length];
            traffic.Update(karts, orders, Step);
            traffic.Update(karts, orders, Step);
            return orders;
        }

        static TrafficState KartAt(float distance, float speed, float pace) => new TrafficState
        {
            Position = new LinePosition(distance, 0f),
            Speed = speed,
            Pace = pace,
        };

        [Test]
        public void KartBehindAStandingKart_MustStop_ButTheFirstMayGo()
        {
            var traffic = new TrafficDirector(line, settings.Specs, settings.Driver);
            TrafficOrder[] orders = Orders(traffic, KartAt(3f, 0f, 1f), KartAt(1f, 0f, 0.8f));
            Assert.That(orders[1].SpeedLimit, Is.Zero);
            Assert.That(orders[0].SpeedLimit, Is.GreaterThan(settings.Specs.TopSpeed));
        }

        [Test]
        public void FasterKart_PassesOnAStraight_ButNotInACorner()
        {
            float corner = line.StraightAhead(0f) + 4f;
            foreach ((float distance, bool passes) in new[] { (0f, true), (corner, false) })
            {
                var traffic = new TrafficDirector(line, settings.Specs, settings.Driver);
                TrafficOrder[] orders = Orders(traffic, KartAt(distance + 4f, 5f, 0.8f), KartAt(distance, 5f, 1f));
                Assert.That(orders[1].Lane < 0f, Is.EqualTo(passes), $"Passer at {distance}");
                Assert.That(orders[0].Lane > 0f, Is.EqualTo(passes), $"Slower kart at {distance}");
            }
        }

        TrafficDirector TrafficWith(params float[] broken)
        {
            LinePosition[] standing = System.Array.ConvertAll(broken, distance => new LinePosition(distance, settings.Driver.EdgeOffset));
            return new TrafficDirector(line, settings.Specs, settings.Driver, standing);
        }

        [Test]
        public void BrokenKart_IsPassedOnTheLeft_WithoutStopping()
        {
            TrafficDirector traffic = TrafficWith(10f);
            TrafficOrder far = Orders(TrafficWith(line.Length * 0.5f), KartAt(1f, 5f, 1f))[0];
            TrafficOrder near = Orders(traffic, KartAt(6f, 5f, 1f))[0];
            TrafficOrder behind = Orders(traffic, KartAt(9f, 0f, 1f))[0];
            Assert.That(far.Lane, Is.Zero);
            Assert.That(near.Lane, Is.LessThan(0f));
            Assert.That(near.SpeedLimit, Is.LessThan(5f), "It is not beside the broken one yet.");
            Assert.That(behind.SpeedLimit, Is.GreaterThan(0f), "Nobody waits behind it for ever.");
        }

        [Test]
        public void BrokenKart_ComesToRest_OnAFreeStraight()
        {
            float corner = line.StraightAhead(0f) + 3f;
            float first = TrafficWith().RestingPlace(corner);
            Assert.That(line.StraightAhead(first), Is.GreaterThan(0f));
            float second = TrafficWith(first).RestingPlace(corner);
            Assert.That(System.Math.Abs(line.Delta(first, second)), Is.GreaterThan(settings.Specs.Length));
        }

        [Test]
        public void KartThatLeavesTheRace_TakesItsPassWithIt()
        {
            var traffic = new TrafficDirector(line, settings.Specs, settings.Driver);
            Assert.That(Orders(traffic, KartAt(30f, 5f, 0.7f), KartAt(4f, 5f, 0.8f), KartAt(0f, 5f, 1f))[2].Lane, Is.LessThan(0f));
            traffic.Leave(0);
            Assert.That(Orders(traffic, KartAt(4f, 5f, 0.8f), KartAt(0f, 5f, 1f))[1].Lane, Is.LessThan(0f), "The others go on passing.");
            traffic.Leave(0);
            Assert.That(Orders(traffic, KartAt(0f, 5f, 1f))[0].Lane, Is.Zero);
        }

        [Test]
        public void SlowerKart_DoesNotPassAFasterOne()
        {
            var traffic = new TrafficDirector(line, settings.Specs, settings.Driver);
            TrafficOrder[] orders = Orders(traffic, KartAt(4f, 5f, 1f), KartAt(0f, 5f, 0.8f));
            Assert.That(orders[1].Lane, Is.Zero);
        }
    }
}
