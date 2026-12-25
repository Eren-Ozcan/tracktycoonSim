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

        [SerializeField] Kart kartPrefab;
        [SerializeField, Min(0)] int kartCount = 5;
        [Tooltip("Off when something else decides when the karts drive.")]
        [SerializeField] bool openOnStart = true;

        readonly List<Kart> karts = new List<Kart>();
        readonly List<int> numbers = new List<int>();
        readonly List<KartDriver> drivers = new List<KartDriver>();
        TrafficState[] states;
        TrafficOrder[] orders;
        TrafficDirector traffic;
        SpeedPlan plan;
        KartSettings settings;

        /// <summary>True while karts are out on the track.</summary>
        public bool IsOpen { get; private set; }
        public RacingLine Line { get; private set; }
        public SpeedPlan Plan => plan;
        public IReadOnlyList<Kart> Karts => karts;
        /// <summary>Which kart of the lot each of <see cref="Karts"/> is.</summary>
        public IReadOnlyList<int> Numbers => numbers;
        public IReadOnlyList<KartDriver> Drivers => drivers;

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
            return true;
        }

        public void SendOut(int count) => SendOut(Enumerable.Range(0, count).ToList());

        /// <summary>Lines karts up behind the start line of the prepared track; they drive off at once.</summary>
        /// <param name="numbersOut">Which karts these are. The number decides the colour.</param>
        public void SendOut(IReadOnlyList<int> numbersOut)
        {
            Close();
            int count = numbersOut.Count;
            traffic = new TrafficDirector(Line, settings.Specs, settings.Driver);
            states = new TrafficState[count];
            orders = new TrafficOrder[count];
            float spacing = settings.Specs.Length + GridSpacing;
            for (int i = 0; i < count; i++)
            {
                // The slowest starts in front, so there is something to pass.
                float pace = count > 1 ? Mathf.Lerp(settings.Driver.SlowestPace, 1f, i / (count - 1f)) : 1f;
                float distance = Line.Wrap(-spacing * (i + 0.5f));
                Kart kart = Add(numbersOut[i]);
                PoseAt(distance, out Vector3 position, out Quaternion rotation);
                kart.Teleport(position, rotation);
                drivers.Add(new KartDriver(Line, plan, settings.Specs, settings.Driver, pace, distance));
            }

            IsOpen = true;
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

        /// <summary>Takes all karts off the track.</summary>
        public void Close()
        {
            foreach (Kart kart in karts)
            {
                Destroy(kart.gameObject);
            }

            karts.Clear();
            numbers.Clear();
            drivers.Clear();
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

            traffic.Update(states, orders, Time.fixedDeltaTime);
            for (int i = 0; i < karts.Count; i++)
            {
                karts[i].Drive(drivers[i].Drive(MotionOf(karts[i]), orders[i], IsClearBehind(karts[i]), Time.fixedDeltaTime));
                if (drivers[i].State == DriverState.NeedsRescue)
                {
                    TryRescue(i);
                }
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
                PoseAt(distance, out Vector3 position, out Quaternion rotation);
                if (!HasRoomOnLine(index, distance) || !IsFree(karts[index], position, rotation))
                {
                    continue;
                }

                karts[index].Teleport(position, rotation);
                drivers[index].OnRescued(distance);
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

        void PoseAt(float distance, out Vector3 position, out Quaternion rotation)
        {
            TrackPoint point = Line.PointAt(distance);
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
