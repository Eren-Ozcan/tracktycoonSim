using System;
using TrackTycoon.Core.Building;
using TrackTycoon.Core.Track;
using Unity.Netcode;
using UnityEngine;

namespace TrackTycoon.Gameplay.Building
{
    /// <summary>One piece as the host tells the other players about it. Values that do not matter for its place are zero.</summary>
    public struct PieceState : INetworkSerializeByMemcpy, IEquatable<PieceState>
    {
        public TrackPieceType Type;
        public PiecePlace Place;
        public int Carrier;
        public int CellX;
        public int CellZ;
        public int Turns;
        public Vector3 Position;
        public float Yaw;

        public bool Equals(PieceState other)
        {
            return Type == other.Type && Place == other.Place && Carrier == other.Carrier
                && CellX == other.CellX && CellZ == other.CellZ && Turns == other.Turns
                && Position.Equals(other.Position) && Yaw == other.Yaw;
        }

        public override bool Equals(object other) => other is PieceState state && Equals(state);

        public override int GetHashCode() => HashCode.Combine(Type, Place, Carrier, CellX, CellZ, Turns, Position, Yaw);
    }
}
