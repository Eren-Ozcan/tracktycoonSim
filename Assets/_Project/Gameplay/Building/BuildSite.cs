using System;
using System.Collections.Generic;
using System.Linq;
using TrackTycoon.Core.Building;
using TrackTycoon.Core.Track;
using TrackTycoon.Gameplay.Karts;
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
    [RequireComponent(typeof(TrackLayout), typeof(KartFleet))]
    public sealed class BuildSite : MonoBehaviour
    {
        [SerializeField] BuildSettings settings;
        [SerializeField] LotArea lot;
        [SerializeField] Transform looseRoot;

        readonly List<TrackPiece> pieces = new List<TrackPiece>();
        TrackSite site;
        KartFleet fleet;

        /// <summary>Raised after the road or its lock has changed.</summary>
        public event Action RoadChanged;

        public BuildSettings Settings => settings;
        public LotArea Lot => lot;
        public bool KartsAreDriving => site.IsLocked;

        void Awake()
        {
            fleet = GetComponent<KartFleet>();
            site = new TrackSite(lot);
            foreach (TrackPiece piece in GetComponent<TrackLayout>().GetPieces())
            {
                site.AddFitted(piece.Placement);
                pieces.Add(piece);
            }

            foreach (TrackPiece piece in looseRoot.GetComponentsInChildren<TrackPiece>())
            {
                site.AddLoose(piece.Type, CellAt(piece.transform.position));
                pieces.Add(piece);
            }

            SettleLoosePieces();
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

        public BuildRefusal RequestPutDown(int player, Vector3 position, float yaw)
        {
            TrackPiece piece = CarriedBy(player);
            BuildRefusal refusal = site.PutDown(player, CellAt(position));
            if (refusal != BuildRefusal.None)
            {
                return refusal;
            }

            piece.transform.SetParent(looseRoot, false);
            Quaternion rotation = Quaternion.Euler(0f, yaw, 0f);
            piece.transform.localScale = KitSize;
            // The piece's own origin is at its entry; put its middle where the player wants it.
            piece.transform.SetPositionAndRotation(position - rotation * KitMiddle(piece.Type), rotation);
            SetSolid(piece, true);
            SettleLoosePieces();
            return refusal;
        }

        /// <summary>Starts the karts on a closed lap and locks the road, or sends them away and unlocks it.</summary>
        public BuildRefusal RequestToggleKarts()
        {
            if (site.IsLocked)
            {
                fleet.Close();
                site.Unlock();
            }
            else
            {
                BuildRefusal refusal = site.Lock();
                if (refusal != BuildRefusal.None)
                {
                    return refusal;
                }

                fleet.Open();
            }

            RoadChanged?.Invoke();
            return BuildRefusal.None;
        }

        /// <summary>Middle of a loose or carried piece, seen from its origin.</summary>
        public Vector3 KitMiddle(TrackPieceType type)
        {
            TrackPoint middle = TrackSite.MiddleOf(type);
            return new Vector3(middle.X, 0f, middle.Z) * settings.KitScale;
        }

        // Only the ground plan shrinks, so a carried piece stays thick enough to see and to stack.
        Vector3 KitSize => new Vector3(settings.KitScale, 1f, settings.KitScale);

        GridCell CellAt(Vector3 worldPosition) => TrackPiece.NearestCell(transform.InverseTransformPoint(worldPosition));

        int NumberOf(TrackPiece piece) => pieces.IndexOf(piece);

        /// <summary>Lets loose pieces rest on the ground or on each other, so taking one from a pile leaves no gap.</summary>
        void SettleLoosePieces()
        {
            var settled = new List<Bounds>();
            foreach (TrackPiece piece in looseRoot.GetComponentsInChildren<TrackPiece>().OrderBy(piece => piece.transform.position.y).ToList())
            {
                piece.transform.localScale = KitSize;
                Bounds bounds = piece.GetComponentInChildren<Renderer>().bounds;
                float height = looseRoot.position.y;
                foreach (Bounds other in settled)
                {
                    bool above = bounds.min.x < other.max.x && bounds.max.x > other.min.x
                        && bounds.min.z < other.max.z && bounds.max.z > other.min.z;
                    if (above)
                    {
                        height = Mathf.Max(height, other.max.y);
                    }
                }

                Vector3 position = piece.transform.position;
                bounds.center += Vector3.up * (height - position.y);
                piece.transform.position = new Vector3(position.x, height, position.z);
                settled.Add(bounds);
            }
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
