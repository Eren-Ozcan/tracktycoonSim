using System;
using System.Linq;
using NUnit.Framework;
using TrackTycoon.Core.Track;
using TrackTycoon.Core.Workshop;
using TrackTycoon.Gameplay.Building;
using TrackTycoon.Gameplay.Business;
using TrackTycoon.Gameplay.Day;
using TrackTycoon.Gameplay.Karts;
using TrackTycoon.Gameplay.Workshop;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TrackTycoon.Tests
{
    /// <summary>What has to hold in the assets and in the lot, whatever the numbers are balanced to and however it looks.</summary>
    public class WorkshopAssetsTests
    {
        static WorkshopTuning Tuning => AssetDatabase.LoadAssetAtPath<WorkshopSettings>("Assets/_Project/Data/WorkshopSettings.asset").Tuning;
        static KartSettings Karts => AssetDatabase.LoadAssetAtPath<KartSettings>("Assets/_Project/Data/KartSettings.asset");

        [Test]
        public void Barrier_IsWorthFitting()
        {
            Assert.That(Tuning.BarrierDamageShare, Is.GreaterThan(0f).And.LessThan(1f));
            Assert.That(Tuning.BarrierPrice, Is.GreaterThan(0));
        }

        [Test]
        public void FullTank_LastsForTwoSessions()
        {
            const float BiggestTestTrack = 240f;
            int laps = AssetDatabase.LoadAssetAtPath<DaySettings>("Assets/_Project/Data/DaySettings.asset").Tuning.SessionLaps;
            Assert.That(Tuning.TankMetres, Is.GreaterThan(2 * laps * BiggestTestTrack));
            Assert.That(Tuning.LowFuel, Is.GreaterThan(0f).And.LessThan(1f));
        }

        [Test]
        public void Rope_IsLongerThanAKart()
        {
            Assert.That(Tuning.RopeLength, Is.GreaterThan(Karts.Specs.Length));
        }

        static void InTheLot(Action<Scene> check)
        {
            Scene scene = EditorSceneManager.OpenScene("Assets/_Project/Scenes/BuildLot.unity", OpenSceneMode.Additive);
            try
            {
                check(scene);
            }
            finally
            {
                EditorSceneManager.CloseScene(scene, true);
            }
        }

        static T[] All<T>(Scene scene) => scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<T>(true)).ToArray();

        [Test]
        public void Lot_HasOneOfEveryTool_AndAPlaceForEveryKart()
        {
            InTheLot(scene =>
            {
                Assert.That(All<LotWorkshop>(scene).Length, Is.EqualTo(1));
                Assert.That(All<BarrierStack>(scene).Length, Is.EqualTo(1));
                Assert.That(All<BarrierOrder>(scene).Length, Is.EqualTo(1));
                Assert.That(All<ToolHook>(scene).Select(hook => hook.Kind), Is.EquivalentTo(Enum.GetValues(typeof(ToolKind))));
                ParkedKart[] parked = All<ParkedKart>(scene);
                ParkingPlace[] places = All<ParkingPlace>(scene);
                Assert.That(places.Select(place => place.Number), Is.EquivalentTo(parked.Select(kart => kart.Number)));
                foreach (ParkingPlace place in places)
                {
                    Vector3 kart = parked.Single(candidate => candidate.Number == place.Number).transform.position;
                    Assert.That(Vector3.Distance(place.transform.position, kart), Is.LessThan(0.5f), $"Place {place.Number + 1} is not under its kart.");
                }

                Assert.That(All<KartGauge>(scene).Length, Is.EqualTo(parked.Length));
            });
        }

        [Test]
        public void Barrier_StandsBesideTheRoad([Values(BarrierShape.Tight, BarrierShape.Wide)] BarrierShape shape)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<Barrier>("Assets/_Project/Prefabs/Workshop/Barrier.prefab");
            TrackPieceShape corner = TrackPieceShape.Of(shape == BarrierShape.Tight ? TrackPieceType.CornerRight : TrackPieceType.WideCorner);
            TrackPoint[] road = Enumerable.Range(0, 201).Select(step => corner.PointAt(step / 200f)).ToArray();
            MeshFilter seen = prefab.VisualOf(shape).GetComponentInChildren<MeshFilter>(true);
            Vector3[] corners = seen.sharedMesh.vertices.Select(vertex => prefab.transform.InverseTransformPoint(seen.transform.TransformPoint(vertex))).ToArray();
            float nearest = corners.Min(vertex => road.Min(point => point.DistanceTo(new TrackPoint(vertex.x, vertex.z))));
            float furthest = corners.Max(vertex => road.Min(point => point.DistanceTo(new TrackPoint(vertex.x, vertex.z))));
            Assert.That(nearest, Is.GreaterThan(TrackGrid.RoadWidth * 0.5f), "It narrows the road.");
            Assert.That(furthest, Is.LessThan(TrackGrid.CellSize * 0.5f + 0.01f), "It reaches onto the neighbour's cell.");
        }
    }
}
