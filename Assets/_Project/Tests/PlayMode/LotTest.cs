#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using NUnit.Framework;
using TrackTycoon.Core.Building;
using TrackTycoon.Core.Business;
using TrackTycoon.Core.Track;
using TrackTycoon.Core.Workshop;
using TrackTycoon.Gameplay;
using TrackTycoon.Gameplay.Building;
using TrackTycoon.Gameplay.Business;
using TrackTycoon.Gameplay.Day;
using TrackTycoon.Gameplay.Karts;
using TrackTycoon.Gameplay.Session;
using TrackTycoon.Gameplay.Track;
using TrackTycoon.Gameplay.Workshop;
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
        protected virtual string ScenePath => "Assets/_Project/Scenes/BuildLot.unity";
        protected const float EyeHeight = 1.65f;

        /// <summary>How long it may take until the player stands on the lot.</summary>
        protected virtual float SecondsToOpen => 5f;

        /// <summary>Game time per frame while a test waits for something; 0 waits in real time.</summary>
        protected virtual float FastForward => 0.1f;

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
        protected LotSession session;
        protected Builder builder;
        protected BuildSite site;
        protected DayManager day;
        protected LotBusiness business;
        protected Transform eyes;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            input.Setup();
            keyboard = InputSystem.AddDevice<Keyboard>();
            mouse = InputSystem.AddDevice<Mouse>();
            yield return LoadLot();
        }

        protected IEnumerator LoadLot()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath, new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            // The player comes in when the lot has opened as a room.
            float deadline = Time.realtimeSinceStartup + SecondsToOpen;
            while (LotPlayer.Local == null && Time.realtimeSinceStartup < deadline)
            {
                yield return null;
            }

            Assert.That(LotPlayer.Local != null, Is.True, "Nobody came onto the lot.");
            session = Object.FindFirstObjectByType<LotSession>();
            builder = LotPlayer.Local.Builder;
            site = builder.Site;
            day = site.GetComponent<DayManager>();
            business = day.Business;
            // The same crashes in every run.
            day.Workshop.Reseed(1);
            // A batch run has no window to lock the cursor to.
            builder.NeedsLockedCursor = false;
            eyes = builder.GetComponentInChildren<Camera>().transform;
            // The test stands and looks wherever it needs to; walking has its own test.
            builder.GetComponent<FirstPersonController>().enabled = false;
            builder.GetComponent<CharacterController>().enabled = false;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Time.captureDeltaTime = 0f;
            // The network outlives its scene, so the next test would find this one's room.
            if (session != null)
            {
                session.Close();
                yield return null;
            }

            input.TearDown();
        }

        /// <summary>Runs after every step and every click. For a player who joined, who has to wait for the host.</summary>
        protected virtual IEnumerator Settle()
        {
            yield break;
        }

        protected IEnumerator LookAt(Vector3 target, float standBack)
        {
            Vector3 from = target + Vector3.back * standBack;
            builder.transform.SetPositionAndRotation(new Vector3(from.x, 0f, from.z), Quaternion.identity);
            eyes.position = new Vector3(from.x, EyeHeight, from.z);
            eyes.rotation = Quaternion.LookRotation(target - eyes.position);
            Physics.SyncTransforms();
            yield return null;
            yield return Settle();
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
            yield return Settle();
        }

        protected Vector3 MiddleOf(TrackPieceType type, GridCell cell, int turns)
        {
            TrackPoint middle = TrackPoint.CentreOf(cell) + TrackSite.MiddleOf(type).Rotated(turns);
            return site.transform.TransformPoint(new Vector3(middle.X, 0f, middle.Z));
        }

        /// <summary>For the message of a failed test: what the hands know, and what really lies ahead.</summary>
        string WhatThePlayerSees()
        {
            RaycastHit[] hits = Physics.RaycastAll(eyes.position, eyes.forward, site.Settings.TakeReach, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            string ahead = string.Join(", ", hits.OrderBy(hit => hit.distance).Select(hit => $"{hit.collider.transform.parent?.name}/{hit.collider.name} at {hit.distance:0.00} m"));
            return $"carried: {builder.Carried}, usable: {builder.LookedAtUsable}, hands on: {builder.isActiveAndEnabled}, frame {Time.frameCount}, eyes {eyes.position} looking {eyes.forward}, ahead: [{ahead}]";
        }

        protected IEnumerator TakeFromPile(TrackPieceType type)
        {
            TrackPiece top = Object.FindObjectsByType<TrackPiece>(FindObjectsSortMode.None)
                .Where(piece => piece.Type == type && !site.IsFitted(piece))
                .OrderByDescending(piece => piece.transform.position.y)
                .First();
            yield return LookAt(top.transform.TransformPoint(PointOn(type)), 1.2f);
            Assert.That(builder.LookedAtPiece, Is.EqualTo(top), WhatThePlayerSees());
            yield return Click(mouse.leftButton);
            Assert.That(builder.Carried, Is.EqualTo(top), $"The click took nothing. {WhatThePlayerSees()}");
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

        /// <summary>Waits for a customer, sells the ticket at the booth and hands over a kart, all by clicking.</summary>
        protected IEnumerator ServeOneCustomer(int kart)
        {
            Time.captureDeltaTime = FastForward;
            float deadline = Time.time + 60f;
            while (business.CanSellTicket() != BuildRefusal.None && Time.time < deadline)
            {
                yield return null;
            }

            Time.captureDeltaTime = 0f;
            var booth = Object.FindFirstObjectByType<TicketBooth>();
            yield return Use(booth, booth.transform.position + Vector3.up);
            Assert.That(business.In(CustomerState.HasTicket).Count(), Is.EqualTo(1));
            ParkedKart parked = Object.FindObjectsByType<ParkedKart>(FindObjectsSortMode.None).First(candidate => candidate.Number == kart);
            yield return Use(parked, parked.transform.position + Vector3.up * 0.3f);
            Assert.That(business.In(CustomerState.Seated).Count(), Is.EqualTo(1));
        }

        protected IEnumerator WaitForSession()
        {
            var fleet = site.GetComponent<KartFleet>();
            Time.captureDeltaTime = FastForward;
            float deadline = Time.time + 60f;
            while (!fleet.IsOpen && Time.time < deadline)
            {
                yield return null;
            }

            Time.captureDeltaTime = 0f;
            Assert.That(fleet.IsOpen, Is.True, "The session never started.");
        }

        /// <summary>Puts the first karts of the lot into this state, as if they had been driven. Only for the host.</summary>
        protected void SetKarts(params KartRecord[] states)
        {
            KartRecord[] karts = day.Workshop.Karts.ToArray();
            states.CopyTo(karts, 0);
            day.Workshop.Mirror(karts, day.Workshop.DescribeTools().ToArray());
        }

        /// <summary>A kart that broke down on an earlier lap and stands at the edge of the road. Only for the host.</summary>
        protected IEnumerator Strand(int kart, float distance)
        {
            KartRecord[] karts = day.Workshop.Karts.ToArray();
            karts[kart].Place = KartPlace.Stranded;
            karts[kart].Damage = 1f;
            day.Workshop.Mirror(karts, day.Workshop.DescribeTools().ToArray());
            Assert.That(day.Fleet.PrepareTrack(), Is.True);
            day.Fleet.LeaveAtEdge(kart, day.Fleet.RestingPlace(distance));
            yield return null;
        }

        protected ToolHook HookOf(ToolKind kind) => session.Usables.OfType<ToolHook>().Single(hook => hook.Kind == kind);

        /// <summary>In steps, because a kart on the rope has to follow.</summary>
        protected IEnumerator Walk(Vector3 end)
        {
            Vector3 start = builder.transform.position;
            int steps = Mathf.CeilToInt(Vector3.Distance(start, end) / 0.5f);
            for (int i = 1; i <= steps; i++)
            {
                builder.transform.position = Vector3.Lerp(start, new Vector3(end.x, start.y, end.z), i / (float)steps);
                yield return null;
            }

            yield return Settle();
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
