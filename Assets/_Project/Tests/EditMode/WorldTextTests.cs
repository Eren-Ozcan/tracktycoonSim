using System.Linq;
using NUnit.Framework;
using TrackTycoon.Gameplay;
using TrackTycoon.Gameplay.Business;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TrackTycoon.Tests
{
    public class WorldTextTests
    {
        [TestCase("BuildLot")]
        [TestCase("LowPolyLot")]
        public void TextsInTheScene_DoNotShowThroughWalls(string name)
        {
            var scene = EditorSceneManager.OpenPreviewScene($"Assets/_Project/Scenes/{name}.unity");
            try
            {
                TextMesh[] texts = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<TextMesh>(true)).ToArray();
                Assert.That(texts, Is.Not.Empty);
                foreach (TextMesh text in texts)
                {
                    AssertRespectsDepth(text);
                }
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        [TestCase("Customers/Family", 0)]
        [TestCase("Customers/SpeedFan", 0)]
        [TestCase("LowPoly/CustomerFamily", 3)]
        [TestCase("LowPoly/CustomerSpeedFan", 3)]
        public void Customer_HasAReadableMood_AndItsLooks(string prefab, int looks)
        {
            var figure = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/_Project/Prefabs/{prefab}.prefab").GetComponent<CustomerFigure>();
            AssertRespectsDepth(figure.GetComponentInChildren<TextMesh>(true));
            var serialized = new SerializedObject(figure);
            var plate = (Transform)serialized.FindProperty("plate").objectReferenceValue;
            Assert.That(plate.gameObject.activeSelf, Is.True);
            SerializedProperty meshes = serialized.FindProperty("looks");
            Assert.That(meshes.arraySize, Is.EqualTo(looks));
            Assert.That(looks == 0 || serialized.FindProperty("look").objectReferenceValue != null, Is.True);
        }

        static void AssertRespectsDepth(TextMesh text)
        {
            Assert.That(text.GetComponent<WorldText>(), Is.Not.Null, text.name);
            Assert.That(text.GetComponent<MeshRenderer>().sharedMaterial.shader.name, Is.EqualTo("Track Tycoon/World Text"), text.name);
        }
    }
}
