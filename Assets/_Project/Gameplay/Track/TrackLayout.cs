using System.Collections.Generic;
using System.Linq;
using TrackTycoon.Core.Track;
using UnityEngine;

namespace TrackTycoon.Gameplay.Track
{
    /// <summary>The parent of a track's pieces. Its own transform is the origin of the grid.</summary>
    [DisallowMultipleComponent]
    public sealed class TrackLayout : MonoBehaviour
    {
        /// <summary>The active pieces directly under this object, in hierarchy order.</summary>
        public List<TrackPiece> GetPieces()
        {
            var pieces = new List<TrackPiece>();
            foreach (Transform child in transform)
            {
                if (child.gameObject.activeInHierarchy && child.TryGetComponent(out TrackPiece piece))
                {
                    pieces.Add(piece);
                }
            }

            return pieces;
        }

        /// <summary>Piece indexes in the report refer to <see cref="GetPieces"/>.</summary>
        public TrackReport Validate()
        {
            return TrackValidator.Validate(GetPieces().Select(piece => piece.Placement).ToList());
        }

#if UNITY_EDITOR
        const float GizmoHeight = 0.2f;
        const int CurveSteps = 12;

        void OnDrawGizmos()
        {
            List<PlacedTrackPiece> pieces = GetPieces().Select(piece => piece.Placement).ToList();
            if (pieces.Count == 0)
            {
                return;
            }

            TrackReport report = TrackValidator.Validate(pieces);
            Gizmos.matrix = transform.localToWorldMatrix;

            Gizmos.color = report.IsValid ? Color.green : Color.yellow;
            foreach (PlacedTrackPiece piece in pieces)
            {
                DrawCentreLine(piece);
                if (piece.Type == TrackPieceType.StartLine)
                {
                    DrawStartArrow(piece);
                }
            }

            // Overlaps last, so their red stays on top of the orange of a separate piece.
            foreach (TrackIssue issue in report.Issues.OrderBy(issue => issue.Kind == TrackIssueKind.Overlap))
            {
                DrawIssue(issue, pieces);
            }

            Gizmos.matrix = Matrix4x4.identity;
        }

        static void DrawIssue(TrackIssue issue, List<PlacedTrackPiece> pieces)
        {
            switch (issue.Kind)
            {
                case TrackIssueKind.OpenEnd:
                    Gizmos.color = Color.red;
                    Gizmos.DrawSphere(ToVector(issue.Port.Position), 0.5f);
                    break;
                case TrackIssueKind.Overlap:
                    Gizmos.color = new Color(1f, 0f, 0f, 0.8f);
                    DrawCell(issue.Cell, 0.1f);
                    break;
                case TrackIssueKind.SeparatePiece:
                case TrackIssueKind.ExtraStartLine:
                    Gizmos.color = new Color(1f, 0.5f, 0f, 0.35f);
                    foreach (GridCell cell in pieces[issue.PieceIndex].OccupiedCells())
                    {
                        DrawCell(cell);
                    }

                    break;
            }
        }

        static void DrawCentreLine(PlacedTrackPiece piece)
        {
            for (int i = 0; i < CurveSteps; i++)
            {
                Gizmos.DrawLine(
                    ToVector(piece.PointAt(i / (float)CurveSteps)),
                    ToVector(piece.PointAt((i + 1) / (float)CurveSteps)));
            }
        }

        static void DrawStartArrow(PlacedTrackPiece piece)
        {
            Vector3 tip = ToVector(piece.PointAt(0.9f));
            Vector3 forward = ToDirection(piece.DirectionAt(0.9f));
            Vector3 side = Vector3.Cross(Vector3.up, forward);
            Gizmos.DrawLine(tip, tip - forward + side * 0.7f);
            Gizmos.DrawLine(tip, tip - forward - side * 0.7f);
        }

        static void DrawCell(GridCell cell, float raise = 0f)
        {
            Gizmos.DrawCube(
                ToVector(TrackPoint.CentreOf(cell)) + Vector3.up * raise,
                new Vector3(TrackGrid.CellSize * 0.95f, 0.1f, TrackGrid.CellSize * 0.95f));
        }

        static Vector3 ToVector(TrackPoint point) => new Vector3(point.X, GizmoHeight, point.Z);
        static Vector3 ToDirection(TrackPoint direction) => new Vector3(direction.X, 0f, direction.Z);
#endif
    }
}
