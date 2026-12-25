#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using TrackTycoon.Core.Karts;
using TrackTycoon.Core.Track;
using TrackTycoon.Core.Workshop;
using TrackTycoon.Gameplay.Building;
using TrackTycoon.Gameplay.Karts;
using TrackTycoon.Gameplay.Track;
using TrackTycoon.Gameplay.Workshop;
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
            KartFleet[] random = LayRandomTracks();
            foreach (KartFleet fleet in random)
            {
                Assert.That(fleet.Open(5), Is.True, fleet.name);
            }

            yield return DriveAndCheck(random, 300f, 90f);
        }

        /// <summary>
        /// The broken karts of a jam test and where they stand. The game leaves them on straights; anywhere, also
        /// in corners, is harder than the game. Together is one straight behind the other.
        /// </summary>
        public enum Broken
        {
            OneOnAStraight,
            OneAnywhere,
            TwoOnStraights,
            TwoAnywhere,
            TwoTogether,
        }

        [UnityTest]
        [Timeout(600000)]
        public IEnumerator FiveKarts_GetByBrokenKarts_OnEveryTestTrack([Values] Broken broken)
        {
            foreach (KartFleet fleet in fleets)
            {
                OpenBehindBrokenKarts(fleet, broken);
            }

            yield return DriveAndCheck(fleets, 600f, 60f);
        }

        [UnityTest]
        [Timeout(600000)]
        public IEnumerator FiveKarts_GetByBrokenKarts_OnRandomTracks([Values] Broken broken)
        {
            KartFleet[] random = LayRandomTracks();
            foreach (KartFleet fleet in random)
            {
                OpenBehindBrokenKarts(fleet, broken);
            }

            yield return DriveAndCheck(random, 300f, 90f);
        }

        /// <summary>Five karts drive, as on any other day; the broken ones come on top.</summary>
        static void OpenBehindBrokenKarts(KartFleet fleet, Broken broken)
        {
            int count = broken == Broken.OneOnAStraight || broken == Broken.OneAnywhere ? 1 : 2;
            Assert.That(fleet.PrepareTrack(), Is.True, fleet.name);
            // The same places in every run, but others on every track.
            var random = new System.Random(fleet.name.Sum(letter => letter) * 31 + (int)broken);
            float place = 0f;
            for (int i = 0; i < count; i++)
            {
                if (i == 0 || broken != Broken.TwoTogether)
                {
                    place = (float)random.NextDouble() * fleet.Line.Length;
                }

                if (broken != Broken.OneAnywhere && broken != Broken.TwoAnywhere)
                {
                    place = fleet.RestingPlace(place);
                }

                fleet.LeaveAtEdge(5 + i, place);
            }

            fleet.SendOut(5);
        }

        /// <summary>
        /// The same as in the game: karts crash, two of them break down on the way, limp to the edge and stay
        /// there. Whoever still drives has to go on lapping all the while.
        /// </summary>
        [UnityTest]
        [Timeout(900000)]
        public IEnumerator KartsThatBreakDownOnTheWay_NeverStopTheOthers([Values] bool onRandomTracks, [Values] bool withBarriers)
        {
            KartFleet[] tracks = onRandomTracks ? LayRandomTracks() : fleets;
            var workshops = new LotWorkshop[tracks.Length];
            for (int i = 0; i < tracks.Length; i++)
            {
                if (withBarriers)
                {
                    LineCorners(tracks[i]);
                }

                workshops[i] = AddWorkshop(tracks[i], seed: i + 1);
                // Often enough that karts break down in every part of the lap, and never for want of fuel.
                workshops[i].Tuning.CrashChance = 0.15f;
                workshops[i].Tuning.CrashDamage = 0.5f;
                workshops[i].Tuning.SharpnessPower = 1f;
                workshops[i].Tuning.TankMetres = 1000000f;
                SendOutAll(workshops[i]);
            }

            Physics.SyncTransforms();
            foreach (KartFleet track in tracks)
            {
                AssertBarriers(track, withBarriers);
            }

            float window = onRandomTracks ? 90f : 60f;
            var problems = new List<string>();
            float started = Time.time;
            while (Time.time - started < (onRandomTracks ? 360f : 600f))
            {
                Dictionary<int, float>[] before = tracks.Select(TravelledByNumber).ToArray();
                float end = Time.time + window;
                while (Time.time < end)
                {
                    yield return new WaitForFixedUpdate();
                    foreach (LotWorkshop workshop in workshops.Where(workshop => workshop.Fleet.Broken.Count() >= 2))
                    {
                        workshop.Tuning.CrashChance = 0f;
                    }
                }

                for (int i = 0; i < tracks.Length; i++)
                {
                    foreach (KeyValuePair<int, float> kart in TravelledByNumber(tracks[i]))
                    {
                        float driven = kart.Value - before[i][kart.Key];
                        if (driven < tracks[i].Line.Length)
                        {
                            problems.Add($"{tracks[i].name}, kart {kart.Key + 1}: only {driven:0} m of {tracks[i].Line.Length:0} m before {Time.time - started:0}");
                        }
                    }
                }
            }

            foreach (KartFleet track in tracks)
            {
                Debug.Log($"KART breaking, barriers {withBarriers}: {track.name}: length={track.Line.Length:0} laps={string.Join("/", track.Drivers.Select(driver => driver.Laps))} rescues={track.Rescues} broken={track.Broken.Count()} limping={track.SomeoneLimps}");
            }

            Assert.That(problems, Is.Empty, string.Join("\n", problems.Take(20)));
            Assert.That(tracks.Select(track => track.Broken.Count()), Is.All.GreaterThanOrEqualTo(2), "Too few broke down to prove anything.");
            Assert.That(tracks.Any(track => track.SomeoneLimps), Is.False, "Somebody never came to rest.");
        }

        /// <summary>A solid barrier along the outside of every corner, as a player would fit them.</summary>
        static void LineCorners(KartFleet fleet)
        {
            var prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<Barrier>("Assets/_Project/Prefabs/Workshop/Barrier.prefab");
            foreach (TrackPiece piece in fleet.GetComponent<TrackLayout>().GetPieces().Where(piece => piece.Placement.Shape.IsCorner).ToList())
            {
                Barrier barrier = Object.Instantiate(prefab, fleet.transform);
                BuildSite.PlaceBarrier(barrier.transform, piece.Placement);
                barrier.Show(BuildSite.ShapeFor(piece.Placement), true);
            }
        }

        /// <summary>Looks from the middle of every corner to its outside: a kart would run into a barrier there, or into nothing.</summary>
        static void AssertBarriers(KartFleet fleet, bool expected)
        {
            for (float distance = 0f; distance < fleet.Line.Length; distance += 1f)
            {
                float curvature = fleet.Line.CurvatureAt(distance);
                // Where two pieces meet, the ray would run along the end of a barrier and may miss it by a hair.
                bool isSeam = fleet.Line.CornerAt(fleet.Line.Wrap(distance - 0.1f)) != fleet.Line.CornerAt(fleet.Line.Wrap(distance + 0.1f));
                if (curvature == 0f || isSeam)
                {
                    continue;
                }

                TrackPoint middle = fleet.Line.PointAt(distance);
                TrackPoint outside = fleet.Line.PointAt(distance, -Mathf.Sign(curvature) * TrackGrid.CellSize * 0.5f);
                Vector3 from = fleet.transform.TransformPoint(new Vector3(middle.X, 0.4f, middle.Z));
                Vector3 to = fleet.transform.TransformPoint(new Vector3(outside.X, 0.4f, outside.Z));
                bool isThere = Physics.RaycastAll(from, to - from, Vector3.Distance(from, to)).Any(hit => hit.collider.GetComponentInParent<Barrier>() != null);
                Assert.That(isThere, Is.EqualTo(expected), $"{fleet.name}, barrier at {distance:0} m");
            }
        }

        static Dictionary<int, float> TravelledByNumber(KartFleet fleet)
        {
            return Enumerable.Range(0, fleet.Drivers.Count).ToDictionary(i => fleet.Numbers[i], i => fleet.Drivers[i].Travelled);
        }

        /// <summary>The workshop of the game on a test track, with numbers of its own to change.</summary>
        static LotWorkshop AddWorkshop(KartFleet fleet, int seed)
        {
            var settings = UnityEditor.AssetDatabase.LoadAssetAtPath<WorkshopSettings>("Assets/_Project/Data/WorkshopSettings.asset");
            fleet.Close();
            fleet.gameObject.SetActive(false);
            var workshop = fleet.gameObject.AddComponent<LotWorkshop>();
            var serialized = new UnityEditor.SerializedObject(workshop);
            serialized.FindProperty("settings").objectReferenceValue = Object.Instantiate(settings);
            serialized.ApplyModifiedPropertiesWithoutUndo();
            fleet.gameObject.SetActive(true);
            workshop.Reseed(seed);
            return workshop;
        }

        static void SendOutAll(LotWorkshop workshop)
        {
            Assert.That(workshop.Fleet.PrepareTrack(), Is.True, workshop.name);
            workshop.SendOut(Enumerable.Range(0, 5));
            workshop.Fleet.SendOut(5);
        }

        /// <summary>
        /// Five karts drive the same number of laps with the same seeds: on the twisty test track, and on an oval
        /// with wide corners. Damage is made small so that everybody finishes, and then counted in full size.
        /// </summary>
        [UnityTest]
        [Timeout(900000)]
        public IEnumerator TwistyTrack_NeedsMoreRepair_ThanAWideOne()
        {
            const int seeds = 4;
            const int laps = 10;
            const float shrink = 0.001f;
            KartFleet twisty = fleets.Single(fleet => fleet.name.Contains("Twisty"));
            KartFleet wide = LayOval(TrackPieceType.WideCorner);
            KartFleet tight = LayOval(TrackPieceType.CornerRight);
            var workshops = new List<LotWorkshop>();
            foreach (KartFleet kind in new[] { twisty, wide, tight })
            {
                for (int seed = 1; seed <= seeds; seed++)
                {
                    KartFleet copy = Object.Instantiate(kind);
                    copy.name = kind.name;
                    copy.transform.position = new Vector3(200f + 90f * seed, 0f, 90f * workshops.Count);
                    workshops.Add(AddWorkshop(copy, seed));
                }
            }

            foreach (KartFleet fleet in fleets.Concat(new[] { wide, tight }))
            {
                fleet.Close();
            }

            Physics.SyncTransforms();
            var damage = workshops.ToDictionary(workshop => workshop, workshop => new float[5]);
            foreach (LotWorkshop workshop in workshops)
            {
                workshop.Tuning.CrashDamage *= shrink;
                workshop.Tuning.TankMetres = 1000000f;
                SendOutAll(workshop);
            }

            float deadline = Time.time + 900f;
            bool AllDone() => workshops.All(workshop => workshop.Fleet.LapsOfSlowest >= laps);
            while (!AllDone() && Time.time < deadline)
            {
                yield return new WaitForFixedUpdate();
                foreach (LotWorkshop workshop in workshops)
                {
                    for (int i = 0; i < workshop.Fleet.Drivers.Count; i++)
                    {
                        if (workshop.Fleet.Drivers[i].Laps < laps)
                        {
                            damage[workshop][i] = workshop[workshop.Fleet.Numbers[i]].Damage / shrink;
                        }
                    }
                }
            }

            Assert.That(AllDone(), Is.True, "Somebody never finished.");
            float DamageOn(string name) => workshops.Where(workshop => workshop.name == name).Sum(workshop => damage[workshop].Sum());
            foreach (KartFleet kind in new[] { twisty, wide, tight })
            {
                float each = DamageOn(kind.name) / (seeds * laps * 5);
                Debug.Log($"REPAIR {kind.name}: length={workshops.First(workshop => workshop.name == kind.name).Fleet.Line.Length:0} damage per kart and lap={each:0.0000}, per kilometre={each / workshops.First(workshop => workshop.name == kind.name).Fleet.Line.Length * 1000f:0.00}, total={DamageOn(kind.name):0.00}, by seed [{string.Join(", ", workshops.Where(workshop => workshop.name == kind.name).Select(workshop => damage[workshop].Sum().ToString("0.00")))}]");
            }

            Assert.That(DamageOn(twisty.name), Is.GreaterThanOrEqualTo(2f * DamageOn(wide.name)));
            Assert.That(DamageOn(twisty.name), Is.GreaterThan(0f));
        }

        KartFleet LayOval(TrackPieceType corner)
        {
            KartFleet fleet = Object.Instantiate(fleets[0], new Vector3(200f, 0f, corner == TrackPieceType.WideCorner ? 0f : 90f), Quaternion.identity);
            fleet.name = $"Oval {corner}";
            Dictionary<TrackPieceType, TrackPiece> pieces = fleets
                .SelectMany(other => other.GetComponent<TrackLayout>().GetPieces())
                .GroupBy(piece => piece.Type)
                .ToDictionary(group => group.Key, group => group.First());
            foreach (Transform child in fleet.transform.Cast<Transform>().ToList())
            {
                Object.DestroyImmediate(child.gameObject);
            }

            var lap = new List<PlacedTrackPiece> { new PlacedTrackPiece(TrackPieceType.StartLine, new GridCell(0, 0), 0) };
            foreach (TrackPieceType type in new[] { TrackPieceType.LongStraight, corner, corner, TrackPieceType.Straight, TrackPieceType.LongStraight, corner, corner })
            {
                lap.Add(PlacedTrackPiece.JoinedTo(lap[lap.Count - 1].Exit, type));
            }

            foreach (PlacedTrackPiece placed in lap)
            {
                Object.Instantiate(pieces[placed.Type], fleet.transform).Place(placed.Cell, placed.Turns);
            }

            return fleet;
        }

        /// <summary>Twenty closed laps, the same ones in every run.</summary>
        KartFleet[] LayRandomTracks()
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
            return random;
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
                Debug.Log($"KART five: {fleet.name}: length={fleet.Line.Length:0} laps={string.Join("/", fleet.Drivers.Select(driver => driver.Laps))} rescues={fleet.Rescues} passes={fleet.CompletedPasses} broken={fleet.Broken.Count()}");
            }

            Assert.That(problems, Is.Empty, string.Join("\n", problems.Take(20)));
        }
    }
}
#endif
