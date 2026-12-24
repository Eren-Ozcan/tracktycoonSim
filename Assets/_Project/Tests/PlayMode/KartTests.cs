#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using TrackTycoon.Core.Karts;
using TrackTycoon.Core.Track;
using TrackTycoon.Gameplay.Karts;
using TrackTycoon.Gameplay.Track;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace TrackTycoon.Tests
{
    /// <summary>Real karts with real physics on the test tracks, with game time running as fast as the computer can.</summary>
    public class KartTests
    {
        const string ScenePath = "Assets/_Project/Scenes/KartTracks.unity";
        const float FrameSeconds = 0.5f;
        const float KartHalfWidth = 0.6f;

        // The scene has a player whose actions connect to the devices of the moment. Without this, they stay
        // connected to the real mouse, and every later test that clicks with a test mouse takes nothing.
        readonly InputTestFixture input = new InputTestFixture();
        float normalMaximumDelta;
        KartFleet[] fleets;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            input.Setup();
            normalMaximumDelta = Time.maximumDeltaTime;
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath, new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            fleets = Object.FindObjectsByType<KartFleet>(FindObjectsSortMode.None).OrderBy(fleet => fleet.name).ToArray();
            Assert.That(fleets.Length, Is.EqualTo(5));
            Time.maximumDeltaTime = FrameSeconds;
            Time.captureDeltaTime = FrameSeconds;
        }

        [TearDown]
        public void TearDown()
        {
            Time.captureDeltaTime = 0f;
            Time.maximumDeltaTime = normalMaximumDelta;
            input.TearDown();
        }

        [UnityTest]
        [Timeout(600000)]
        public IEnumerator OneKart_DrivesTenLaps_OnEveryTestTrack()
        {
            foreach (KartFleet fleet in fleets)
            {
                Assert.That(fleet.Open(1), Is.True, fleet.name);
            }

            var widest = new float[fleets.Length];
            float started = Time.time;
            while (Time.time - started < 900f && fleets.Any(fleet => fleet.Drivers[0].Laps < 10))
            {
                yield return new WaitForFixedUpdate();
                for (int i = 0; i < fleets.Length; i++)
                {
                    widest[i] = Mathf.Max(widest[i], Mathf.Abs(fleets[i].Drivers[0].Position.Lateral));
                }
            }

            for (int i = 0; i < fleets.Length; i++)
            {
                Debug.Log($"KART one: {fleets[i].name}: length={fleets[i].Line.Length:0} laps={fleets[i].Drivers[0].Laps} rescues={fleets[i].Rescues} widest={widest[i]:0.00} seconds={Time.time - started:0}");
            }

            for (int i = 0; i < fleets.Length; i++)
            {
                Assert.That(fleets[i].Drivers[0].Laps, Is.GreaterThanOrEqualTo(10), fleets[i].name);
                Assert.That(fleets[i].Rescues, Is.Zero, $"{fleets[i].name}: the kart had to be put back.");
                Assert.That(widest[i] + KartHalfWidth, Is.LessThan(TrackGrid.RoadWidth * 0.5f), $"{fleets[i].name}: the kart left the road.");
            }
        }

        [UnityTest]
        [Timeout(600000)]
        public IEnumerator FiveKarts_NeverLockUp_OnEveryTestTrack()
        {
            foreach (KartFleet fleet in fleets)
            {
                fleet.Open(5);
            }

            yield return DriveAndCheck(fleets, 1200f, 60f);
            Assert.That(fleets.Sum(fleet => fleet.CompletedPasses), Is.GreaterThan(0), "Nobody ever passed anybody.");
        }

        [UnityTest]
        [Timeout(600000)]
        public IEnumerator FiveKarts_NeverLockUp_OnRandomTracks()
        {
            const int trackCount = 20;
            const float spacing = 90f;
            KartFleet template = fleets[0];
            Dictionary<TrackPieceType, TrackPiece> pieces = fleets
                .SelectMany(fleet => fleet.GetComponent<TrackLayout>().GetPieces())
                .GroupBy(piece => piece.Type)
                .ToDictionary(group => group.Key, group => group.First());

            var random = new KartFleet[trackCount];
            int seed = 1;
            for (int i = 0; i < trackCount; i++)
            {
                List<PlacedTrackPiece> lap = RandomTracks.Create(ref seed);
                KartFleet fleet = Object.Instantiate(template);
                fleet.name = $"Random {seed - 1}";
                foreach (Transform child in fleet.transform.Cast<Transform>().ToList())
                {
                    Object.DestroyImmediate(child.gameObject);
                }

                // Turned layouts check that karts drive in the track's own space.
                fleet.transform.SetPositionAndRotation(new Vector3(200f + i % 5 * spacing, 0f, i / 5 * spacing), Quaternion.Euler(0f, i * 25f, 0f));
                foreach (PlacedTrackPiece placed in lap)
                {
                    Object.Instantiate(pieces[placed.Type], fleet.transform).Place(placed.Cell, placed.Turns);
                }

                random[i] = fleet;
            }

            foreach (KartFleet fleet in fleets)
            {
                fleet.Close();
            }

            Physics.SyncTransforms();
            foreach (KartFleet fleet in random)
            {
                Assert.That(fleet.Open(5), Is.True, fleet.name);
            }

            yield return DriveAndCheck(random, 300f, 90f);
        }

        [UnityTest]
        [Timeout(120000)]
        public IEnumerator KartTurnedAround_FindsTheRoadAgain()
        {
            KartFleet fleet = fleets[1];
            fleet.Open(1);
            yield return new WaitForSeconds(4f);
            Kart kart = fleet.Karts[0];
            // Half off the road, facing backwards.
            kart.Teleport(kart.Position + kart.transform.right * 1.8f, kart.transform.rotation * Quaternion.Euler(0f, 170f, 0f));

            yield return ExpectAnotherLap(fleet, 60f);
        }

        [UnityTest]
        [Timeout(120000)]
        public IEnumerator KartOnItsSide_IsPutBackOnTheRoad()
        {
            KartFleet fleet = fleets[1];
            fleet.Open(1);
            yield return new WaitForSeconds(4f);
            Kart kart = fleet.Karts[0];
            kart.Teleport(kart.Position + kart.transform.right * 4f + Vector3.up, kart.transform.rotation * Quaternion.Euler(0f, 0f, 180f));

            yield return ExpectAnotherLap(fleet, 60f);
            Assert.That(fleet.Rescues, Is.GreaterThan(0));
        }

        [UnityTest]
        [Timeout(120000)]
        public IEnumerator BlockedRoad_HoldsKarts_OnlyUntilItIsClear()
        {
            KartFleet fleet = fleets[1];
            fleet.Open(5);
            yield return new WaitForSeconds(4f);
            GameObject wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            TrackPoint middle = fleet.Line.PointAt(fleet.Line.Length * 0.5f);
            wall.transform.position = fleet.transform.TransformPoint(new Vector3(middle.X, 0.5f, middle.Z));
            wall.transform.localScale = new Vector3(6f, 1f, 6f);
            yield return new WaitForSeconds(60f);
            Object.Destroy(wall);

            yield return ExpectAnotherLap(fleet, 90f);
        }

        static IEnumerator ExpectAnotherLap(KartFleet fleet, float seconds)
        {
            float[] before = fleet.Drivers.Select(driver => driver.Travelled).ToArray();
            yield return new WaitForSeconds(seconds);
            for (int i = 0; i < before.Length; i++)
            {
                Assert.That(fleet.Drivers[i].Travelled - before[i], Is.GreaterThan(fleet.Line.Length), $"{fleet.name}, kart {i + 1} did not get going again. State {fleet.Drivers[i].State}");
            }
        }

        /// <summary>Every kart must complete at least one lap in every window of time.</summary>
        static IEnumerator DriveAndCheck(KartFleet[] fleets, float seconds, float window)
        {
            float started = Time.time;
            var problems = new List<string>();
            while (Time.time - started < seconds)
            {
                float[][] before = fleets.Select(fleet => fleet.Drivers.Select(driver => driver.Travelled).ToArray()).ToArray();
                yield return new WaitForSeconds(window);
                for (int f = 0; f < fleets.Length; f++)
                {
                    for (int k = 0; k < before[f].Length; k++)
                    {
                        float driven = fleets[f].Drivers[k].Travelled - before[f][k];
                        if (driven < fleets[f].Line.Length)
                        {
                            problems.Add($"{fleets[f].name}, kart {k + 1}: only {driven:0} m of {fleets[f].Line.Length:0} m in the {window:0} s before {Time.time - started:0}");
                        }
                    }
                }
            }

            foreach (KartFleet fleet in fleets)
            {
                Debug.Log($"KART five: {fleet.name}: length={fleet.Line.Length:0} laps={string.Join("/", fleet.Drivers.Select(driver => driver.Laps))} rescues={fleet.Rescues} passes={fleet.CompletedPasses}");
            }

            Assert.That(problems, Is.Empty, string.Join("\n", problems.Take(20)));
        }
    }
}
#endif
