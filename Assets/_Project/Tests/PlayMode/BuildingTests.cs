#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using NUnit.Framework;
using TrackTycoon.Core.Building;
using TrackTycoon.Core.Track;
using TrackTycoon.Gameplay.Building;
using TrackTycoon.Gameplay.Karts;
using TrackTycoon.Gameplay.Track;
using TrackTycoon.Player;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace TrackTycoon.Tests
{
    /// <summary>Builds on the empty lot with nothing but looking, mouse buttons and the R key.</summary>
    public class BuildingTests
    {
        const string ScenePath = "Assets/_Project/Scenes/BuildLot.unity";
        const float EyeHeight = 1.65f;

        static readonly (TrackPieceType Type, GridCell Cell, int Turns)[] SmallestLap =
        {
            (TrackPieceType.StartLine, new GridCell(0, 2), 0),
            (TrackPieceType.CornerRight, new GridCell(0, 3), 0),
            (TrackPieceType.CornerRight, new GridCell(2, 4), 1),
            (TrackPieceType.Straight, new GridCell(3, 2), 2),
            (TrackPieceType.CornerRight, new GridCell(3, 1), 2),
            (TrackPieceType.CornerRight, new GridCell(1, 0), 3),
        };

        readonly InputTestFixture input = new InputTestFixture();
        Keyboard keyboard;
        Mouse mouse;
        Builder builder;
        BuildSite site;
        Transform eyes;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            input.Setup();
            keyboard = InputSystem.AddDevice<Keyboard>();
            mouse = InputSystem.AddDevice<Mouse>();
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath, new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            builder = Object.FindFirstObjectByType<Builder>();
            site = builder.Site;
            eyes = builder.GetComponentInChildren<Camera>().transform;
            // The test stands and looks wherever it needs to; walking has its own test.
            builder.GetComponent<FirstPersonController>().enabled = false;
            builder.GetComponent<CharacterController>().enabled = false;
        }

        [TearDown]
        public void TearDown()
        {
            Time.captureDeltaTime = 0f;
            input.TearDown();
        }

        IEnumerator LookAt(Vector3 target, float standBack)
        {
            Vector3 from = target + Vector3.back * standBack;
            builder.transform.SetPositionAndRotation(new Vector3(from.x, 0f, from.z), Quaternion.identity);
            eyes.position = new Vector3(from.x, EyeHeight, from.z);
            eyes.rotation = Quaternion.LookRotation(target - eyes.position);
            Physics.SyncTransforms();
            yield return null;
        }

        /// <summary>Queued, so that it arrives at the start of the next frame like a real wheel does.</summary>
        IEnumerator Scroll(float amount)
        {
            input.Set(mouse.scroll, new Vector2(0f, amount), queueEventOnly: true);
            yield return null;
            yield return null;
        }

        IEnumerator Click(UnityEngine.InputSystem.Controls.ButtonControl button)
        {
            input.Press(button);
            yield return null;
            input.Release(button);
            yield return null;
        }

        Vector3 MiddleOf(TrackPieceType type, GridCell cell, int turns)
        {
            TrackPoint middle = TrackPoint.CentreOf(cell) + TrackSite.MiddleOf(type).Rotated(turns);
            return site.transform.TransformPoint(new Vector3(middle.X, 0f, middle.Z));
        }

        IEnumerator TakeFromPile(TrackPieceType type)
        {
            TrackPiece top = Object.FindObjectsByType<TrackPiece>(FindObjectsSortMode.None)
                .Where(piece => piece.Type == type && !site.IsFitted(piece))
                .OrderByDescending(piece => piece.transform.position.y)
                .First();
            yield return LookAt(top.transform.TransformPoint(PointOn(type)), 1.2f);
            Assert.That(builder.LookedAtPiece, Is.EqualTo(top));
            yield return Click(mouse.leftButton);
            Assert.That(builder.Carried, Is.EqualTo(top));
        }

        IEnumerator FitAt(TrackPieceType type, GridCell cell, int turns)
        {
            yield return LookAt(MiddleOf(type, cell, turns), 6f);
            for (int i = 0; i < 4 && builder.TargetTurns != turns; i++)
            {
                yield return Click(keyboard.rKey);
            }

            yield return LookAt(MiddleOf(type, cell, turns), 6f);
            Assert.That((builder.TargetCell, builder.TargetTurns), Is.EqualTo((cell, turns)));
            yield return Click(mouse.leftButton);
        }

        IEnumerator BuildSmallestLap()
        {
            foreach ((TrackPieceType type, GridCell cell, int turns) in SmallestLap)
            {
                yield return TakeFromPile(type);
                yield return FitAt(type, cell, turns);
                Assert.That(builder.Carried, Is.Null, $"{type} was not fitted: {builder.TargetRefusal}");
            }
        }

        IEnumerator UseSwitch()
        {
            var lever = Object.FindFirstObjectByType<KartSwitch>();
            yield return LookAt(lever.transform.position + Vector3.up * 0.8f, 1.5f);
            Assert.That(builder.LookedAtSwitch, Is.EqualTo(lever));
            yield return Click(mouse.leftButton);
        }

        int VisibleMarkers() => site.GetComponentsInChildren<Transform>().Count(child => child.name.StartsWith("OpenEndMarker"));

        [UnityTest]
        [Timeout(300000)]
        public IEnumerator EmptyLot_ToLappingKarts_ByHand()
        {
            yield return UseSwitch();
            Assert.That(site.KartsAreDriving, Is.False, "An empty lot must not open.");

            yield return BuildSmallestLap();
            Assert.That(site.Validate().IsValid, Is.True);
            Assert.That(VisibleMarkers(), Is.Zero);

            yield return UseSwitch();
            Assert.That(site.KartsAreDriving, Is.True);
            var fleet = site.GetComponent<KartFleet>();
            Assert.That(fleet.Karts.Count, Is.EqualTo(5));
            Time.captureDeltaTime = 0.1f;
            yield return new WaitForSeconds(60f);
            Time.captureDeltaTime = 0f;
            Assert.That(fleet.Drivers.Min(driver => driver.Laps), Is.GreaterThanOrEqualTo(2));

            // The road is locked while karts drive on it.
            yield return LookAt(MiddleOf(TrackPieceType.Straight, new GridCell(3, 2), 2), 2f);
            yield return Click(mouse.leftButton);
            Assert.That(builder.Carried, Is.Null);

            yield return UseSwitch();
            Assert.That(site.KartsAreDriving, Is.False);
            Assert.That(fleet.Karts, Is.Empty);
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
            Bounds lying = piece.GetComponentInChildren<Renderer>().bounds;
            Assert.That(lying.min.y, Is.EqualTo(0f).Within(0.01f), "It should lie on the ground.");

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

        /// <summary>The middle of a corner's box lies beside its road, so look at the centre line instead.</summary>
        static Vector3 PointOn(TrackPieceType type)
        {
            TrackPoint point = TrackPieceShape.Of(type).PointAt(0.5f);
            return new Vector3(point.X, 0.1f, point.Z);
        }
    }
}
#endif
