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
