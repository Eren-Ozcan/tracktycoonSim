using System;
using System.Linq;
using NUnit.Framework;
using TrackTycoon.Core.Track;
using TrackTycoon.EditorTools;
using TrackTycoon.Gameplay.Karts;
using UnityEditor;
using UnityEngine;

namespace TrackTycoon.Tests
{
    /// <summary>The low-poly prefabs may only look different from the grey boxes they stand in for.</summary>
    public class LowPolyLotTests
    {
        const float TopOfRoad = 0.1f;

        static readonly TrackPieceType[] AllTypes = (TrackPieceType[])Enum.GetValues(typeof(TrackPieceType));

        static GameObject LowPoly(string name) => AssetDatabase.LoadAssetAtPath<GameObject>(LowPolyLot.PrefabPath(name));

        [TestCaseSource(nameof(AllTypes))]
        public void PieceVisual_CoversTheRoadItCollidesWith(TrackPieceType type)
        {
            GameObject piece = LowPoly(type.ToString());
            Assert.That(PrefabUtility.GetPrefabAssetType(piece), Is.EqualTo(PrefabAssetType.Variant));
            Bounds road = piece.GetComponentInChildren<MeshCollider>().sharedMesh.bounds;
            Bounds shown = piece.GetComponentsInChildren<MeshFilter>().Single().sharedMesh.bounds;
            // Kerbs reach 0.18 m further to the sides; a mirrored or turned mesh would be metres off.
            Assert.That(shown.min.x, Is.InRange(road.min.x - 0.2f, road.min.x + 0.01f));
            Assert.That(shown.max.x, Is.InRange(road.max.x - 0.01f, road.max.x + 0.2f));
            Assert.That(shown.min.z, Is.InRange(road.min.z - 0.2f, road.min.z + 0.01f));
            Assert.That(shown.max.z, Is.InRange(road.max.z - 0.01f, road.max.z + 0.2f));
            Assert.That(shown.min.y, Is.EqualTo(0f).Within(0.001f));
            Assert.That(shown.max.y, Is.InRange(road.max.y, road.max.y + 0.03f));
        }

        [TestCaseSource(nameof(AllTypes))]
        public void RoadSurface_IsSeenFromAbove(TrackPieceType type)
        {
            Mesh mesh = LowPoly(type.ToString()).GetComponentsInChildren<MeshFilter>().Single().sharedMesh;
            Vector3[] points = mesh.vertices;
            int[] corners = mesh.triangles;
            float area = 0f;
            for (int i = 0; i < corners.Length; i += 3)
            {
                Vector3 a = points[corners[i]];
                Vector3 across = Vector3.Cross(points[corners[i + 1]] - a, points[corners[i + 2]] - a) * 0.5f;
                bool isRoad = Mathf.Abs(a.y - TopOfRoad) < 0.001f && Mathf.Abs(across.normalized.y) > 0.999f;
                area += isRoad ? across.y : 0f;
            }

            // Negative when the faces point down, as they did in the first version of the set.
            Assert.That(area, Is.EqualTo(TrackPieceShape.Of(type).Length * TrackGrid.RoadWidth).Within(3).Percent);
        }

        [Test]
        public void KartVisual_FitsTheCollider()
        {
            GameObject kart = LowPoly("Kart");
            Assert.That(kart.GetComponent<Kart>().Settings, Is.Not.Null);
            foreach (MeshRenderer part in kart.GetComponentsInChildren<MeshRenderer>())
            {
                Assert.That(Mathf.Abs(part.bounds.center.x) + part.bounds.extents.x, Is.LessThan(0.65f), part.name);
                Assert.That(Mathf.Abs(part.bounds.center.z) + part.bounds.extents.z, Is.LessThan(0.95f), part.name);
                Assert.That(part.bounds.min.y, Is.GreaterThan(-0.01f), part.name);
            }
        }
    }
}
