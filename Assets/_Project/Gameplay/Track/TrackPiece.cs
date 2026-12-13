using TrackTycoon.Core.Track;
using UnityEngine;

namespace TrackTycoon.Gameplay.Track
{
    /// <summary>
    /// A track piece in the scene. Its place on the grid is its local transform under a
    /// <see cref="TrackLayout"/>; there is no second copy of it to keep in step.
    /// </summary>
    [DisallowMultipleComponent]
    [SelectionBase]
    public sealed class TrackPiece : MonoBehaviour
    {
        [SerializeField] TrackPieceType type;

        public TrackPieceType Type => type;

        /// <summary>The nearest grid placement for the current local position and rotation.</summary>
        public PlacedTrackPiece Placement => new PlacedTrackPiece(
            type,
            NearestCell(transform.localPosition),
            Mathf.RoundToInt(transform.localEulerAngles.y / 90f));

        public void Place(GridCell cell, int quarterTurns)
        {
            transform.localPosition = new Vector3(cell.X * TrackGrid.CellSize, 0f, cell.Z * TrackGrid.CellSize);
            transform.localRotation = Quaternion.Euler(0f, QuarterTurns.Normalize(quarterTurns) * 90f, 0f);
        }

        /// <summary>The cell nearest to a position in the layout's local space.</summary>
        public static GridCell NearestCell(Vector3 localPosition)
        {
            return new GridCell(
                Mathf.RoundToInt(localPosition.x / TrackGrid.CellSize),
                Mathf.RoundToInt(localPosition.z / TrackGrid.CellSize));
        }
    }
}
