using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using TrackTycoon.Gameplay.Session;
using Unity.Netcode;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TrackTycoon.Tests
{
    /// <summary>
    /// What host and client have to agree on. Holds for whichever scene the settings name, so it also checks
    /// a scene that a script made from another one.
    /// </summary>
    public class SessionAssetsTests
    {
        static SessionSettings Settings => AssetDatabase.LoadAssetAtPath<SessionSettings>("Assets/_Project/Data/SessionSettings.asset");

        static string LotPath => EditorBuildSettings.scenes
            .Where(scene => scene.enabled)
            .Select(scene => scene.path)
            .SingleOrDefault(path => System.IO.Path.GetFileNameWithoutExtension(path) == Settings.LotScene);

        [Test]
        public void LotScene_IsInTheBuildList()
        {
            Assert.That(LotPath, Is.Not.Null, $"'{Settings.LotScene}' is not an enabled scene of the build list.");
        }

        [Test]
        public void NetworkedPrefabsOfTheLot_AreKnownToEveryPlayer()
        {
            NetworkPrefabsList[] lists = Settings.NetworkPrefab.NetworkConfig.Prefabs.NetworkPrefabsLists.ToArray();
            Assert.That(lists, Is.Not.Empty.And.None.Null);
            string[] used = AssetDatabase.GetDependencies(LotPath, false).Where(path => path.EndsWith(".prefab")).ToArray();
            GameObject[] networked = used.Select(AssetDatabase.LoadAssetAtPath<GameObject>)
                .Where(prefab => prefab.GetComponent<NetworkObject>() != null)
                .ToArray();
            Assert.That(networked, Is.Not.Empty, "At least the player is networked.");
            foreach (GameObject prefab in networked)
            {
                Assert.That(lists.Any(list => list.Contains(prefab)), Is.True, $"{prefab.name} is missing from the prefab list.");
                Assert.That(IdOf(prefab.GetComponent<NetworkObject>()), Is.Not.Zero, prefab.name);
            }
        }

        /// <summary>
        /// The number is worked out in the Editor whenever a prefab is loaded, but not in a built game, which has only
        /// what the file says. So the file is read as text here.
        /// </summary>
        [Test]
        public void IdsOfNetworkedPrefabs_AreRightInTheirFiles()
        {
            GameObject[] prefabs = Settings.NetworkPrefab.NetworkConfig.Prefabs.NetworkPrefabsLists
                .SelectMany(list => list.PrefabList)
                .Select(entry => entry.Prefab)
                .ToArray();
            Assert.That(prefabs, Is.Not.Empty.And.None.Null);
            var ids = new List<uint>();
            foreach (GameObject prefab in prefabs)
            {
                string file = System.IO.File.ReadAllText(AssetDatabase.GetAssetPath(prefab));
                // A variant, such as the low-poly player, writes it as a difference from the prefab it is made from.
                var line = System.Text.RegularExpressions.Regex.Match(file, @"^(?:  GlobalObjectIdHash: |      propertyPath: GlobalObjectIdHash\r?\n      value: )(\d+)", System.Text.RegularExpressions.RegexOptions.Multiline);
                Assert.That(line.Success, Is.True, $"{prefab.name} has no number of its own in its file.");
                uint written = uint.Parse(line.Groups[1].Value);
                Assert.That(written, Is.Not.Zero.And.EqualTo(IdOf(prefab.GetComponent<NetworkObject>())), $"Save {prefab.name} again.");
                ids.Add(written);
            }

            Assert.That(ids, Is.Unique);
        }

        [Test]
        public void Game_BeginsWithTheMenu()
        {
            string first = EditorBuildSettings.scenes.First(scene => scene.enabled).path;
            Assert.That(System.IO.Path.GetFileNameWithoutExtension(first), Is.EqualTo(Settings.MenuScene));
        }

        [Test]
        public void NetworkObjectsInTheLot_HaveTheirOwnIds()
        {
            var scene = EditorSceneManager.OpenScene(LotPath, OpenSceneMode.Additive);
            try
            {
                List<uint> ids = scene.GetRootGameObjects()
                    .SelectMany(root => root.GetComponentsInChildren<NetworkObject>(true))
                    .Select(IdOf)
                    .ToList();
                Assert.That(ids, Has.None.Zero);
                Assert.That(ids, Is.Unique);
            }
            finally
            {
                EditorSceneManager.CloseScene(scene, true);
            }
        }

        static uint IdOf(NetworkObject networked) => new SerializedObject(networked).FindProperty("GlobalObjectIdHash").uintValue;

        [Test]
        public void EverythingThatIsSpawned_IsKnownToEveryPlayer()
        {
            NetworkConfig config = Settings.NetworkPrefab.NetworkConfig;
            Assert.That(config.EnableSceneManagement, Is.False, "Every player loads the lot; the network only fills it.");
            foreach (GameObject prefab in new[] { Settings.LinkPrefab.gameObject, Settings.MoverPrefab.gameObject })
            {
                Assert.That(config.Prefabs.NetworkPrefabsLists.Any(list => list.Contains(prefab)), Is.True, prefab.name);
            }

            Assert.That(Settings.MoverPrefab.GetComponent<NetworkObject>().DontDestroyWithOwner, Is.True, "The kart stays when its rider leaves.");
        }

        [Test]
        public void NothingInTheLotScene_IsNetworked()
        {
            var scene = EditorSceneManager.OpenScene(LotPath, OpenSceneMode.Additive);
            try
            {
                Assert.That(scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<NetworkObject>(true)), Is.Empty,
                    "A player who joins would lose it: without scene management the network removes it.");
            }
            finally
            {
                EditorSceneManager.CloseScene(scene, true);
            }
        }
    }
}
