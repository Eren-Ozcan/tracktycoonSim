using System;
using System.Collections.Generic;
using System.Linq;
using TrackTycoon.Core.Building;
using TrackTycoon.Core.Track;
using TrackTycoon.Core.Workshop;
using TrackTycoon.Gameplay.Building;
using TrackTycoon.Gameplay.Business;
using TrackTycoon.Gameplay.Karts;
using TrackTycoon.Gameplay.Session;
using UnityEngine;

namespace TrackTycoon.Gameplay.Workshop
{
    /// <summary>
    /// The one place where fuel, damage, the tools and karts on a rope change. Players send requests; the
    /// DayManager tells it when karts go out and come back, and lets its time pass.
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(-20)]
    [RequireComponent(typeof(KartFleet))]
    public sealed class LotWorkshop : MonoBehaviour
    {
        const float ProbeHeight = 3f;
        /// <summary>The gauges and the other players are told in steps of a hundredth.</summary>
        const float Fine = 100f;

        [SerializeField] WorkshopSettings settings;
        [SerializeField] KartPark park;
        [SerializeField, Min(1)] int kartCount = 5;

        WorkshopService service;
        KartFleet fleet;
        BuildSite site;

        /// <summary>A broken kart has come to rest, so whoever sat in it gets out.</summary>
        public event Action<int> KartStranded;

        public WorkshopTuning Tuning => settings.Tuning;
        public KartFleet Fleet => fleet;
        public IReadOnlyList<KartRecord> Karts => service.Karts;
        public int StrandedCount => service.Karts.Count(kart => kart.Place == KartPlace.Stranded);

        /// <summary>Set by the session: the body of a player, or null while it is not there.</summary>
        internal Func<int, PlayerBody> BodyOf { get; set; } = player => null;
        /// <summary>How much further than the reach a worker may stand away.</summary>
        internal float Tolerance { get; set; }

        void Awake()
        {
            fleet = GetComponent<KartFleet>();
            site = GetComponent<BuildSite>();
            service = new WorkshopService(Tuning, kartCount, Environment.TickCount);
            fleet.Drove += Burn;
            fleet.EnteredCorner += RiskCrash;
            fleet.Rested += Strand;
        }

        /// <summary>Repeats the same row of crashes. For tests.</summary>
        internal void Reseed(int seed) => service.Reseed(seed);

        public KartRecord this[int kart] => service.Karts[kart];
        public ToolRecord this[ToolKind tool] => service[tool];
        public ToolKind? HeldBy(int player) => service.HeldBy(player);
        public int TowedBy(int player) => service.TowedBy(player);

        /// <summary>True while the kart is anywhere but in the garage.</summary>
        public bool IsAway(int kart) => service.Karts[kart].Place != KartPlace.Parked;

        /// <summary>True while the kart is seen in its place. Karts nobody has bought yet are not.</summary>
        public bool IsInGarage(int kart) => park[kart].gameObject.activeSelf;

        public BuildRefusal CanDrive(int kart) => service.CanDrive(kart);

        internal void SendOut(IEnumerable<int> karts)
        {
            foreach (int kart in karts)
            {
                service.SendOut(kart);
            }
        }

        internal void ComeBack() => service.ComeBack();

        /// <summary>Lets the work go on and pulls the kart on the rope along. Only on the host.</summary>
        internal void Tick(float deltaTime)
        {
            service.Tick(deltaTime, IsNear);
            ToolRecord rope = service[ToolKind.TowRope];
            if (rope.Kart != ToolRecord.NoKart)
            {
                Pull(rope.Kart, BodyOf(rope.Holder));
            }
        }

        void Burn(int kart, float metres)
        {
            if (service.Drive(kart, metres))
            {
                fleet.BreakDown(kart, Tuning.LimpSpeed, Tuning.LimpMetres);
            }
        }

        void RiskCrash(int kart, float distance, float speed)
        {
            PlacedTrackPiece corner = fleet.Line.PieceAt(distance);
            float tightest = TrackPieceShape.Of(TrackPieceType.CornerRight).Radius;
            bool hasBarrier = site != null && site.HasBarrier(corner);
            if (!service.TakeCorner(kart, tightest / corner.Shape.Radius, speed / fleet.Specs.TopSpeed, hasBarrier, out bool breaksDown))
            {
                return;
            }

            if (breaksDown)
            {
                fleet.BreakDown(kart, Tuning.LimpSpeed, Tuning.LimpMetres);
            }
            else
            {
                fleet.Shake(kart, Tuning.CrashSeconds, Tuning.CrashSpeed);
            }
        }

        void Strand(int kart)
        {
            service.Strand(kart);
            KartStranded?.Invoke(kart);
        }

        public BuildRefusal CanTake(int player, ToolKind tool)
        {
            return site != null && !site.HandsAreFree(player) ? BuildRefusal.HandsFull : service.CanTake(player, tool);
        }

        public BuildRefusal RequestTake(int player, ToolKind tool)
        {
            BuildRefusal refusal = CanTake(player, tool);
            return refusal == BuildRefusal.None ? service.Take(player, tool) : refusal;
        }

        public BuildRefusal RequestHangBack(int player) => service.HangBack(player);

        /// <summary>Whether the tool in the hands of this player has anything to do on a parked kart.</summary>
        public BuildRefusal CanWork(int player, int kart) => service.CanWork(player, kart);

        /// <summary>Starts to fill or to repair a parked kart. It goes on while the player stays beside it.</summary>
        public BuildRefusal RequestWork(int player, int kart) => service.Work(player, kart);

        public BuildRefusal CanTow(int player, int kart) => service.CanTow(player, kart);

        /// <summary>Ties a stranded kart to the rope. It follows the player from now on.</summary>
        public BuildRefusal RequestTow(int player, int kart)
        {
            BuildRefusal refusal = service.Tow(player, kart);
            if (refusal == BuildRefusal.None)
            {
                fleet.Fetch(kart);
            }

            return refusal;
        }

        /// <summary>Unties the kart and leaves it here. By day it is pushed to the edge if it would block the road.</summary>
        public BuildRefusal RequestLetGo(int player)
        {
            int kart = service.LetGo(player);
            if (kart == ToolRecord.NoKart)
            {
                return BuildRefusal.NothingToDo;
            }

            fleet.LetGo(kart, site != null && site.IsLocked);
            return BuildRefusal.None;
        }

        public BuildRefusal CanPark(int player, int place) => service.CanPark(player, place);

        /// <summary>Puts the kart on the rope into its place in the garage.</summary>
        public BuildRefusal RequestPark(int player, int place)
        {
            BuildRefusal refusal = service.Park(player, place);
            if (refusal == BuildRefusal.None)
            {
                fleet.TakeAway(place);
            }

            return refusal;
        }

        /// <summary>A player has left: the kart on the rope stays here and the tool hangs on its hook again.</summary>
        internal void PutAway(int player)
        {
            RequestLetGo(player);
            service.HangBack(player);
        }

        bool IsNear(int player, int kart)
        {
            PlayerBody body = BodyOf(player);
            float reach = site.Settings.TakeReach + Tolerance;
            return body != null && park[kart].GetComponentsInChildren<Collider>().Any(part => part.bounds.SqrDistance(body.EyePosition) <= reach * reach);
        }

        /// <summary>The kart rolls behind the player, no nearer and no further than the rope allows.</summary>
        void Pull(int number, PlayerBody body)
        {
            Kart kart = fleet.Find(number);
            if (body == null || kart == null)
            {
                return;
            }

            Vector3 way = Vector3.ProjectOnPlane(body.transform.position - kart.Position, Vector3.up);
            if (way.magnitude <= Tuning.RopeLength)
            {
                return;
            }

            Vector3 place = kart.Position + way - way.normalized * Tuning.RopeLength;
            fleet.Drag(number, GroundAt(place), Quaternion.LookRotation(way));
        }

        Vector3 GroundAt(Vector3 place)
        {
            place.y = transform.position.y;
            // Only what lies flat counts, not a person or a kart that happens to stand there.
            foreach (RaycastHit hit in Physics.RaycastAll(place + Vector3.up * ProbeHeight, Vector3.down, ProbeHeight * 2f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                if (hit.rigidbody == null && !(hit.collider is CharacterController) && hit.collider.GetComponentInParent<Track.TrackPiece>() != null)
                {
                    place.y = Mathf.Max(place.y, hit.point.y);
                }
            }

            return place;
        }

        /// <summary>Everything the other players have to know, in steps they can see.</summary>
        internal IEnumerable<KartRecord> DescribeKarts() => service.Karts.Select(kart => new KartRecord
        {
            // Never full or empty, mended or broken, before it really is.
            Fuel = kart.Fuel >= 1f ? 1f : kart.Fuel <= 0f ? 0f : Mathf.Clamp(Mathf.Round(kart.Fuel * Fine), 1f, Fine - 1f) / Fine,
            Damage = kart.Damage >= 1f ? 1f : kart.Damage <= 0f ? 0f : Mathf.Clamp(Mathf.Round(kart.Damage * Fine), 1f, Fine - 1f) / Fine,
            Place = kart.Place,
        });

        internal IEnumerable<ToolRecord> DescribeTools() => service.Tools;

        /// <summary>Takes over the host's karts and tools. Only for a copy that follows the host.</summary>
        internal void Mirror(IReadOnlyList<KartRecord> karts, IReadOnlyList<ToolRecord> tools) => service.Mirror(karts, tools);

        /// <summary>Takes over the karts of a saved lot. The tools hang on their hooks.</summary>
        internal void Restore(IReadOnlyList<KartRecord> karts) => service.Mirror(karts, Array.Empty<ToolRecord>());

        // The karts of a player who joined come and go with the network, so this looks at them anew in every frame.
        void LateUpdate()
        {
            for (int i = 0; i < service.Karts.Count; i++)
            {
                Kart kart = IsAway(i) ? fleet.Find(i) : null;
                bool isSolid = service.Karts[i].Place != KartPlace.Towed;
                if (kart != null && kart.IsSolid != isSolid)
                {
                    kart.SetSolid(isSolid);
                }
            }
        }
    }
}
