using System;
using System.Collections.Generic;
using System.Linq;
using TrackTycoon.Core.Building;
using TrackTycoon.Core.Track;
using TrackTycoon.Gameplay.Karts;
using TrackTycoon.Gameplay.Track;
using TrackTycoon.Gameplay.Workshop;
using UnityEngine;

namespace TrackTycoon.Gameplay.Building
{
    /// <summary>
    /// The one place where the track changes during play. Players ask, the site checks the rules in
    /// <see cref="TrackSite"/> and moves the objects. Fitted pieces are children of the layout, loose ones
    /// of <see cref="looseRoot"/>, carried ones of the carrier's hands. Barriers count as road and are ruled here too.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(TrackLayout))]
    public sealed class BuildSite : MonoBehaviour
    {
        const int OutlineSteps = 16;
        const float ObstacleClearance = 0.05f;
        const float SearchStep = 0.5f;
        const float SearchRadius = 40f;
        static readonly Vector2 StackSpacing = new Vector2(1.02f, 0.22f);

        [SerializeField] BuildSettings settings;
        [SerializeField] LotArea lot;
        [SerializeField] Transform looseRoot;
        [Tooltip("One prefab of every piece type, for pieces that arrive during play.")]
        [SerializeField] TrackPiece[] piecePrefabs;
        [SerializeField] Barrier barrierPrefab;
        [Tooltip("Middle of the lowest barriers on the stack, on the ground.")]
        [SerializeField] Transform barrierStack;

        readonly List<TrackPiece> pieces = new List<TrackPiece>();
        /// <summary>Loose pieces in the order they were laid down, so a later one rests on an earlier one.</summary>
        readonly List<TrackPiece> loose = new List<TrackPiece>();
        /// <summary>What the host said last; only used by a copy that follows it.</summary>
        readonly List<PieceState> mirrored = new List<PieceState>();
        readonly List<Barrier> barriers = new List<Barrier>();
        TrackSite site;

        /// <summary>Raised after the road or its lock has changed.</summary>
        public event Action RoadChanged;

        public BuildSettings Settings => settings;
        public LotArea Lot => lot;
        public bool IsLocked => site.IsLocked;
        public bool SomeoneCarries => site.SomeoneCarries;
        public IReadOnlyList<BarrierRecord> Barriers => site.Barriers;

        /// <summary>Set by the session: the hands of a player, or null while that player's body is not there.</summary>
        internal Func<int, Transform> HandsOf { get; set; } = player => null;

        void Awake()
        {
            site = NewSite();
            foreach (TrackPiece piece in GetComponent<TrackLayout>().GetPieces())
            {
                site.AddFitted(piece.Placement);
                pieces.Add(piece);
            }

            foreach (TrackPiece piece in looseRoot.GetComponentsInChildren<TrackPiece>().OrderBy(piece => piece.transform.position.y))
            {
                Register(piece);
            }

            SettleLoosePieces();
        }

        TrackSite NewSite()
        {
            var empty = new TrackSite(lot);
            if (TryGetComponent(out LotWorkshop workshop))
            {
                empty.HoldsOther = player => workshop.HeldBy(player).HasValue;
            }

            if (TryGetComponent(out KartFleet fleet))
            {
                empty.HasKart = fleet.StandsOn;
            }

            return empty;
        }

        /// <summary>Clears the lot and builds up a saved one that has been checked. Only on the host, before anybody comes in.</summary>
        internal void Restore(IReadOnlyList<PieceState> states, IEnumerable<BarrierRecord> savedBarriers)
        {
            foreach (TrackPiece piece in pieces)
            {
                // Gone at the end of the frame; until then it must not count as a piece of the road.
                piece.gameObject.SetActive(false);
                Destroy(piece.gameObject);
            }

            pieces.Clear();
            loose.Clear();
            site = NewSite();
            foreach (PieceState state in states)
            {
                TrackPiece piece = Instantiate(PrefabOf(state.Type), looseRoot);
                Show(piece, state, null);
                pieces.Add(piece);
                if (state.Place == PiecePlace.Fitted)
                {
                    site.AddFitted(piece.Placement);
                }
                else
                {
                    site.AddLoose(state.Type, CellsUnderKit(state.Type, piece.transform.position, piece.transform.rotation));
                    loose.Add(piece);
                }
            }

            // Whatever lies on another piece is higher than it, so the piles are laid from the ground up.
            loose.Sort((one, other) => one.transform.position.y.CompareTo(other.transform.position.y));
            SettleLoosePieces();
            site.MirrorBarriers(savedBarriers);
            ShowBarriers();
            RoadChanged?.Invoke();
        }

        /// <summary>Brings a new loose piece to the lot. Only for the host's own systems, never for players.</summary>
        internal TrackPiece AddLoose(TrackPieceType type, Vector3 position, float yaw)
        {
            TrackPiece piece = Instantiate(PrefabOf(type), looseRoot);
            LayDown(piece, position, yaw);
            Register(piece);
            SettleLoosePieces();
            return piece;
        }

        /// <summary>Freezes the road for the day. Refused unless it is one closed lap.</summary>
        internal BuildRefusal Lock()
        {
            BuildRefusal refusal = site.Lock();
            if (refusal == BuildRefusal.None)
            {
                RoadChanged?.Invoke();
            }

            return refusal;
        }

        internal void Unlock()
        {
            site.Unlock();
            RoadChanged?.Invoke();
        }

        public TrackReport Validate() => site.Validate();

        public TrackPiece CarriedBy(int player)
        {
            int carried = site.CarriedBy(player);
            return carried >= 0 ? pieces[carried] : null;
        }

        public bool IsFitted(TrackPiece piece) => site.IsFitted(NumberOf(piece));

        /// <summary>The number the rules and the other players know this piece by.</summary>
        public int NumberOf(TrackPiece piece) => pieces.IndexOf(piece);

        /// <summary>Null when there is no piece with this number.</summary>
        public TrackPiece PieceAt(int number) => number >= 0 && number < pieces.Count ? pieces[number] : null;

        public BuildRefusal CanTake(int player, TrackPiece piece) => site.CanTake(player, NumberOf(piece));

        public BuildRefusal CanFit(int player, GridCell cell, int quarterTurns) => site.CanFit(player, cell, quarterTurns);

        /// <summary>False while a player holds a piece, a barrier or a tool.</summary>
        public bool HandsAreFree(int player) => site.HandsAreFree(player);

        public bool CarriesBarrier(int player) => site.BarrierOf(player) >= 0;

        /// <summary>The barrier this player carries; null when there is none.</summary>
        public Barrier BarrierCarriedBy(int player) => BarrierWithNumber(site.BarrierOf(player));

        /// <summary>Whether this fitted corner has a barrier.</summary>
        public bool HasBarrier(PlacedTrackPiece corner) => site.BarrierAt(site.CornerAt(corner.Cell)) >= 0;

        /// <summary>The fitted corner on this cell; null when there is none.</summary>
        public TrackPiece CornerAt(GridCell cell) => PieceAt(site.CornerAt(cell));

        /// <summary>The number the rules and the other players know this barrier by.</summary>
        public int NumberOf(Barrier barrier) => barriers.IndexOf(barrier);

        /// <summary>Null when there is no barrier with this number.</summary>
        public Barrier BarrierWithNumber(int number) => number >= 0 && number < barriers.Count ? barriers[number] : null;

        /// <summary>Puts a new barrier on the stack. Only for the host's own systems, never for players.</summary>
        internal void AddBarrier()
        {
            site.AddBarrier();
            ShowBarriers();
        }

        public BuildRefusal CanTakeFromStack(int player) => site.CanTakeFromStack(player);
        public BuildRefusal CanFitBarrier(int player, GridCell cell) => site.CanFitBarrier(player, cell);
        public BuildRefusal CanTakeOff(int player, Barrier barrier) => site.CanTakeOffBarrier(player, NumberOf(barrier));

        public BuildRefusal RequestTakeFromStack(int player) => Shown(site.TakeFromStack(player));
        public BuildRefusal RequestPutOnStack(int player) => Shown(site.PutOnStack(player));
        public BuildRefusal RequestFitBarrier(int player, GridCell cell) => Shown(site.FitBarrier(player, cell));
        public BuildRefusal RequestTakeOff(int player, int barrier) => Shown(site.TakeOffBarrier(player, barrier));

        BuildRefusal Shown(BuildRefusal refusal)
        {
            if (refusal == BuildRefusal.None)
            {
                ShowBarriers();
            }

            return refusal;
        }

        /// <summary>Puts every barrier where the rules say it is.</summary>
        void ShowBarriers()
        {
            int stacked = 0;
            for (int i = 0; i < site.Barriers.Count; i++)
            {
                if (i == barriers.Count)
                {
                    barriers.Add(Instantiate(barrierPrefab, barrierStack));
                }

                BarrierRecord record = site.Barriers[i];
                Transform shown = barriers[i].transform;
                switch (record.Place)
                {
                    case BarrierPlace.Stacked:
                        shown.SetParent(barrierStack, false);
                        // Two piles side by side.
                        shown.SetLocalPositionAndRotation(new Vector3((stacked % 2 - 0.5f) * StackSpacing.x, stacked / 2 * StackSpacing.y, 0f), Quaternion.identity);
                        barriers[i].Show(BarrierShape.Kit, true);
                        stacked++;
                        break;
                    case BarrierPlace.Carried when HandsOf(record.Carrier) != null:
                        shown.SetParent(HandsOf(record.Carrier), false);
                        shown.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
                        barriers[i].Show(BarrierShape.Kit, false);
                        break;
                    case BarrierPlace.Fitted:
                        PlacedTrackPiece corner = site[record.Corner].Fitted;
                        shown.SetParent(transform, false);
                        PlaceBarrier(shown, corner);
                        barriers[i].Show(ShapeFor(corner), true);
                        break;
                }
            }
        }

        public static BarrierShape ShapeFor(PlacedTrackPiece corner) => corner.Type == TrackPieceType.WideCorner ? BarrierShape.Wide : BarrierShape.Tight;

        /// <summary>Lays something shaped like a barrier along the outside of a corner.</summary>
        /// <param name="barrier">A child of this object.</param>
        public static void PlaceBarrier(Transform barrier, PlacedTrackPiece corner)
        {
            PlacedTrackPiece place = TrackSite.BarrierPlacement(corner);
            barrier.SetLocalPositionAndRotation(
                new Vector3(place.Cell.X * TrackGrid.CellSize, 0f, place.Cell.Z * TrackGrid.CellSize),
                Quaternion.Euler(0f, place.Turns * 90f, 0f));
        }

        public BuildRefusal RequestTake(int player, TrackPiece piece, Transform hands)
        {
            int number = NumberOf(piece);
            bool wasFitted = site.IsFitted(number);
            BuildRefusal refusal = site.Take(player, number);
            if (refusal != BuildRefusal.None)
            {
                return refusal;
            }

            loose.Remove(piece);
            SetSolid(piece, false);
            Hold(piece, hands);
            SettleLoosePieces();
            if (wasFitted)
            {
                RoadChanged?.Invoke();
            }

            return refusal;
        }

        public BuildRefusal RequestFit(int player, GridCell cell, int quarterTurns)
        {
            TrackPiece piece = CarriedBy(player);
            BuildRefusal refusal = site.Fit(player, cell, quarterTurns);
            if (refusal != BuildRefusal.None)
            {
                return refusal;
            }

            piece.transform.SetParent(transform, false);
            piece.transform.localScale = Vector3.one;
            piece.Place(cell, quarterTurns);
            SetSolid(piece, true);
            RoadChanged?.Invoke();
            return refusal;
        }

        /// <summary>Whether the carried piece may be laid down with its middle at this spot.</summary>
        public BuildRefusal CanPutDown(int player, Vector3 position, float yaw)
        {
            TrackPiece piece = CarriedBy(player);
            if (piece == null)
            {
                return BuildRefusal.HandsEmpty;
            }

            Quaternion rotation = Quaternion.Euler(0f, yaw, 0f);
            Vector3 origin = position - rotation * KitMiddle(piece.Type);
            BuildRefusal refusal = site.CanPutDown(player, CellsUnderKit(piece.Type, origin, rotation));
            return refusal == BuildRefusal.None && IsBlocked(piece.Type, origin, rotation) ? BuildRefusal.NoRoom : refusal;
        }

        public BuildRefusal RequestPutDown(int player, Vector3 position, float yaw)
        {
            BuildRefusal refusal = CanPutDown(player, position, yaw);
            if (refusal != BuildRefusal.None)
            {
                return refusal;
            }

            TrackPiece piece = CarriedBy(player);
            LayDown(piece, position, yaw);
            site.PutDown(player, CellsUnderKit(piece.Type, piece.transform.position, piece.transform.rotation));
            loose.Add(piece);
            SetSolid(piece, true);
            SettleLoosePieces();
            return refusal;
        }

        /// <summary>
        /// Lays down what a player carries who has left: at their feet, or on the nearest free spot that can be
        /// reached from there. It never ends up on the road and is never lost.
        /// </summary>
        internal void LayDownNear(int player, Vector3 feet)
        {
            // Barriers have only one place to go back to.
            RequestPutOnStack(player);
            if (CarriedBy(player) == null)
            {
                return;
            }

            RequestPutDown(player, SpotNear(player, feet), 0f);
        }

        /// <summary>Where the piece this player carries would lie if they left now; nothing is moved.</summary>
        /// <returns>The place of its origin when it lies straight.</returns>
        internal Vector3 OriginNear(int player, Vector3 feet) => SpotNear(player, feet) - KitMiddle(CarriedBy(player).Type);

        Vector3 SpotNear(int player, Vector3 feet)
        {
            feet.y = transform.position.y;
            foreach (Vector3 spot in SpotsAround(feet))
            {
                if (CanPutDown(player, spot, 0f) == BuildRefusal.None)
                {
                    return spot;
                }
            }

            Debug.LogError($"{name}: no free spot for the piece of player {player}.", this);
            return feet;
        }

        static IEnumerable<Vector3> SpotsAround(Vector3 middle)
        {
            yield return middle;
            for (float radius = SearchStep; radius <= SearchRadius; radius += SearchStep)
            {
                int count = Mathf.CeilToInt(2f * Mathf.PI * radius / SearchStep);
                for (int i = 0; i < count; i++)
                {
                    Vector3 spot = middle + Quaternion.Euler(0f, 360f * i / count, 0f) * Vector3.forward * radius;
                    // Behind a wall nobody could pick it up again.
                    if (!Physics.Linecast(middle + Vector3.up, spot + Vector3.up, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                    {
                        yield return spot;
                    }
                }
            }
        }

        /// <summary>Takes pieces out of hands that are about to vanish; what becomes of them is decided elsewhere.</summary>
        internal void LetGo(Transform hands)
        {
            foreach (TrackPiece piece in hands.GetComponentsInChildren<TrackPiece>())
            {
                piece.transform.SetParent(looseRoot, true);
            }

            foreach (Barrier barrier in hands.GetComponentsInChildren<Barrier>())
            {
                barrier.transform.SetParent(barrierStack, true);
            }
        }

        /// <summary>Where every piece is now, in the order of their numbers.</summary>
        internal IEnumerable<PieceState> Describe()
        {
            for (int i = 0; i < pieces.Count; i++)
            {
                PieceRecord record = site[i];
                yield return new PieceState
                {
                    Type = record.Type,
                    Place = record.Place,
                    Carrier = record.Place == PiecePlace.Carried ? record.Carrier : 0,
                    CellX = record.Place == PiecePlace.Fitted ? record.Fitted.Cell.X : 0,
                    CellZ = record.Place == PiecePlace.Fitted ? record.Fitted.Cell.Z : 0,
                    Turns = record.Place == PiecePlace.Fitted ? record.Fitted.Turns : 0,
                    Position = record.Place == PiecePlace.Loose ? pieces[i].transform.position : Vector3.zero,
                    Yaw = record.Place == PiecePlace.Loose ? pieces[i].transform.eulerAngles.y : 0f,
                };
            }
        }

        /// <summary>Makes this lot look like the host's. Only for a copy that follows the host.</summary>
        internal void Mirror(IReadOnlyList<PieceState> states, IEnumerable<BarrierRecord> hostBarriers, bool isLocked)
        {
            bool roadChanged = isLocked != site.IsLocked;
            site.MirrorLock(isLocked);
            for (int i = 0; i < states.Count; i++)
            {
                PieceState state = states[i];
                Transform hands = state.Place == PiecePlace.Carried ? HandsOf(state.Carrier) : null;
                bool isSame = i < mirrored.Count && mirrored[i].Equals(state);
                if (isSame && (hands == null || pieces[i].transform.parent == hands))
                {
                    continue;
                }

                if (i == pieces.Count)
                {
                    pieces.Add(Instantiate(PrefabOf(state.Type), looseRoot));
                }
                else if (pieces[i].Type != state.Type)
                {
                    Destroy(pieces[i].gameObject);
                    pieces[i] = Instantiate(PrefabOf(state.Type), looseRoot);
                }

                roadChanged |= state.Place == PiecePlace.Fitted || (i < site.Count && site.IsFitted(i));
                Show(pieces[i], state, hands);
                var placement = new PlacedTrackPiece(state.Type, new GridCell(state.CellX, state.CellZ), state.Turns);
                site.Mirror(i, new PieceRecord(state.Type, state.Place, state.Carrier, placement), state.Place == PiecePlace.Loose
                    ? CellsUnderKit(state.Type, state.Position, Quaternion.Euler(0f, state.Yaw, 0f))
                    : Array.Empty<GridCell>());
                if (i == mirrored.Count)
                {
                    mirrored.Add(state);
                }
                else
                {
                    mirrored[i] = state;
                }
            }

            site.MirrorBarriers(hostBarriers);
            ShowBarriers();
            if (roadChanged)
            {
                RoadChanged?.Invoke();
            }
        }

        void Show(TrackPiece piece, PieceState state, Transform hands)
        {
            SetSolid(piece, state.Place != PiecePlace.Carried);
            switch (state.Place)
            {
                case PiecePlace.Carried when hands != null:
                    Hold(piece, hands);
                    break;
                case PiecePlace.Loose:
                    piece.transform.SetParent(looseRoot, false);
                    piece.transform.localScale = KitSize;
                    piece.transform.SetPositionAndRotation(state.Position, Quaternion.Euler(0f, state.Yaw, 0f));
                    break;
                case PiecePlace.Fitted:
                    piece.transform.SetParent(transform, false);
                    piece.transform.localScale = Vector3.one;
                    piece.Place(new GridCell(state.CellX, state.CellZ), state.Turns);
                    break;
            }
        }

        /// <summary>In the middle of the hands. The carrier's own game turns it further, to match the preview.</summary>
        void Hold(TrackPiece piece, Transform hands)
        {
            piece.transform.SetParent(hands, false);
            piece.transform.localScale = KitSize;
            piece.transform.SetLocalPositionAndRotation(-KitMiddle(piece.Type), Quaternion.identity);
        }

        TrackPiece PrefabOf(TrackPieceType type) => piecePrefabs.First(prefab => prefab.Type == type);

        /// <summary>Middle of a loose or carried piece, seen from its origin.</summary>
        public Vector3 KitMiddle(TrackPieceType type)
        {
            TrackPoint middle = TrackSite.MiddleOf(type);
            return new Vector3(middle.X, 0f, middle.Z) * settings.KitScale;
        }

        // Only the ground plan shrinks, so a carried piece stays thick enough to see and to stack.
        Vector3 KitSize => new Vector3(settings.KitScale, 1f, settings.KitScale);

        float KitWidth => TrackGrid.RoadWidth * settings.KitScale;

        void Register(TrackPiece piece)
        {
            site.AddLoose(piece.Type, CellsUnderKit(piece.Type, piece.transform.position, piece.transform.rotation));
            pieces.Add(piece);
            loose.Add(piece);
        }

        void LayDown(TrackPiece piece, Vector3 position, float yaw)
        {
            Quaternion rotation = Quaternion.Euler(0f, yaw, 0f);
            piece.transform.SetParent(looseRoot, false);
            piece.transform.localScale = KitSize;
            // The piece's own origin is at its entry; its middle goes where it was asked for.
            piece.transform.SetPositionAndRotation(position - rotation * KitMiddle(piece.Type), rotation);
        }

        /// <summary>Points along the middle of a kit's road, and the directions across it, in world space.</summary>
        IEnumerable<(Vector3 Centre, Vector3 Across)> KitOutline(TrackPieceType type, Vector3 origin, Quaternion rotation)
        {
            TrackPieceShape shape = TrackPieceShape.Of(type);
            for (int i = 0; i <= OutlineSteps; i++)
            {
                TrackPoint point = shape.PointAt(i / (float)OutlineSteps);
                TrackPoint across = shape.DirectionAt(i / (float)OutlineSteps).Rotated(1);
                yield return (
                    origin + rotation * new Vector3(point.X, 0f, point.Z) * settings.KitScale,
                    rotation * new Vector3(across.X, 0f, across.Z));
            }
        }

        /// <summary>
        /// The cells below the middle line of a loose piece. Its edges may touch the border of a cell, where a saved
        /// number can fall on either side.
        /// </summary>
        internal GridCell[] CellsUnderMiddle(TrackPieceType type, Vector3 origin, float yaw) => KitOutline(type, origin, Quaternion.Euler(0f, yaw, 0f))
            .Select(point => TrackPiece.NearestCell(transform.InverseTransformPoint(point.Centre)))
            .Distinct()
            .ToArray();

        GridCell[] CellsUnderKit(TrackPieceType type, Vector3 origin, Quaternion rotation)
        {
            var cells = new HashSet<GridCell>();
            foreach ((Vector3 centre, Vector3 across) in KitOutline(type, origin, rotation))
            {
                for (int side = -1; side <= 1; side++)
                {
                    Vector3 point = centre + across * (side * KitWidth * 0.5f);
                    cells.Add(TrackPiece.NearestCell(transform.InverseTransformPoint(point)));
                }
            }

            return cells.ToArray();
        }

        /// <summary>True when something other than track pieces stands where the kit would lie.</summary>
        bool IsBlocked(TrackPieceType type, Vector3 origin, Quaternion rotation)
        {
            float radius = KitWidth * 0.5f;
            Vector3 lift = Vector3.up * (radius + ObstacleClearance);
            return KitOutline(type, origin, rotation).Any(point => Physics
                .OverlapSphere(point.Centre + lift, radius, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                .Any(hit => hit.GetComponentInParent<TrackPiece>() == null));
        }

        /// <summary>Lets loose pieces rest on the ground or on earlier ones, so taking one from a pile leaves no gap.</summary>
        void SettleLoosePieces()
        {
            var settled = new List<(List<Vector3> Line, float Top)>();
            foreach (TrackPiece piece in loose)
            {
                Transform kit = piece.transform;
                kit.localScale = KitSize;
                Vector3 onGround = new Vector3(kit.position.x, looseRoot.position.y, kit.position.z);
                List<Vector3> line = KitOutline(piece.Type, onGround, kit.rotation).Select(point => point.Centre).ToList();
                float height = settled
                    .Where(other => other.Line.Any(theirs => line.Any(mine => (mine - theirs).sqrMagnitude < KitWidth * KitWidth)))
                    .Select(other => other.Top)
                    .DefaultIfEmpty(onGround.y)
                    .Max();
                kit.position = new Vector3(onGround.x, height, onGround.z);
                settled.Add((line, height + ThicknessOf(piece)));
            }
        }

        static float ThicknessOf(TrackPiece piece)
        {
            return piece.GetComponentsInChildren<MeshFilter>().Max(part => part.sharedMesh.bounds.max.y);
        }

        static void SetSolid(TrackPiece piece, bool solid)
        {
            foreach (Collider part in piece.GetComponentsInChildren<Collider>(true))
            {
                part.enabled = solid;
            }
        }
    }
}
