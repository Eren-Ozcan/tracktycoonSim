using System.Collections.Generic;
using System.Linq;
using TrackTycoon.Core.Track;
using TrackTycoon.Gameplay.Karts;
using TrackTycoon.Gameplay.Track;
using UnityEditor;
using UnityEngine;

namespace TrackTycoon.EditorTools
{
    /// <summary>The editing steps behind the Track Builder window. Every step can be undone.</summary>
    public static class TrackBuilding
    {
        public const string KartPrefabPath = "Assets/_Project/Prefabs/Karts/Kart.prefab";

        /// <summary>A new empty track with AI karts, which start driving in Play mode once the lap is closed.</summary>
        public static TrackLayout CreateLayout()
        {
            var layoutObject = new GameObject("Track");
            Undo.RegisterCreatedObjectUndo(layoutObject, "Create track");
            var layout = layoutObject.AddComponent<TrackLayout>();
            AddKarts(layout);
            return layout;
        }

        public static void AddKarts(TrackLayout layout)
        {
            var serialized = new SerializedObject(Undo.AddComponent<KartFleet>(layout.gameObject));
            serialized.FindProperty("kartPrefab").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Kart>(KartPrefabPath);
            serialized.ApplyModifiedProperties();
        }

        /// <summary>
        /// Adds a piece to an open end: one of <paramref name="after"/> if it has any, otherwise the last
        /// one in the layout. With no open end the piece goes to a free spot beside the track.
        /// </summary>
        public static TrackPiece AddPiece(TrackLayout layout, TrackPieceType type, TrackPiece after = null, bool byExit = false)
        {
            string path = GreyboxTrackPieces.PrefabPath(type);
            var prefab = AssetDatabase.LoadAssetAtPath<TrackPiece>(path);
            if (prefab == null)
            {
                Debug.LogError($"No track piece prefab at {path}. Run Track Tycoon > Build Missing Grey-box Pieces.");
                return null;
            }

            PlacedTrackPiece placement = NextPlacement(layout, type, after, byExit);
            var piece = (TrackPiece)PrefabUtility.InstantiatePrefab(prefab, layout.transform);
            piece.Place(placement.Cell, placement.Turns);
            Undo.RegisterCreatedObjectUndo(piece.gameObject, "Add track piece");
            return piece;
        }

        public static void Rotate(TrackPiece piece, int quarterTurns)
        {
            PlacedTrackPiece placement = piece.Placement;
            Place(piece, placement.Cell, placement.Turns + quarterTurns, "Rotate track piece");
        }

        public static void Place(TrackPiece piece, GridCell cell, int quarterTurns, string undoName)
        {
            Undo.RecordObject(piece.transform, undoName);
            piece.Place(cell, quarterTurns);
            PrefabUtility.RecordPrefabInstancePropertyModifications(piece.transform);
        }

        static PlacedTrackPiece NextPlacement(TrackLayout layout, TrackPieceType type, TrackPiece after, bool byExit)
        {
            List<TrackPiece> pieces = layout.GetPieces();
            if (pieces.Count == 0)
            {
                return new PlacedTrackPiece(type, new GridCell(0, 0), 0);
            }

            List<TrackIssue> openEnds = layout.Validate().Issues
                .Where(issue => issue.Kind == TrackIssueKind.OpenEnd)
                .ToList();
            if (openEnds.Count > 0)
            {
                int preferred = pieces.IndexOf(after);
                // Each piece reports its entry before its exit, so the last match is the exit when both are open.
                int choice = openEnds.FindLastIndex(issue => issue.PieceIndex == preferred);
                TrackIssue end = openEnds[choice >= 0 ? choice : openEnds.Count - 1];
                return PlacedTrackPiece.JoinedTo(end.Port, type, byExit);
            }

            // A left corner reaches one cell to its left, so three cells to the right always clear the track.
            List<GridCell> occupied = pieces.SelectMany(piece => piece.Placement.OccupiedCells()).ToList();
            return new PlacedTrackPiece(type, new GridCell(occupied.Max(cell => cell.X) + 3, occupied.Min(cell => cell.Z)), 0);
        }
    }
}
