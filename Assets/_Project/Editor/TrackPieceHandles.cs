using TrackTycoon.Core.Track;
using TrackTycoon.Gameplay.Track;
using UnityEditor;
using UnityEngine;

namespace TrackTycoon.EditorTools
{
    /// <summary>
    /// Replaces the move and rotate handles of a selected track piece with ones that only stop on the
    /// grid, so a piece is never left between cells.
    /// </summary>
    [InitializeOnLoad]
    static class TrackPieceHandles
    {
        static bool hidingDefaultHandles;

        static TrackPieceHandles()
        {
            SceneView.duringSceneGui += OnSceneGui;
        }

        static void OnSceneGui(SceneView view)
        {
            TrackPiece piece = SelectedPiece();
            bool rotating = Tools.current == Tool.Rotate;
            bool useGridHandles = piece != null && (rotating || Tools.current is Tool.Move or Tool.Transform);
            HideDefaultHandles(useGridHandles);
            if (!useGridHandles)
            {
                return;
            }

            if (rotating)
            {
                DrawTurnButtons(piece);
            }
            else
            {
                DrawMoveHandle(piece);
            }
        }

        static TrackPiece SelectedPiece()
        {
            GameObject active = Selection.activeGameObject;
            if (active == null || Selection.count != 1 || !active.TryGetComponent(out TrackPiece piece))
            {
                return null;
            }

            Transform parent = piece.transform.parent;
            return parent != null && parent.TryGetComponent(out TrackLayout _) ? piece : null;
        }

        static void HideDefaultHandles(bool hide)
        {
            // Only undo our own hiding; another tool may be hiding the handles for its own reasons.
            if (hide != hidingDefaultHandles)
            {
                hidingDefaultHandles = hide;
                Tools.hidden = hide;
            }
        }

        static void DrawMoveHandle(TrackPiece piece)
        {
            Transform layout = piece.transform.parent;
            EditorGUI.BeginChangeCheck();
            Vector3 moved = Handles.PositionHandle(piece.transform.position, layout.rotation);
            if (!EditorGUI.EndChangeCheck())
            {
                return;
            }

            GridCell cell = TrackPiece.NearestCell(layout.InverseTransformPoint(moved));
            PlacedTrackPiece placement = piece.Placement;
            if (cell != placement.Cell)
            {
                TrackBuilding.Place(piece, cell, placement.Turns, "Move track piece");
            }
        }

        static void DrawTurnButtons(TrackPiece piece)
        {
            Vector3 position = piece.transform.position + Vector3.up;
            float size = HandleUtility.GetHandleSize(position);
            Vector3 aside = SceneView.currentDrawingSceneView.camera.transform.right * size;
            DrawTurnButton(piece, position - aside, size, -1, "Turn left");
            DrawTurnButton(piece, position + aside, size, 1, "Turn right");
        }

        static void DrawTurnButton(TrackPiece piece, Vector3 position, float size, int quarterTurns, string label)
        {
            Handles.color = Color.yellow;
            if (Handles.Button(position, Quaternion.identity, size * 0.3f, size * 0.35f, Handles.SphereHandleCap))
            {
                TrackBuilding.Rotate(piece, quarterTurns);
            }

            Handles.Label(position, label, EditorStyles.whiteBoldLabel);
        }
    }
}
