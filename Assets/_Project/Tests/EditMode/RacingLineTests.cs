using System;
using System.Collections.Generic;
using NUnit.Framework;
using TrackTycoon.Core.Karts;
using TrackTycoon.Core.Track;
using TrackTycoon.Gameplay.Karts;
using UnityEditor;

namespace TrackTycoon.Tests
{
    public class RacingLineTests
    {
        const float Tolerance = 0.01f;

        KartSettings settings;

        [SetUp]
        public void SetUp()
        {
            settings = AssetDatabase.LoadAssetAtPath<KartSettings>("Assets/_Project/Data/KartSettings.asset");
        }

        /// <summary>A lap with left, right and wide corners, some of them driven from exit to entry.</summary>
        static RacingLine MixedLine()
        {
            var pieces = new List<PlacedTrackPiece> { new PlacedTrackPiece(TrackPieceType.StartLine, new GridCell(0, 0), 0) };
            void Add(TrackPieceType type, bool byExit = false)
            {
                PlacedTrackPiece last = pieces[pieces.Count - 1];
                TrackPort open = joinedByExit ? last.Entry : last.Exit;
                pieces.Add(PlacedTrackPiece.JoinedTo(open, type, byExit));
                joinedByExit = byExit;
            }

            joinedByExit = false;
            Add(TrackPieceType.CornerRight);
            Add(TrackPieceType.Straight);
            Add(TrackPieceType.CornerLeft);
            Add(TrackPieceType.CornerRight, byExit: true);
            Add(TrackPieceType.LongStraight);
            Add(TrackPieceType.CornerLeft);
            Add(TrackPieceType.LongStraight);
            Add(TrackPieceType.CornerRight);
            Add(TrackPieceType.CornerLeft);
            Add(TrackPieceType.LongStraight);
            Add(TrackPieceType.CornerLeft);
            Add(TrackPieceType.WideCorner, byExit: true);
            Add(TrackPieceType.Straight);
            Add(TrackPieceType.Straight);
            TrackReport report = TrackValidator.Validate(pieces);
            Assert.That(report.IsValid, Is.True, string.Join("; ", report.Issues));
            return new RacingLine(pieces, report);
        }

        static bool joinedByExit;

        [Test]
        public void Line_HasNoJumps_AndLooksWhereItGoes()
        {
            RacingLine line = MixedLine();
            const float step = 0.1f;
            for (float distance = 0f; distance < line.Length; distance += step)
            {
                TrackPoint here = line.PointAt(distance);
                TrackPoint next = line.PointAt(distance + step);
                Assert.That(here.DistanceTo(next), Is.EqualTo(step).Within(Tolerance), $"Jump at {distance}");
                TrackPoint ahead = here + line.DirectionAt(distance) * step;
                Assert.That(ahead.DistanceTo(next), Is.LessThan(Tolerance), $"Wrong direction at {distance}");
            }
        }

        [Test]
        public void Curvature_MatchesTheTurningDirection()
        {
            RacingLine line = MixedLine();
            const float step = 0.05f;
            for (float distance = 0.2f; distance < line.Length; distance += 0.37f)
            {
                float curvature = line.CurvatureAt(distance);
                if (Math.Abs(curvature - line.CurvatureAt(distance + step)) > 0.0001f)
                {
                    continue;
                }

                TrackPoint a = line.DirectionAt(distance);
                TrackPoint b = line.DirectionAt(distance + step);
                float turnedRight = a.Z * b.X - a.X * b.Z;
                Assert.That(turnedRight / step, Is.EqualTo(curvature).Within(0.01f), $"At {distance}");
            }
        }

        [Test]
        public void Locate_FindsThePlaceAndTheSide()
        {
            RacingLine line = MixedLine();
            for (float distance = 0f; distance < line.Length; distance += 0.7f)
            {
                foreach (float lateral in new[] { -1.5f, 0f, 1.5f })
                {
                    LinePosition found = line.Locate(line.PointAt(distance, lateral), distance - 2f);
                    Assert.That(line.Delta(distance, found.Distance), Is.EqualTo(0f).Within(0.05f), $"At {distance}, {lateral}");
                    Assert.That(found.Lateral, Is.EqualTo(lateral).Within(0.05f), $"At {distance}, {lateral}");
                }
            }
        }

        [Test]
        public void Distances_WrapAroundTheStartLine()
        {
            RacingLine line = MixedLine();
            Assert.That(line.Wrap(-1f), Is.EqualTo(line.Length - 1f).Within(Tolerance));
            Assert.That(line.Ahead(line.Length - 2f, 3f), Is.EqualTo(5f).Within(Tolerance));
            Assert.That(line.Delta(3f, line.Length - 2f), Is.EqualTo(-5f).Within(Tolerance));
            Assert.That(line.StraightAhead(line.Length - 3f), Is.EqualTo(7f).Within(Tolerance));
        }

        [Test]
        public void SpeedPlan_IsSlowEnoughForCorners_AndLeavesRoomToBrake()
        {
            RacingLine line = MixedLine();
            var plan = new SpeedPlan(line, settings.Specs, settings.Driver);
            const float step = 0.25f;
            for (float distance = 0f; distance < line.Length; distance += step)
            {
                float speed = plan.SpeedAt(distance);
                float next = plan.SpeedAt(distance + step);
                Assert.That(speed, Is.GreaterThan(1f).And.LessThanOrEqualTo(settings.Specs.TopSpeed));
                Assert.That(speed * speed * Math.Abs(line.CurvatureAt(distance)), Is.LessThan(settings.Specs.Grip), $"Too fast at {distance}");
                float braking = (speed * speed - next * next) / (2f * step);
                Assert.That(braking, Is.LessThan(settings.Specs.Braking), $"Braking too hard at {distance}");
            }
        }

        [Test]
        public void OpenTrack_HasNoRacingLine()
        {
            var pieces = new List<PlacedTrackPiece> { new PlacedTrackPiece(TrackPieceType.StartLine, new GridCell(0, 0), 0) };
            Assert.Throws<ArgumentException>(() => new RacingLine(pieces, TrackValidator.Validate(pieces)));
        }
    }
}
