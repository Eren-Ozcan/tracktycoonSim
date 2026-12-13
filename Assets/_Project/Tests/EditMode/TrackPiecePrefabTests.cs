using System;
using System.Linq;
using NUnit.Framework;
using TrackTycoon.Core.Track;
using TrackTycoon.EditorTools;
using TrackTycoon.Gameplay.Track;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TrackTycoon.Tests
{
    public class TrackPiecePrefabTests
    {
        static readonly TrackPieceType[] AllTypes = (TrackPieceType[])Enum.GetValues(typeof(TrackPieceType));

        [SetUp]
        public void SetUp()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        }

        [TestCaseSource(nameof(AllTypes))]
        public void CollisionMesh_ReachesBothPorts_AcrossTheFullRoad(TrackPieceType type)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<TrackPiece>(GreyboxTrackPieces.PrefabPath(type));
            Assert.That(prefab, Is.Not.Null);
            Assert.That(prefab.Type, Is.EqualTo(type));

            Vector3[] vertices = prefab.GetComponentInChildren<MeshCollider>().sharedMesh.vertices;
            var placed = new PlacedTrackPiece(type, new GridCell(0, 0), 0);
            foreach (float t in new[] { 0f, 1f })
            {
                TrackPoint centre = placed.PointAt(t);
                TrackPoint right = placed.DirectionAt(t).Rotated(1) * (TrackGrid.RoadWidth * 0.5f);
                foreach (TrackPoint edge in new[] { centre + right, centre + right * -1f })
                {
                    float nearest = vertices.Min(v => new TrackPoint(v.x, v.z).DistanceTo(edge));
                    Assert.That(nearest, Is.LessThan(0.001f), $"No vertex at road edge {edge}");
                }
            }
        }

        [TestCaseSource(nameof(AllTypes))]
        public void Placement_SurvivesTheTransform(TrackPieceType type)
        {
            TrackLayout layout = TrackBuilding.CreateLayout();
            layout.transform.SetPositionAndRotation(new Vector3(13f, 0f, -7f), Quaternion.Euler(0f, 30f, 0f));
            TrackPiece piece = TrackBuilding.AddPiece(layout, type);
            for (int turns = 0; turns < 4; turns++)
            {
                piece.Place(new GridCell(-3, 5), turns);
                PlacedTrackPiece placement = piece.Placement;
                Assert.That((placement.Type, placement.Cell, placement.Turns), Is.EqualTo((type, new GridCell(-3, 5), turns)));
            }
        }

        [Test]
        public void AddingPiecesOneByOne_ClosesALap()
        {
            TrackLayout layout = TrackBuilding.CreateLayout();
            TrackPiece last = TrackBuilding.AddPiece(layout, TrackPieceType.StartLine);
            // A left-hand lap: wide corners joined by their exit turn left.
            last = TrackBuilding.AddPiece(layout, TrackPieceType.CornerLeft, last);
            last = TrackBuilding.AddPiece(layout, TrackPieceType.WideCorner, last, byExit: true);
            last = TrackBuilding.AddPiece(layout, TrackPieceType.Straight, last);
            last = TrackBuilding.AddPiece(layout, TrackPieceType.CornerLeft, last);
            Assert.That(layout.Validate().Has(TrackIssueKind.OpenEnd), Is.True);
            TrackBuilding.AddPiece(layout, TrackPieceType.WideCorner, last, byExit: true);

            TrackReport report = layout.Validate();
            Assert.That(report.IsValid, Is.True, string.Join("; ", report.Issues));
        }

        [Test]
        public void TurningAPiece_BreaksTheLap_AndUndoRestoresIt()
        {
            TrackLayout layout = SmallLap();
            Undo.IncrementCurrentGroup();

            TrackBuilding.Rotate(layout.GetPieces()[3], 1);
            Undo.FlushUndoRecordObjects();
            Assert.That(layout.Validate().Has(TrackIssueKind.OpenEnd), Is.True);

            Undo.PerformUndo();
            Assert.That(layout.Validate().IsValid, Is.True);
        }

        [Test]
        public void AddingToAClosedLap_DoesNotOverlapIt()
        {
            TrackLayout layout = SmallLap();
            foreach (TrackPieceType type in AllTypes)
            {
                TrackPiece extra = TrackBuilding.AddPiece(layout, type);
                TrackReport report = layout.Validate();
                Assert.That(report.Has(TrackIssueKind.Overlap), Is.False, type.ToString());
                Assert.That(report.Has(TrackIssueKind.SeparatePiece), Is.True, type.ToString());
                UnityEngine.Object.DestroyImmediate(extra.gameObject);
            }
        }

        static TrackLayout SmallLap()
        {
            TrackLayout layout = TrackBuilding.CreateLayout();
            foreach (TrackPieceType type in new[]
            {
                TrackPieceType.StartLine, TrackPieceType.CornerRight, TrackPieceType.CornerRight,
                TrackPieceType.Straight, TrackPieceType.CornerRight, TrackPieceType.CornerRight,
            })
            {
                TrackBuilding.AddPiece(layout, type);
            }

            Assert.That(layout.Validate().IsValid, Is.True);
            return layout;
        }
    }
}
