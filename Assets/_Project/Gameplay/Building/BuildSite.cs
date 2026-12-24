using System;
using System.Collections.Generic;
using System.Linq;
using TrackTycoon.Core.Building;
using TrackTycoon.Core.Track;
using TrackTycoon.Gameplay.Track;
using UnityEngine;

namespace TrackTycoon.Gameplay.Building
{
    /// <summary>
    /// The one place where the track changes during play. Players ask, the site checks the rules in
    /// <see cref="TrackSite"/> and moves the objects. Fitted pieces are children of the layout, loose ones
    /// of <see cref="looseRoot"/>, carried ones of the carrier's hands.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(TrackLayout))]
    public sealed class BuildSite : MonoBehaviour
    {
        const int OutlineSteps = 16;
        const float ObstacleClearance = 0.05f;

        [SerializeField] BuildSettings settings;
        [SerializeField] LotArea lot;
        [SerializeField] Transform looseRoot;
        [Tooltip("One prefab of every piece type, for pieces that arrive during play.")]
        [SerializeField] TrackPiece[] piecePrefabs;

        readonly List<TrackPiece> pieces = new List<TrackPiece>();
        /// <summary>Loose pieces in the order they were laid down, so a later one rests on an earlier one.</summary>
        readonly List<TrackPiece> loose = new List<TrackPiece>();
        TrackSite site;

        /// <summary>Raised after the road or its lock has changed.</summary>
        public event Action RoadChanged;

        public BuildSettings Settings => settings;
        public LotArea Lot => lot;
        public bool IsLocked => site.IsLocked;
        public bool SomeoneCarries => site.SomeoneCarries;

        void Awake()
        {
            site = new TrackSite(lot);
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

        /// <summary>Brings a new loose piece to the lot. Only for the host's own systems, never for players.</summary>
        internal TrackPiece AddLoose(TrackPieceType type, Vector3 position, float yaw)
        {
            TrackPiece piece = Instantiate(piecePrefabs.First(prefab => prefab.Type == type), looseRoot);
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

        public BuildRefusal CanTake(int player, TrackPiece piece) => site.CanTake(player, NumberOf(piece));

        public BuildRefusal CanFit(int player, GridCell cell, int quarterTurns) => site.CanFit(player, cell, quarterTurns);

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
            piece.transform.SetParent(hands, false);
            piece.transform.localScale = KitSize;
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

        /// <summary>Middle of a loose or carried piece, seen from its origin.</summary>
        public Vector3 KitMiddle(TrackPieceType type)
        {
            TrackPoint middle = TrackSite.MiddleOf(type);
            return new Vector3(middle.X, 0f, middle.Z) * settings.KitScale;
        }

        // Only the ground plan shrinks, so a carried piece stays thick enough to see and to stack.
        Vector3 KitSize => new Vector3(settings.KitScale, 1f, settings.KitScale);

        float KitWidth => TrackGrid.RoadWidth * settings.KitScale;

        int NumberOf(TrackPiece piece) => pieces.IndexOf(piece);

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
