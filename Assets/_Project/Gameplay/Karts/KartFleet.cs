using System;
using System.Collections.Generic;
using System.Linq;
using TrackTycoon.Core.Karts;
using TrackTycoon.Core.Track;
using TrackTycoon.Gameplay.Track;
using UnityEngine;

namespace TrackTycoon.Gameplay.Karts
{
    /// <summary>
    /// Runs the AI karts of one track and is the only one that places, drives or rescues them. The racing
    /// line is worked out once in <see cref="PrepareTrack"/>, because the track cannot change until it closes.
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(-10)]
    [RequireComponent(typeof(TrackLayout))]
    public sealed class KartFleet : MonoBehaviour
    {
        const int Colors = 5;
        const float GridSpacing = 1.2f;
        const float RescueStep = 1f;
        const float ProbeHeight = 2f;
        /// <summary>A broken kart nearer to the road than this would be in the way.</summary>
        const float ClearOfRoad = TrackGrid.RoadWidth * 0.5f + 1.1f;
        const float RollOut = 4f;
        const float AtRest = 0.3f;
        const float LongestLimp = 40f;

        /// <summary>What happens to one kart while it drives.</summary>
        sealed class Journey
        {
            public float Driven;
            public float Furthest;
            public int Corner = -1;
            public float ShakenSeconds;
            public float ShakenSpeed;
        }

        /// <summary>A kart that no longer races: it limps to the edge of the road, stands there or is towed.</summary>
        sealed class BrokenKart
        {
            public Kart Kart;
            public int Number;
            /// <summary>Null once it has come to rest.</summary>
            public KartDriver Driver;
            public float Target;
            public float Speed;
            public float Seconds;
            public LinePosition Place;
            public bool IsOnRoad;
        }

        [SerializeField] Kart kartPrefab;
        [SerializeField, Min(0)] int kartCount = 5;
        [Tooltip("Off when something else decides when the karts drive.")]
        [SerializeField] bool openOnStart = true;

        readonly List<Kart> karts = new List<Kart>();
        readonly List<int> numbers = new List<int>();
        readonly List<KartDriver> drivers = new List<KartDriver>();
        readonly List<Journey> journeys = new List<Journey>();
        /// <summary>Those on the road come first, in the same order as <see cref="brokenPlaces"/>.</summary>
        readonly List<BrokenKart> broken = new List<BrokenKart>();
        readonly List<LinePosition> brokenPlaces = new List<LinePosition>();
        readonly List<BrokenKart> failing = new List<BrokenKart>();
        TrafficState[] states;
        TrafficOrder[] orders;
        TrafficDirector traffic;
        SpeedPlan plan;
        KartSettings settings;

        /// <summary>A kart has driven this many metres.</summary>
        public event Action<int, float> Drove;
        /// <summary>A kart enters a corner, here on the line and this fast.</summary>
        public event Action<int, float, float> EnteredCorner;
        /// <summary>A broken kart has come to rest at the edge of the road.</summary>
        public event Action<int> Rested;

        /// <summary>True while karts are out on the track.</summary>
        public bool IsOpen { get; private set; }
        public RacingLine Line { get; private set; }
        public SpeedPlan Plan => plan;
        public IReadOnlyList<Kart> Karts => karts;
        /// <summary>Which kart of the lot each of <see cref="Karts"/> is.</summary>
        public IReadOnlyList<int> Numbers => numbers;
        public IReadOnlyList<KartDriver> Drivers => drivers;
        /// <summary>Every kart outside the garage with its number: those in the race and the broken ones.</summary>
        public IEnumerable<(Kart Kart, int Number)> OnTheLot => karts.Zip(numbers, (kart, number) => (kart, number))
            .Concat(broken.Select(waiting => (waiting.Kart, waiting.Number)));

        /// <summary>Numbers of the karts that broke down and have not been brought back.</summary>
        public IEnumerable<int> Broken => broken.Select(kart => kart.Number);
        /// <summary>True while a broken kart still rolls to the edge of the road.</summary>
        public bool SomeoneLimps => broken.Any(kart => kart.Driver != null);
        /// <summary>Laps of the kart that is furthest behind; more than anybody drives when none is left in the race.</summary>
        public int LapsOfSlowest => drivers.Count > 0 ? drivers.Min(driver => driver.Laps) : int.MaxValue;
        public KartSpecs Specs => kartPrefab.Settings.Specs;

        /// <summary>Karts put back on the road since opening.</summary>
        public int Rescues { get; private set; }
        public int CompletedPasses => traffic?.CompletedPasses ?? 0;

        void Start()
        {
            if (openOnStart && !IsOpen)
            {
                Open();
            }
        }

        public bool Open() => Open(kartCount);

        /// <summary>Works out the racing line and puts karts on it. Does nothing when the track is not one closed lap.</summary>
        public bool Open(int count)
        {
            Close();
            if (!PrepareTrack())
            {
                return false;
            }

            SendOut(count);
            return true;
        }

        /// <summary>Works out the racing line for all sessions until the track changes again.</summary>
        public bool PrepareTrack()
        {
            List<PlacedTrackPiece> pieces = GetComponent<TrackLayout>().GetPieces().Select(piece => piece.Placement).ToList();
            TrackReport report = TrackValidator.Validate(pieces);
            if (!report.IsValid)
            {
                Debug.LogWarning($"{name}: not one closed lap, so no karts drive here.", this);
                return false;
            }

            // Pieces may have been fitted since the last physics step, and karts look for the road below them.
            Physics.SyncTransforms();
            settings = kartPrefab.Settings;
            Line = new RacingLine(pieces, report);
            plan = new SpeedPlan(Line, settings.Specs, settings.Driver);
            traffic = new TrafficDirector(Line, settings.Specs, settings.Driver, brokenPlaces);
            MakeWay();
            return true;
        }

        public void SendOut(int count) => SendOut(Enumerable.Range(0, count).ToList());

        /// <summary>Lines karts up behind the start line of the prepared track; they drive off at once.</summary>
        /// <param name="numbersOut">Which karts these are. The number decides the colour.</param>
        public void SendOut(IReadOnlyList<int> numbersOut)
        {
            Close();
            int count = numbersOut.Count;
            traffic = new TrafficDirector(Line, settings.Specs, settings.Driver, brokenPlaces);
            states = new TrafficState[count];
            orders = new TrafficOrder[count];
            float spacing = settings.Specs.Length + GridSpacing;
            for (int i = 0; i < count; i++)
            {
                // The slowest starts in front, so there is something to pass.
                float pace = count > 1 ? Mathf.Lerp(settings.Driver.SlowestPace, 1f, i / (count - 1f)) : 1f;
                float distance = Line.Wrap(-spacing * (i + 0.5f));
                Kart kart = Add(numbersOut[i]);
                float lane = traffic.LaneAt(distance);
                PoseAt(distance, lane, out Vector3 position, out Quaternion rotation);
                kart.Teleport(position, rotation);
                drivers.Add(new KartDriver(Line, plan, settings.Specs, settings.Driver, pace, distance, lane));
                journeys.Add(new Journey());
            }

            IsOpen = true;
        }

        /// <summary>The kart with this number, wherever it is outside the garage; null when it is not.</summary>
        public Kart Find(int number)
        {
            BrokenKart waiting = broken.Find(kart => kart.Number == number);
            if (waiting != null)
            {
                return waiting.Kart;
            }

            int index = numbers.IndexOf(number);
            return index >= 0 ? karts[index] : null;
        }

        /// <summary>The number of a kart on the lot, or -1.</summary>
        public int NumberOf(Kart kart)
        {
            int index = karts.IndexOf(kart);
            return index >= 0 ? numbers[index] : broken.Find(waiting => waiting.Kart == kart)?.Number ?? -1;
        }

        /// <summary>Where a kart that breaks down here comes to rest.</summary>
        public float RestingPlace(float from) => traffic.RestingPlace(from);

        /// <summary>After a crash the kart runs wide and takes a moment to get going again.</summary>
        internal void Shake(int number, float seconds, float speed)
        {
            int index = numbers.IndexOf(number);
            if (index >= 0)
            {
                journeys[index].ShakenSeconds = seconds;
                journeys[index].ShakenSpeed = speed;
            }
        }

        /// <summary>
        /// Takes a kart out of the race. It rolls to the right edge of the road, on a straight when there is one
        /// near enough, and stands there. The others go by on its left.
        /// </summary>
        internal void BreakDown(int number, float limpSpeed, float reach)
        {
            int index = numbers.IndexOf(number);
            if (index < 0 || failing.Any(kart => kart.Number == number))
            {
                return;
            }

            float speed = Mathf.Max(0f, karts[index].ForwardSpeed);
            float rollOut = RollOut + speed * speed / (2f * settings.Driver.PlannedBraking);
            failing.Add(new BrokenKart
            {
                Kart = karts[index],
                Number = number,
                Driver = drivers[index],
                Speed = limpSpeed,
                Target = traffic.RestingPlace(drivers[index].Position.Distance + rollOut, reach),
            });
        }

        /// <summary>Puts a broken kart straight onto the edge of the road.</summary>
        internal Kart LeaveAtEdge(int number, float distance)
        {
            BrokenKart waiting = AddBroken(number);
            StandAtEdge(waiting, distance);
            return waiting.Kart;
        }

        /// <summary>Puts a broken kart where it stood on a saved lot. The road is looked at when the day opens.</summary>
        internal void LeaveAt(int number, Vector3 position, Quaternion rotation) => AddBroken(number).Kart.Hold(position, rotation);

        BrokenKart AddBroken(int number)
        {
            Kart kart = Add(number);
            int index = karts.IndexOf(kart);
            karts.RemoveAt(index);
            numbers.RemoveAt(index);
            var waiting = new BrokenKart { Kart = kart, Number = number };
            broken.Add(waiting);
            return waiting;
        }

        /// <summary>Somebody has put a broken kart on the rope: the road is free again.</summary>
        internal void Fetch(int number)
        {
            BrokenKart kart = broken.Find(candidate => candidate.Number == number);
            kart.IsOnRoad = false;
            kart.Kart.SetSolid(false);
            ListPlaces();
        }

        internal void Drag(int number, Vector3 position, Quaternion rotation) => Find(number).Hold(position, rotation);

        /// <summary>
        /// A kart on the rope is let go of. By day it may not stay in the way of the others, so on or beside the
        /// road it is pushed to the right edge, where they can get by.
        /// </summary>
        internal void LetGo(int number, bool kartsDrive)
        {
            BrokenKart kart = broken.Find(candidate => candidate.Number == number);
            kart.Kart.SetSolid(true);
            if (kartsDrive)
            {
                ClearRoadOf(kart);
            }
        }

        /// <summary>The kart is back in the garage, where the parked one is seen again.</summary>
        internal void TakeAway(int number)
        {
            BrokenKart kart = broken.Find(candidate => candidate.Number == number);
            broken.Remove(kart);
            ListPlaces();
            Destroy(kart.Kart.gameObject);
        }

        /// <summary>True when a broken kart stands on this cell of the grid. One on the rope does not stand anywhere.</summary>
        public bool StandsOn(GridCell cell) => broken.Any(kart => kart.Kart.IsHeld && kart.Kart.IsSolid && CellsUnder(kart.Kart).Contains(cell));

        IEnumerable<GridCell> CellsUnder(Kart kart)
        {
            Vector3 half = new Vector3(Specs.Width, 0f, Specs.Length) * 0.5f;
            foreach (Vector2 corner in new[] { Vector2.zero, Vector2.one, -Vector2.one, new Vector2(1f, -1f), new Vector2(-1f, 1f) })
            {
                Vector3 point = kart.transform.TransformPoint(new Vector3(half.x * corner.x, 0f, half.z * corner.y));
                yield return TrackPiece.NearestCell(transform.InverseTransformPoint(point));
            }
        }

        /// <summary>Before a day begins: the road may lead another way than when these karts were left on it.</summary>
        void MakeWay()
        {
            foreach (BrokenKart kart in broken)
            {
                kart.IsOnRoad = false;
            }

            ListPlaces();
            foreach (BrokenKart kart in broken.Where(kart => kart.Kart.IsSolid).ToList())
            {
                ClearRoadOf(kart);
            }
        }

        void ClearRoadOf(BrokenKart kart)
        {
            Vector3 local = transform.InverseTransformPoint(kart.Kart.Position);
            LinePosition place = Line.Locate(new TrackPoint(local.x, local.z), 0f, Line.Length * 0.5f);
            if (Mathf.Abs(place.Lateral) < ClearOfRoad)
            {
                StandAtEdge(kart, traffic.RestingPlace(place.Distance, 0f));
            }
        }

        void StandAtEdge(BrokenKart kart, float distance)
        {
            PoseAt(distance, settings.Driver.EdgeOffset, out Vector3 position, out Quaternion rotation);
            kart.Kart.Hold(position, rotation);
            kart.Driver = null;
            kart.IsOnRoad = true;
            kart.Place = new LinePosition(Line.Wrap(distance), settings.Driver.EdgeOffset);
            ListPlaces();
        }

        void ListPlaces()
        {
            List<BrokenKart> onRoad = broken.Where(kart => kart.IsOnRoad).ToList();
            broken.RemoveAll(kart => kart.IsOnRoad);
            broken.InsertRange(0, onRoad);
            brokenPlaces.Clear();
            brokenPlaces.AddRange(onRoad.Select(kart => kart.Place));
        }

        /// <summary>Brings one kart onto the track. Called on its own for a copy that follows the host, where nothing here drives it.</summary>
        internal Kart Add(int number)
        {
            Kart kart = Instantiate(kartPrefab, transform);
            kart.name = $"Kart {number + 1}";
            kart.SetPaint(ColorOf(number));
            karts.Add(kart);
            numbers.Add(number);
            return kart;
        }

        internal void Remove(Kart kart)
        {
            int index = karts.IndexOf(kart);
            if (index >= 0)
            {
                karts.RemoveAt(index);
                numbers.RemoveAt(index);
                Destroy(kart.gameObject);
            }
        }

        public static Color ColorOf(int number) => Color.HSVToRGB(Mathf.Repeat(number / (float)Colors, 1f), 0.7f, 0.9f);

        /// <summary>Takes all karts off the track, except the broken ones.</summary>
        public void Close()
        {
            foreach (Kart kart in karts)
            {
                Destroy(kart.gameObject);
            }

            karts.Clear();
            numbers.Clear();
            drivers.Clear();
            journeys.Clear();
            Rescues = 0;
            IsOpen = false;
        }

        void FixedUpdate()
        {
            if (!IsOpen)
            {
                return;
            }

            for (int i = 0; i < karts.Count; i++)
            {
                drivers[i].Observe(MotionOf(karts[i]));
                states[i] = new TrafficState
                {
                    Position = drivers[i].Position,
                    Speed = karts[i].ForwardSpeed,
                    Pace = drivers[i].Pace,
                };
            }

            for (int i = 0; i < karts.Count; i++)
            {
                Report(i);
            }

            Limp();
            traffic.Update(states, orders, Time.fixedDeltaTime);
            for (int i = 0; i < karts.Count; i++)
            {
                RunWide(i);
                karts[i].Drive(drivers[i].Drive(MotionOf(karts[i]), orders[i], IsClearBehind(karts[i]), Time.fixedDeltaTime));
                if (drivers[i].State == DriverState.NeedsRescue)
                {
                    TryRescue(i);
                }
            }

            LeaveTheRace();
        }

        /// <summary>Tells how far a kart has come, and when it enters a corner. Going back and forth counts once.</summary>
        void Report(int index)
        {
            Journey journey = journeys[index];
            KartDriver driver = drivers[index];
            float driven = Mathf.Abs(driver.Travelled - journey.Driven);
            journey.Driven = driver.Travelled;
            if (driven > 0f)
            {
                Drove?.Invoke(numbers[index], driven);
            }

            if (driver.Travelled <= journey.Furthest)
            {
                return;
            }

            journey.Furthest = driver.Travelled;
            int corner = Line.CornerAt(driver.Position.Distance);
            bool enters = corner >= 0 && corner != journey.Corner;
            journey.Corner = corner;
            if (enters)
            {
                EnteredCorner?.Invoke(numbers[index], driver.Position.Distance, states[index].Speed);
            }
        }

        void RunWide(int index)
        {
            Journey journey = journeys[index];
            if (journey.ShakenSeconds <= 0f)
            {
                return;
            }

            journey.ShakenSeconds -= Time.fixedDeltaTime;
            orders[index].SpeedLimit = Mathf.Min(orders[index].SpeedLimit, journey.ShakenSpeed);
            if (orders[index].Lane == 0f)
            {
                orders[index].Lane = -Mathf.Sign(Line.CurvatureAt(drivers[index].Position.Distance)) * settings.Driver.LaneOffset;
            }
        }

        /// <summary>Rolls broken karts to the edge of the road, round those that stand there already.</summary>
        void Limp()
        {
            for (int i = 0; i < brokenPlaces.Count; i++)
            {
                BrokenKart kart = broken[i];
                if (kart.Driver == null)
                {
                    continue;
                }

                kart.Driver.Observe(MotionOf(kart.Kart));
                kart.Place = brokenPlaces[i] = kart.Driver.Position;
                kart.Seconds += Time.fixedDeltaTime;
                float left = Line.Delta(kart.Place.Distance, kart.Target);
                if (left < AtRest || kart.Seconds > LongestLimp || kart.Driver.State == DriverState.NeedsRescue)
                {
                    // Pushed or stuck on the way, it stands at the nearest place instead.
                    StandAtEdge(kart, left < AtRest && left > -AtRest ? kart.Place.Distance : traffic.RestingPlace(kart.Place.Distance, 0f, i));
                    Rested?.Invoke(kart.Number);
                    // The list may have changed; the others go on in the next step.
                    return;
                }

                float lane = traffic.LaneAt(kart.Place.Distance, i);
                var order = new TrafficOrder
                {
                    Lane = lane != 0f ? lane : settings.Driver.EdgeOffset,
                    PaceFactor = 1f,
                    SpeedLimit = traffic.LimpSpeed(states, kart.Place, kart.Speed, left),
                };
                kart.Kart.Drive(kart.Driver.Drive(MotionOf(kart.Kart), order, IsClearBehind(kart.Kart), Time.fixedDeltaTime));
            }
        }

        void LeaveTheRace()
        {
            foreach (BrokenKart kart in failing)
            {
                int index = numbers.IndexOf(kart.Number);
                karts.RemoveAt(index);
                numbers.RemoveAt(index);
                drivers.RemoveAt(index);
                journeys.RemoveAt(index);
                traffic.Leave(index);
                kart.Place = kart.Driver.Position;
                kart.IsOnRoad = true;
                broken.Add(kart);
            }

            if (failing.Count > 0)
            {
                failing.Clear();
                states = new TrafficState[karts.Count];
                orders = new TrafficOrder[karts.Count];
                ListPlaces();
            }
        }

        KartMotion MotionOf(Kart kart)
        {
            Vector3 position = transform.InverseTransformPoint(kart.Position);
            Vector3 forward = transform.InverseTransformDirection(kart.Forward);
            forward.y = 0f;
            // A kart standing on its nose has no heading; any direction will do until it is rescued.
            forward = forward.sqrMagnitude > 0.0001f ? forward.normalized : Vector3.forward;
            return new KartMotion
            {
                Position = new TrackPoint(position.x, position.z),
                Forward = new TrackPoint(forward.x, forward.z),
                Speed = kart.ForwardSpeed,
            };
        }

        /// <summary>Puts a kart on the nearest free stretch, looking backwards so nobody gains by it. Tried again every step.</summary>
        void TryRescue(int index)
        {
            float from = drivers[index].Position.Distance;
            for (float back = 0f; back < Line.Length; back += RescueStep)
            {
                float distance = Line.Wrap(from - back);
                float lane = traffic.LaneAt(distance);
                PoseAt(distance, lane, out Vector3 position, out Quaternion rotation);
                if (!HasRoomOnLine(index, distance) || !IsFree(karts[index], position, rotation))
                {
                    continue;
                }

                karts[index].Teleport(position, rotation);
                drivers[index].OnRescued(distance, lane);
                states[index].Position = drivers[index].Position;
                states[index].Speed = 0f;
                traffic.Forget(index);
                Rescues++;
                return;
            }
        }

        /// <summary>No kart ahead within a kart's length, and everyone behind can still brake.</summary>
        bool HasRoomOnLine(int index, float distance)
        {
            float room = settings.Specs.Length + settings.Driver.FollowGap;
            for (int other = 0; other < karts.Count; other++)
            {
                if (other == index)
                {
                    continue;
                }

                float speed = Mathf.Max(0f, states[other].Speed);
                float braking = speed * speed / settings.Driver.PlannedBraking;
                if (Line.Ahead(distance, states[other].Position.Distance) < room
                    || Line.Ahead(states[other].Position.Distance, distance) < room + braking)
                {
                    return false;
                }
            }

            return true;
        }

        bool IsFree(Kart self, Vector3 position, Quaternion rotation)
        {
            KartSpecs specs = settings.Specs;
            return !Touches(self, position + rotation * new Vector3(0f, 0.6f, 0f), new Vector3(specs.Width, 0.8f, specs.Length) * 0.5f, rotation);
        }

        bool IsClearBehind(Kart kart)
        {
            KartSpecs specs = settings.Specs;
            Quaternion rotation = kart.transform.rotation;
            Vector3 centre = kart.Position + rotation * new Vector3(0f, 0.4f, -specs.Length * 0.5f - 0.3f);
            return !Touches(kart, centre, new Vector3(specs.Width * 0.45f, 0.15f, 0.25f), rotation);
        }

        static readonly Collider[] Hits = new Collider[16];

        static bool Touches(Kart self, Vector3 centre, Vector3 halfExtents, Quaternion rotation)
        {
            int count = Physics.OverlapBoxNonAlloc(
                centre, halfExtents, Hits, rotation, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                if (Hits[i].attachedRigidbody == null || Hits[i].attachedRigidbody.gameObject != self.gameObject)
                {
                    return true;
                }
            }

            return false;
        }

        void PoseAt(float distance, float lane, out Vector3 position, out Quaternion rotation)
        {
            TrackPoint point = Line.PointAt(distance, lane);
            TrackPoint direction = Line.DirectionAt(distance);
            position = transform.TransformPoint(new Vector3(point.X, 0f, point.Z));
            rotation = transform.rotation * Quaternion.LookRotation(new Vector3(direction.X, 0f, direction.Z));
            foreach (RaycastHit hit in Physics.RaycastAll(position + Vector3.up * ProbeHeight, Vector3.down, ProbeHeight * 2f))
            {
                // Only the road itself; a kart or a person may be standing on it.
                if (hit.collider.GetComponentInParent<TrackPiece>() != null)
                {
                    position = hit.point;
                    return;
                }
            }
        }
    }
}
