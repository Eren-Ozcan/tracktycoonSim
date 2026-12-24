using System.Linq;
using NUnit.Framework;
using TrackTycoon.Core.Track;
using TrackTycoon.Gameplay.Building;
using TrackTycoon.Gameplay.Day;
using TrackTycoon.Gameplay.Track;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TrackTycoon.Tests
{
    /// <summary>Every pile of loose pieces has a sign behind it that shows its piece.</summary>
    public class PileSignTests
    {
        const float NearPile = 1.2f;
        const float HeadRoom = 1.8f;

        [TestCase("BuildLot")]
        public void EveryPile_HasTheSignOfItsPiece(string sceneName)
        {
            var scene = EditorSceneManager.OpenScene($"Assets/_Project/Scenes/{sceneName}.unity", OpenSceneMode.Additive);
            try
            {
                GameObject[] roots = scene.GetRootGameObjects();
                Transform[] signs = roots.Single(root => root.name == "Pile Signs").transform.Cast<Transform>().ToArray();
                BuildSite site = roots.SelectMany(root => root.GetComponentsInChildren<BuildSite>()).Single();
                TrackPiece[] loose = roots.SelectMany(root => root.GetComponentsInChildren<TrackPiece>()).ToArray();
                Assert.That(loose, Is.Not.Empty);
                foreach (TrackPiece piece in loose)
                {
                    AssertSigned(signs, piece.Type, piece.transform.position + piece.transform.rotation * site.KitMiddle(piece.Type));
                }

                var truck = new SerializedObject(roots.SelectMany(root => root.GetComponentsInChildren<DeliveryTruck>(true)).Single());
                var firstPile = (Transform)truck.FindProperty("firstPile").objectReferenceValue;
                float spacing = truck.FindProperty("pileSpacing").floatValue;
                foreach (TrackPieceType type in System.Enum.GetValues(typeof(TrackPieceType)))
                {
                    AssertSigned(signs, type, firstPile.position + firstPile.right * ((int)type * spacing));
                }

                foreach (Transform sign in signs)
                {
                    // Players carry pieces from the piles to the lot between the posts and under the panels.
                    Assert.That(sign.GetComponentsInChildren<Collider>().Single().name, Is.EqualTo("Post"));
                    Assert.That(sign.Find("Panel").GetComponent<MeshRenderer>().bounds.min.y, Is.GreaterThan(HeadRoom));
                }
            }
            finally
            {
                EditorSceneManager.CloseScene(scene, true);
            }
        }

        static void AssertSigned(Transform[] signs, TrackPieceType type, Vector3 pile)
        {
            Transform nearest = signs.OrderBy(sign => Flat(sign.position - pile).sqrMagnitude).First();
            Assert.That(nearest.name, Is.EqualTo($"Sign {type}"));
            Assert.That(Flat(nearest.position - pile).magnitude, Is.LessThan(NearPile));
        }

        static Vector3 Flat(Vector3 offset) => new Vector3(offset.x, 0f, offset.z);
    }
}
