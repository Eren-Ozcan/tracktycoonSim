using System.Linq;
using TrackTycoon.Core.Track;
using TrackTycoon.Gameplay.Karts;
using TrackTycoon.Gameplay.Track;
using UnityEditor;
using UnityEngine;

namespace TrackTycoon.EditorTools
{
    /// <summary>Builds tracks in the editor: adds pieces to the open end, turns them and shows what is missing.</summary>
    public sealed class TrackBuilderWindow : EditorWindow
    {
        [SerializeField] TrackLayout layout;

        [MenuItem("Track Tycoon/Track Builder")]
        static void Open()
        {
            GetWindow<TrackBuilderWindow>("Track Builder");
        }

        void OnHierarchyChange() => Repaint();
        void OnSelectionChange() => Repaint();
        void OnInspectorUpdate() => Repaint();

        void OnGUI()
        {
            TrackPiece selected = SelectedPiece();
            FollowSelection(selected);

            layout = (TrackLayout)EditorGUILayout.ObjectField("Track", layout, typeof(TrackLayout), true);
            if (layout == null)
            {
                EditorGUILayout.HelpBox("Select a track in the scene or create a new one.", MessageType.Info);
                if (GUILayout.Button("New track"))
                {
                    layout = TrackBuilding.CreateLayout();
                    Selection.activeGameObject = layout.gameObject;
                }

                return;
            }

            DrawStatus(layout.Validate());
            if (layout.GetComponent<KartFleet>() == null && GUILayout.Button("Add AI karts"))
            {
                TrackBuilding.AddKarts(layout);
            }

            EditorGUILayout.LabelField("Add to the open end", EditorStyles.boldLabel);
            AddButton("Start line", TrackPieceType.StartLine, selected);
            using (new EditorGUILayout.HorizontalScope())
            {
                AddButton("Straight", TrackPieceType.Straight, selected);
                AddButton("Long straight", TrackPieceType.LongStraight, selected);
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                AddButton("Left corner", TrackPieceType.CornerLeft, selected);
                AddButton("Right corner", TrackPieceType.CornerRight, selected);
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                AddButton("Wide left", TrackPieceType.WideCorner, selected, byExit: true);
                AddButton("Wide right", TrackPieceType.WideCorner, selected);
            }

            EditorGUILayout.Space();
            using (new EditorGUI.DisabledScope(selected == null))
            {
                EditorGUILayout.LabelField("Selected piece", EditorStyles.boldLabel);
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("Turn left"))
                    {
                        TrackBuilding.Rotate(selected, -1);
                    }

                    if (GUILayout.Button("Turn right"))
                    {
                        TrackBuilding.Rotate(selected, 1);
                    }
                }

                if (GUILayout.Button("Remove"))
                {
                    Undo.DestroyObjectImmediate(selected.gameObject);
                    GUIUtility.ExitGUI();
                }
            }
        }

        void AddButton(string label, TrackPieceType type, TrackPiece selected, bool byExit = false)
        {
            if (!GUILayout.Button(label))
            {
                return;
            }

            TrackPiece added = TrackBuilding.AddPiece(layout, type, selected, byExit);
            if (added != null)
            {
                Selection.activeGameObject = added.gameObject;
            }
        }

        void FollowSelection(TrackPiece selected)
        {
            GameObject active = Selection.activeGameObject;
            TrackLayout chosen = selected != null
                ? selected.GetComponentInParent<TrackLayout>()
                : active != null ? active.GetComponent<TrackLayout>() : null;
            if (chosen != null)
            {
                layout = chosen;
            }
        }

        /// <summary>The scene piece the selection belongs to; clicking its mesh selects a child object.</summary>
        static TrackPiece SelectedPiece()
        {
            GameObject active = Selection.activeGameObject;
            if (active == null || EditorUtility.IsPersistent(active))
            {
                return null;
            }

            TrackPiece piece = active.GetComponentInParent<TrackPiece>();
            return piece != null && piece.GetComponentInParent<TrackLayout>() != null ? piece : null;
        }

        static void DrawStatus(TrackReport report)
        {
            if (report.IsValid)
            {
                EditorGUILayout.HelpBox($"Closed lap, {report.Lap.Count} pieces.", MessageType.Info);
                return;
            }

            string problems = string.Join("\n", report.Issues
                .GroupBy(issue => issue.Kind)
                .Select(group => "• " + Describe(group.Key, group.Count())));
            EditorGUILayout.HelpBox("Not a closed lap yet:\n" + problems, MessageType.Warning);
        }

        static string Describe(TrackIssueKind kind, int count)
        {
            switch (kind)
            {
                case TrackIssueKind.NoPieces: return "No pieces.";
                case TrackIssueKind.Overlap: return $"Overlapping pieces: {count} (red cells).";
                case TrackIssueKind.OpenEnd: return $"Open ends: {count} (red balls).";
                case TrackIssueKind.SeparatePiece: return $"Pieces not joined to the main track: {count} (orange cells).";
                case TrackIssueKind.MissingStartLine: return "No start line.";
                case TrackIssueKind.ExtraStartLine: return $"Extra start lines: {count} (orange cells).";
                default: return kind.ToString();
            }
        }
    }
}
