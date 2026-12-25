using System;
using TrackTycoon.Core.Track;
using TrackTycoon.Gameplay.Session;
using TrackTycoon.Gameplay.Track;
using UnityEngine;

namespace TrackTycoon.Visuals
{
    /// <summary>
    /// Shows another player standing, carrying, working with a tool or driving. Sits on the part of the player that
    /// only the others see, and only looks: who does what is read from the lot.
    /// </summary>
    public sealed class StaffPose : MonoBehaviour
    {
        [Serializable]
        public struct Pose
        {
            public Mesh Body;
            [Tooltip("Takes the player's colour.")]
            public Mesh Shirt;
        }

        [SerializeField] MeshFilter body;
        [SerializeField] MeshFilter shirt;
        [SerializeField] Pose standing;
        [SerializeField] Pose carrying;
        [Tooltip("For a corner whose road lies to the left of the hands.")]
        [SerializeField] Pose carryingLeft;
        [SerializeField] Pose carryingRight;
        [SerializeField] Pose carryingBarrier;
        [Tooltip("With a tool.")]
        [SerializeField] Pose holding;
        [SerializeField] Pose driving;

        PlayerBody person;

        public void SetUp(MeshFilter bodyFilter, MeshFilter shirtFilter, Pose stand, Pose carry, Pose carryLeft, Pose carryRight, Pose carryBarrier, Pose hold, Pose drive)
        {
            body = bodyFilter;
            shirt = shirtFilter;
            standing = stand;
            carrying = carry;
            carryingLeft = carryLeft;
            carryingRight = carryRight;
            carryingBarrier = carryBarrier;
            holding = hold;
            driving = drive;
        }

        void Awake() => person = GetComponentInParent<PlayerBody>();

        void LateUpdate()
        {
            Pose now = Now();
            if (body.sharedMesh != now.Body)
            {
                body.sharedMesh = now.Body;
                shirt.sharedMesh = now.Shirt;
            }
        }

        Pose Now()
        {
            LotSession lot = person.Lot;
            if (lot == null)
            {
                return standing;
            }

            if (lot.PlayerKart.Rider == person.Number)
            {
                return driving;
            }

            TrackPiece piece = lot.Site.CarriedBy(person.Number);
            if (piece != null)
            {
                return CarryingOf(piece.Type);
            }

            if (lot.Site.CarriesBarrier(person.Number))
            {
                return carryingBarrier;
            }

            return lot.Day.Workshop.HeldBy(person.Number).HasValue ? holding : standing;
        }

        Pose CarryingOf(TrackPieceType piece)
        {
            switch (piece)
            {
                // The road bends around the empty corner of the footprint, so at the hands it lies on the other side.
                case TrackPieceType.CornerRight:
                case TrackPieceType.WideCorner: return carryingLeft;
                case TrackPieceType.CornerLeft: return carryingRight;
                default: return carrying;
            }
        }
    }
}
