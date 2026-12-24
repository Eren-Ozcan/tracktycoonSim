#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using NUnit.Framework;
using TrackTycoon.Core.Building;
using TrackTycoon.Core.Track;
using TrackTycoon.Gameplay;
using TrackTycoon.Gameplay.Building;
using TrackTycoon.Gameplay.Day;
using TrackTycoon.Gameplay.Track;
using TrackTycoon.Player;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace TrackTycoon.Tests
{
    /// <summary>A player on the empty lot who does everything by looking, clicking and pressing keys.</summary>
    public abstract class LotTest
    {
        const string ScenePath = "Assets/_Project/Scenes/BuildLot.unity";
        protected const float EyeHeight = 1.65f;

        static readonly (TrackPieceType Type, GridCell Cell, int Turns)[] SmallestLap =
        {
            (TrackPieceType.StartLine, new GridCell(0, 2), 0),
            (TrackPieceType.CornerRight, new GridCell(0, 3), 0),
            (TrackPieceType.CornerRight, new GridCell(2, 4), 1),
            (TrackPieceType.Straight, new GridCell(3, 2), 2),
            (TrackPieceType.CornerRight, new GridCell(3, 1), 2),
            (TrackPieceType.CornerRight, new GridCell(1, 0), 3),
        };

        protected readonly InputTestFixture input = new InputTestFixture();
        protected Keyboard keyboard;
        protected Mouse mouse;
        protected Builder builder;
        protected BuildSite site;
        protected DayManager day;
        protected Transform eyes;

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
            day = site.GetComponent<DayManager>();
            // A batch run has no window to lock the cursor to.
            builder.NeedsLockedCursor = false;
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

        protected IEnumerator LookAt(Vector3 target, float standBack)
        {
            Vector3 from = target + Vector3.back * standBack;
            builder.transform.SetPositionAndRotation(new Vector3(from.x, 0f, from.z), Quaternion.identity);
            eyes.position = new Vector3(from.x, EyeHeight, from.z);
            eyes.rotation = Quaternion.LookRotation(target - eyes.position);
            Physics.SyncTransforms();
            yield return null;
        }

        /// <summary>Queued, so that it arrives at the start of the next frame like a real wheel does.</summary>
        protected IEnumerator Scroll(float amount)
        {
            input.Set(mouse.scroll, new Vector2(0f, amount), queueEventOnly: true);
            yield return null;
            yield return null;
        }

        protected IEnumerator Click(UnityEngine.InputSystem.Controls.ButtonControl button)
        {
            input.Press(button);
            yield return null;
            input.Release(button);
            yield return null;
        }

        protected Vector3 MiddleOf(TrackPieceType type, GridCell cell, int turns)
        {
            TrackPoint middle = TrackPoint.CentreOf(cell) + TrackSite.MiddleOf(type).Rotated(turns);
            return site.transform.TransformPoint(new Vector3(middle.X, 0f, middle.Z));
        }

        protected IEnumerator TakeFromPile(TrackPieceType type)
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

        protected IEnumerator FitAt(TrackPieceType type, GridCell cell, int turns)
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

        protected IEnumerator BuildSmallestLap()
        {
            foreach ((TrackPieceType type, GridCell cell, int turns) in SmallestLap)
            {
                yield return TakeFromPile(type);
                yield return FitAt(type, cell, turns);
                Assert.That(builder.Carried, Is.Null, $"{type} was not fitted: {builder.TargetRefusal}");
            }
        }

        protected IEnumerator Use(Usable thing, Vector3 at)
        {
            yield return LookAt(at, 1.5f);
            Assert.That(builder.LookedAtUsable, Is.EqualTo(thing));
            yield return Click(mouse.leftButton);
        }

        protected IEnumerator UseSwitch()
        {
            var lever = Object.FindFirstObjectByType<KartSwitch>();
            yield return Use(lever, lever.transform.position + Vector3.up * 0.8f);
        }

        protected int VisibleMarkers() => site.GetComponentsInChildren<Transform>().Count(child => child.name.StartsWith("OpenEndMarker"));

        /// <summary>The middle of a corner's box lies beside its road, so look at the centre line instead.</summary>
        protected static Vector3 PointOn(TrackPieceType type)
        {
            TrackPoint point = TrackPieceShape.Of(type).PointAt(0.5f);
            return new Vector3(point.X, 0.1f, point.Z);
        }
    }
}
#endif
