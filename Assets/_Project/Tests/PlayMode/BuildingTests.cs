#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using TrackTycoon.Core.Building;
using TrackTycoon.Core.Day;
using TrackTycoon.Core.Track;
using TrackTycoon.Gameplay.Building;
using TrackTycoon.Gameplay.Karts;
using TrackTycoon.Gameplay.Track;
using UnityEngine;
using UnityEngine.TestTools;

namespace TrackTycoon.Tests
{
    public class BuildingTests : LotTest
    {
        [UnityTest]
        [Timeout(300000)]
        public IEnumerator EmptyLot_ToLappingKarts_ByHand()
        {
            yield return UseSwitch();
            Assert.That(day.Phase, Is.EqualTo(DayPhase.Evening), "An empty lot must not open.");

            yield return BuildSmallestLap();
            Assert.That(site.Validate().IsValid, Is.True);
            Assert.That(VisibleMarkers(), Is.Zero);

            yield return UseSwitch();
            yield return null;
            Assert.That(day.Phase, Is.EqualTo(DayPhase.Open));
            var fleet = site.GetComponent<KartFleet>();
            yield return ServeOneCustomer(kart: 0);
            yield return WaitForSession();
            Assert.That(fleet.Karts.Count, Is.EqualTo(1));
            Time.captureDeltaTime = 0.1f;
            float deadline = Time.time + 60f;
            while (fleet.IsOpen && fleet.Drivers.Min(driver => driver.Laps) < 2 && Time.time < deadline)
            {
                yield return null;
            }

            Assert.That(fleet.IsOpen && fleet.Drivers.Min(driver => driver.Laps) >= 2, Is.True, "Every kart laps the track.");
        }

        [UnityTest]
        public IEnumerator FittedPiece_IsTakenOut_AndFittedSomewhereElse()
        {
            yield return BuildSmallestLap();
            yield return LookAt(MiddleOf(TrackPieceType.Straight, new GridCell(3, 2), 2), 2f);
            yield return Click(mouse.leftButton);
            TrackPiece taken = builder.Carried;
            Assert.That(taken, Is.Not.Null);
            yield return null;
            Assert.That(VisibleMarkers(), Is.EqualTo(2), "Both ends of the gap need a marker.");

            yield return FitAt(TrackPieceType.Straight, new GridCell(-3, 6), 1);
            Assert.That(site.IsFitted(taken), Is.True);
            Assert.That((taken.Placement.Cell, taken.Placement.Turns), Is.EqualTo((new GridCell(-3, 6), 1)));
            Assert.That(taken.transform.localScale, Is.EqualTo(Vector3.one));
            Assert.That(VisibleMarkers(), Is.EqualTo(4));
        }

        [UnityTest]
        public IEnumerator ClickingOnAnOccupiedSpot_FitsNothing()
        {
            yield return TakeFromPile(TrackPieceType.LongStraight);
            yield return FitAt(TrackPieceType.LongStraight, new GridCell(0, 2), 0);
            yield return TakeFromPile(TrackPieceType.Straight);
            yield return FitAt(TrackPieceType.Straight, new GridCell(0, 3), 0);
            Assert.That(builder.TargetRefusal, Is.EqualTo(BuildRefusal.Overlap));
            Assert.That(builder.Carried, Is.Not.Null);
        }

        [UnityTest]
        public IEnumerator PieceCanBePutDown_AndPickedUpAgain()
        {
            yield return TakeFromPile(TrackPieceType.WideCorner);
            TrackPiece piece = builder.Carried;
            yield return LookAt(new Vector3(-20f, 0f, -27f), 3f);
            yield return Click(mouse.rightButton);
            Assert.That(builder.Carried, Is.Null);
            Assert.That(piece.transform.position.y, Is.EqualTo(0f).Within(0.01f), "It should lie on the ground.");

            yield return LookAt(piece.transform.TransformPoint(PointOn(piece.Type)), 1.2f);
            yield return Click(mouse.leftButton);
            Assert.That(builder.Carried, Is.EqualTo(piece));
        }

        [UnityTest]
        public IEnumerator Wheel_TurnsBothWays()
        {
            yield return TakeFromPile(TrackPieceType.CornerLeft);
            int start = builder.TargetTurns;
            yield return Scroll(120f);
            Assert.That(builder.TargetTurns, Is.EqualTo((start + 1) % 4));
            yield return Scroll(-120f);
            Assert.That(builder.TargetTurns, Is.EqualTo(start));
        }

        [UnityTest]
        public IEnumerator PiecePutDownOnAPile_LiesOnTop()
        {
            List<TrackPiece> pile = Pile(TrackPieceType.Straight);
            float[] heights = pile.Select(piece => piece.transform.position.y).ToArray();
            float top = heights.Max();
            yield return TakeFromPile(TrackPieceType.CornerRight);
            TrackPiece carried = builder.Carried;
            Vector3 middle = pile[0].transform.TransformPoint(PointOn(TrackPieceType.Straight));
            yield return StandFacing(new Vector3(middle.x, 0f, middle.z), site.Settings.PutDownDistance);
            yield return Click(mouse.rightButton);
            Assert.That(builder.Carried, Is.Null, builder.PutDownRefusal.ToString());
            Assert.That(carried.transform.position.y, Is.GreaterThan(top));
            Assert.That(pile.Select(piece => piece.transform.position.y), Is.EqualTo(heights).Within(0.001f), "The pile must not move.");
        }

        [UnityTest]
        public IEnumerator PieceIsNotPutDown_InsideTheSwitch_OrOnTheRoad()
        {
            yield return TakeFromPile(TrackPieceType.Straight);
            yield return StandFacing(Object.FindFirstObjectByType<KartSwitch>().transform.position, site.Settings.PutDownDistance);
            Assert.That(builder.PutDownRefusal, Is.EqualTo(BuildRefusal.NoRoom));
            yield return Click(mouse.rightButton);
            Assert.That(builder.Carried, Is.Not.Null);

            yield return FitAt(TrackPieceType.Straight, new GridCell(0, 2), 0);
            yield return TakeFromPile(TrackPieceType.WideCorner);
            // The kit's middle is beside the road's cell, but its edge would lie on it.
            Vector3 beside = site.transform.TransformPoint(new Vector3(2.3f, 0f, 8f));
            yield return StandFacing(beside, site.Settings.PutDownDistance);
            Assert.That(builder.PutDownRefusal, Is.EqualTo(BuildRefusal.OnTheRoad));
        }

        [UnityTest]
        public IEnumerator LookingWest_PreviewStillLiesWhereThePlayerLooks()
        {
            yield return TakeFromPile(TrackPieceType.CornerRight);
            Vector3 spot = MiddleOf(TrackPieceType.CornerRight, new GridCell(-2, 5), builder.TargetTurns);
            Vector3 from = spot + Vector3.right * 6f;
            builder.transform.SetPositionAndRotation(new Vector3(from.x, 0f, from.z), Quaternion.Euler(0f, -90f, 0f));
            eyes.position = new Vector3(from.x, EyeHeight, from.z);
            eyes.rotation = Quaternion.LookRotation(spot - eyes.position);
            yield return null;
            Assert.That(builder.TargetCell, Is.EqualTo(new GridCell(-2, 5)));
            yield return Click(mouse.leftButton);
            Assert.That(builder.Carried, Is.Null);
        }

        [UnityTest]
        public IEnumerator FreeCursor_ClicksNothing()
        {
            builder.NeedsLockedCursor = true;
            Cursor.lockState = CursorLockMode.None;
            TrackPiece top = Pile(TrackPieceType.Straight).Last();
            yield return LookAt(top.transform.TransformPoint(PointOn(top.Type)), 1.2f);
            Assert.That(builder.LookedAtPiece, Is.EqualTo(top));
            yield return Click(mouse.leftButton);
            Assert.That(builder.Carried, Is.Null);
        }

        [UnityTest]
        public IEnumerator NobodyFallsOffTheLot()
        {
            var body = builder.GetComponent<CharacterController>();
            Time.captureDeltaTime = 0.02f;
            foreach (Vector3 way in new[] { Vector3.forward, Vector3.back, Vector3.left, Vector3.right })
            {
                builder.transform.position = way * 44f + Vector3.up * 0.1f;
                body.enabled = true;
                for (int i = 0; i < 100; i++)
                {
                    body.Move((way * 6f + Vector3.down * 2f) * 0.02f);
                }

                yield return null;
                Assert.That(builder.transform.position.y, Is.EqualTo(0f).Within(0.2f), way.ToString());
                Assert.That(Vector3.Dot(builder.transform.position, way), Is.InRange(45f, 49f), way.ToString());
                body.enabled = false;
            }
        }

        List<TrackPiece> Pile(TrackPieceType type)
        {
            return Object.FindObjectsByType<TrackPiece>(FindObjectsSortMode.None)
                .Where(piece => piece.Type == type && !site.IsFitted(piece))
                .OrderBy(piece => piece.transform.position.y)
                .ToList();
        }

        IEnumerator StandFacing(Vector3 spot, float distance)
        {
            builder.transform.SetPositionAndRotation(spot + Vector3.back * distance, Quaternion.identity);
            eyes.localPosition = Vector3.up * EyeHeight;
            // Level, so nothing nearby is looked at and only the spot in front of the feet matters.
            eyes.localRotation = Quaternion.identity;
            Physics.SyncTransforms();
            yield return null;
        }
    }
}
#endif
