using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using TrackTycoon.Core.Building;
using TrackTycoon.Core.Business;
using TrackTycoon.Core.Texts;
using TrackTycoon.Core.Track;
using TrackTycoon.Core.Workshop;
using TrackTycoon.EditorTools;
using TrackTycoon.Gameplay;
using TrackTycoon.Gameplay.Building;
using TrackTycoon.Gameplay.Business;
using TrackTycoon.Gameplay.Karts;
using TrackTycoon.Gameplay.Session;
using TrackTycoon.Gameplay.Texts;
using TrackTycoon.Gameplay.Track;
using TrackTycoon.Gameplay.Workshop;
using Unity.Netcode;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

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
        public void Road_IsSeenFromAbove_AndClosedBelow(TrackPieceType type)
        {
            Mesh mesh = LowPoly(type.ToString()).GetComponentsInChildren<MeshFilter>().Single().sharedMesh;
            Vector3[] points = mesh.vertices;
            int[] corners = mesh.triangles;
            float area = 0f;
            float below = 0f;
            for (int i = 0; i < corners.Length; i += 3)
            {
                Vector3 a = points[corners[i]];
                Vector3 across = Vector3.Cross(points[corners[i + 1]] - a, points[corners[i + 2]] - a) * 0.5f;
                bool isLevel = Mathf.Abs(across.normalized.y) > 0.999f;
                area += isLevel && Mathf.Abs(a.y - TopOfRoad) < 0.001f ? across.y : 0f;
                below -= isLevel && Mathf.Abs(a.y) < 0.001f ? across.y : 0f;
            }

            // Negative when the faces point down, as they did in the first version of the set.
            Assert.That(area, Is.EqualTo(TrackPieceShape.Of(type).Length * TrackGrid.RoadWidth).Within(3).Percent);
            // The others look at it from below while somebody carries it.
            Assert.That(below, Is.GreaterThanOrEqualTo(area));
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

        static readonly TestCaseData[] Pairs = AllTypes
            .Select(type => new TestCaseData($"Track/{type}", type.ToString()))
            .Append(new TestCaseData("Karts/Kart", "Kart"))
            .Append(new TestCaseData("Track/OpenEndMarker", "OpenEndMarker"))
            .Append(new TestCaseData("Customers/Family", "CustomerFamily"))
            .Append(new TestCaseData("Customers/SpeedFan", "CustomerSpeedFan"))
            .Append(new TestCaseData("Players/Player", "Player"))
            .Append(new TestCaseData("Workshop/Barrier", "Barrier"))
            .ToArray();

        [TestCaseSource(nameof(Pairs))]
        public void Variant_CollidesExactlyLikeItsGreyBox(string grey, string lowPoly)
        {
            var original = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/_Project/Prefabs/{grey}.prefab");
            Assert.That(Colliders(LowPoly(lowPoly)), Is.EqualTo(Colliders(original)));
        }

        [TestCase("CustomerFamily")]
        [TestCase("CustomerSpeedFan")]
        public void Customer_KeepsItsMood_AndHasThreeLooks(string name)
        {
            var figure = LowPoly(name).GetComponent<CustomerFigure>();
            AssertRespectsDepth(figure.GetComponentInChildren<TextMesh>(true));
            var serialized = new SerializedObject(figure);
            Assert.That(((Transform)serialized.FindProperty("plate").objectReferenceValue).gameObject.activeSelf, Is.True);
            Assert.That(serialized.FindProperty("looks").arraySize, Is.EqualTo(3));
            Assert.That(serialized.FindProperty("look").objectReferenceValue, Is.Not.Null);
        }

        [Test]
        public void Player_DiffersFromTheGreyOne_OnlyInWhatIsSeen()
        {
            var grey = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Players/Player.prefab");
            GameObject player = LowPoly("Player");
            Assert.That(PrefabUtility.GetCorrespondingObjectFromSource(player), Is.EqualTo(grey));
            foreach (string part in new[] { "Camera", "Camera/Hands", "Visual" })
            {
                Assert.That(player.transform.Find(part).localToWorldMatrix, Is.EqualTo(grey.transform.Find(part).localToWorldMatrix), part);
            }

            Component[] Outside(GameObject prefab) => prefab.GetComponentsInChildren<Component>(true).Where(part => part.transform.parent == null || !part.transform.IsChildOf(prefab.transform.Find("Visual"))).ToArray();
            Assert.That(Outside(player).Select(part => (part.name, part.GetType())), Is.EqualTo(Outside(grey).Select(part => (part.name, part.GetType()))));

            // With the grey one's number the network could not tell which of the two to make.
            SerializedObject Networked(GameObject prefab) => new SerializedObject(prefab.GetComponent<NetworkObject>());
            uint id = Networked(player).FindProperty("GlobalObjectIdHash").uintValue;
            Assert.That(id, Is.Not.Zero.And.Not.EqualTo(Networked(grey).FindProperty("GlobalObjectIdHash").uintValue));
            Assert.That(Networked(player).FindProperty("m_InScenePlaced").boolValue, Is.False);
            Assert.That(Networked(player).FindProperty("InScenePlacedSourceGlobalObjectIdHash").uintValue, Is.Zero);
        }

        [Test]
        public void Player_HasAWhiteShirtToPaint_AndFitsItsBodyInEveryPose()
        {
            GameObject player = LowPoly("Player");
            var shirt = (MeshRenderer)new SerializedObject(player.GetComponent<PlayerBody>()).FindProperty("shirt").objectReferenceValue;
            Assert.That(shirt.enabled && shirt.gameObject.activeSelf, Is.True);
            Assert.That(shirt.transform.IsChildOf(player.transform.Find("Visual")), Is.True);
            var palette = new Texture2D(2, 2);
            palette.LoadImage(System.IO.File.ReadAllBytes(AssetDatabase.GetAssetPath(shirt.sharedMaterial.GetTexture("_BaseMap"))));
            var poses = new SerializedObject(player.transform.Find("Visual").GetComponent("StaffPose"));
            foreach (string pose in new[] { "standing", "carrying", "carryingLeft", "carryingRight", "carryingBarrier", "holding", "driving" })
            {
                var cloth = (Mesh)poses.FindProperty(pose + ".Shirt").objectReferenceValue;
                Assert.That(cloth.uv.Select(at => palette.GetPixelBilinear(at.x, at.y)), Is.All.EqualTo(Color.white), pose);
                Bounds bounds = ((Mesh)poses.FindProperty(pose + ".Body").objectReferenceValue).bounds;
                bounds.Encapsulate(cloth.bounds);
                // The collider is 0.35 m wide to each side and 1.8 m high.
                Assert.That(Mathf.Max(-bounds.min.x, bounds.max.x), Is.InRange(0.2f, 0.42f), pose);
                Assert.That(bounds.max.y, Is.InRange(1.7f, 1.95f), pose);
                Assert.That(bounds.min.y, pose == "driving" ? Is.GreaterThan(0.6f) : Is.EqualTo(0f).Within(0.01f), pose);
            }

            Object.DestroyImmediate(palette);
        }

        [Test]
        public void Scene_UsesTheLowPolyPlayer_AndHoldsNothingNetworked()
        {
            var scene = EditorSceneManager.OpenPreviewScene(LowPolyLot.ScenePath);
            try
            {
                GameObject[] roots = scene.GetRootGameObjects();
                LotSession session = roots.SelectMany(root => root.GetComponentsInChildren<LotSession>(true)).Single();
                Object used = new SerializedObject(session).FindProperty("playerPrefab").objectReferenceValue;
                Assert.That(AssetDatabase.GetAssetPath(used), Is.EqualTo(LowPolyLot.PrefabPath("Player")));
                Assert.That(roots.SelectMany(root => root.GetComponentsInChildren<NetworkObject>(true)), Is.Empty);
                NetworkPrefabsList[] known = session.Settings.NetworkPrefab.NetworkConfig.Prefabs.NetworkPrefabsLists.ToArray();
                Assert.That(known.Any(list => list.Contains(LowPoly("Player"))), Is.True, "A guest could not make the low-poly player.");
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        [Test]
        public void Scene_HasReadableTexts_AndASignAtEveryPile()
        {
            var scene = EditorSceneManager.OpenPreviewScene(LowPolyLot.ScenePath);
            try
            {
                GameObject[] roots = scene.GetRootGameObjects();
                foreach (TextMesh text in roots.SelectMany(root => root.GetComponentsInChildren<TextMesh>(true)))
                {
                    AssertRespectsDepth(text);
                }

                Transform[] signs = roots.Single(root => root.name == "Pile Signs").transform.Cast<Transform>().ToArray();
                BuildSite site = roots.SelectMany(root => root.GetComponentsInChildren<BuildSite>()).Single();
                TrackPiece[] loose = roots.SelectMany(root => root.GetComponentsInChildren<TrackPiece>()).ToArray();
                Assert.That(loose, Is.Not.Empty);
                foreach (TrackPiece piece in loose)
                {
                    Vector3 pile = piece.transform.position + piece.transform.rotation * site.KitMiddle(piece.Type);
                    Transform nearest = signs.OrderBy(sign => Vector2.Distance(Flat(sign.position), Flat(pile))).First();
                    Assert.That(nearest.name, Is.EqualTo($"Sign {piece.Type}"));
                }
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        static void InScene(string path, Action<GameObject[]> check)
        {
            Scene scene = EditorSceneManager.OpenPreviewScene(path);
            try
            {
                check(scene.GetRootGameObjects());
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        static T[] All<T>(GameObject[] roots) => roots.SelectMany(root => root.GetComponentsInChildren<T>(true)).ToArray();

        /// <summary>A sign either has a name in the text files, or it is empty until the game writes on it.</summary>
        [Test]
        public void Signs_SayNothingOfTheirOwn()
        {
            void Check(TextMesh sign)
            {
                var named = sign.GetComponent<LocalizedText>();
                Assert.That(sign.text.Length == 0 || named != null, Is.True, $"{sign.name} says '{sign.text}' in every language.");
                foreach (Language language in Enum.GetValues(typeof(Language)))
                {
                    Assert.That(named == null || TableOf(language).TryGet(named.Key, out _), Is.True, $"{sign.name} asks for a text that is not there.");
                }
            }

            InScene(LowPolyLot.ScenePath, roots =>
            {
                TextMesh[] signs = All<TextMesh>(roots);
                Assert.That(signs, Is.Not.Empty);
                Array.ForEach(signs, Check);
                Assert.That(All<UnityEngine.UI.Text>(roots).Select(line => line.text), Is.All.Empty);
            });
            foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/_Project/Prefabs/LowPoly" }))
            {
                Array.ForEach(AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guid)).GetComponentsInChildren<TextMesh>(true), Check);
            }
        }

        static TextTable TableOf(Language language) => TextTable.Parse(Resources.Load<TextAsset>(GameText.FileOf(language)).text);

        static string TextOf(Language language, string key, params object[] values)
        {
            Assert.That(TableOf(language).TryGet(key, out string text), Is.True, key);
            return string.Format(text, values);
        }

        static Bounds Say(TextMesh sign, string words)
        {
            sign.text = words;
            Bounds bounds = sign.GetComponent<MeshRenderer>().bounds;
            Assert.That(bounds.size.x, Is.GreaterThan(0.05f), $"'{words}' cannot be measured.");
            return bounds;
        }

        static void AssertLiesOn(Bounds words, Bounds board, float margin, string what)
        {
            Assert.That(words.min.x - board.min.x, Is.GreaterThan(margin), $"{what} reaches past the left end.");
            Assert.That(board.max.x - words.max.x, Is.GreaterThan(margin), $"{what} reaches past the right end.");
        }

        [Test]
        public void Words_FitTheirSigns([Values] Language language)
        {
            InScene(LowPolyLot.ScenePath, roots =>
            {
                TextMesh Sign(string key) => All<LocalizedText>(roots).First(sign => sign.Key == key).GetComponent<TextMesh>();
                Bounds SeenOf(Transform thing, string mesh) => thing.Find(mesh).GetComponent<MeshRenderer>().bounds;

                TextMesh orders = Sign("sign.orders");
                Bounds words = Say(orders, TextOf(language, "sign.orders"));
                AssertLiesOn(words, SeenOf(orders.transform.parent, "OrderBoard"), 0.3f, "ORDERS");
                // The blue plank is 0.2 m high.
                Assert.That(words.size.y, Is.LessThan(0.2f));

                // The plate hangs in the middle of the booth and is 1.5 m wide.
                TextMesh tickets = Sign("sign.tickets");
                Bounds plate = new Bounds(tickets.transform.position, new Vector3(1.5f, 0.46f, 1f));
                AssertLiesOn(Say(tickets, TextOf(language, "sign.tickets")), plate, 0.08f, "TICKETS");

                Transform offer = All<KartOffer>(roots).Single().transform;
                AssertLiesOn(Say(offer.GetComponentInChildren<TextMesh>(), TextOf(language, "sign.kart-offer", 9999)), SeenOf(offer, "KartOffer"), 0.1f, "NEW KART");

                Transform board = All<DayBoard>(roots).Single().transform;
                Bounds panel = SeenOf(board, "DayBoard");
                // Its frame.
                panel.Expand(new Vector3(-0.4f, -0.3f, 0f));
                TextMesh Line(string name) => board.Find(name).GetComponent<TextMesh>();
                AssertLiesOn(Say(Line("Title"), TextOf(language, "board.title")), panel, 0f, "END OF DAY");
                AssertLiesOn(Say(Line("Title"), TextOf(language, "board.day", 999)), panel, 0f, "DAY 999");
                AssertLiesOn(Say(Line("Labels"), TextOf(language, "board.empty")), panel, 0f, "The board before the first day");
                Bounds labels = Say(Line("Labels"), TextOf(language, "board.lines", 99));
                Bounds amounts = Say(Line("Amounts"), "+9999\n-9999\n-9999\n-9999\n-9999");
                AssertLiesOn(labels, panel, 0f, "The lines of the board");
                AssertLiesOn(amounts, panel, 0f, "The amounts");
                Assert.That(labels.max.x, Is.LessThan(amounts.min.x), "A line runs into its amount.");
                string complaints = DayBoard.InRows(Enum.GetValues(typeof(Complaint)).Cast<Complaint>().Where(complaint => complaint != Complaint.None).Select(complaint => TextOf(language, GameText.KeyOf(complaint)) + " 99").ToList());
                string worst = TextOf(language, "board.happy", "99/99", "99/99") + "\n" + TextOf(language, "board.complaints", complaints);
                Bounds customers = Say(Line("Customers"), worst);
                AssertLiesOn(customers, panel, 0f, "Every kind of complaint");
                Assert.That(customers.max.y, Is.LessThan(labels.min.y), "The customers run into the lines above.");
            });
        }

        /// <summary>These are dressed where they stand in the scene instead of as prefabs.</summary>
        [TestCase("Workshop")]
        [TestCase("Order Board")]
        [TestCase("Pile Signs")]
        public void PartOfTheScene_CollidesExactlyLikeItsGreyBox(string root)
        {
            List<string> grey = null;
            List<string> dressed = null;
            InScene("Assets/_Project/Scenes/BuildLot.unity", roots => grey = Colliders(roots.Single(candidate => candidate.name == root)));
            InScene(LowPolyLot.ScenePath, roots => dressed = Colliders(roots.Single(candidate => candidate.name == root)));
            Assert.That(grey.Count, Is.GreaterThan(5));
            Assert.That(dressed, Is.EqualTo(grey));
        }

        [Test]
        public void Workshop_ShowsNothingGreyAnyMore()
        {
            InScene(LowPolyLot.ScenePath, roots =>
            {
                GameObject workshop = roots.Single(root => root.name == "Workshop");
                foreach (MeshFilter seen in workshop.GetComponentsInChildren<MeshFilter>().Where(part => part.GetComponent<MeshRenderer>().enabled))
                {
                    string material = AssetDatabase.GetAssetPath(seen.GetComponent<MeshRenderer>().sharedMaterial);
                    Assert.That(material, Does.StartWith("Assets/_Project/Art/LowPoly/"), seen.name);
                }
            });
        }

        /// <summary>As for the grey one: it may not narrow the road, nor reach onto the next cell, nor hide the road behind it.</summary>
        [Test]
        public void Barrier_StandsBesideTheRoad_AndLetsItBeSeen([Values(BarrierShape.Tight, BarrierShape.Wide)] BarrierShape shape)
        {
            var barrier = LowPoly("Barrier").GetComponent<Barrier>();
            // The preview shows every mesh it finds here, at the place of the barrier itself.
            MeshFilter seen = barrier.VisualOf(shape).GetComponentsInChildren<MeshFilter>(true).Single();
            Assert.That(seen.transform.localToWorldMatrix, Is.EqualTo(barrier.transform.localToWorldMatrix));
            Mesh solid = barrier.GetComponentsInChildren<MeshCollider>(true).Single(part => part.name == shape.ToString()).sharedMesh;
            TrackPieceShape corner = TrackPieceShape.Of(shape == BarrierShape.Tight ? TrackPieceType.CornerRight : TrackPieceType.WideCorner);
            TrackPoint[] road = Enumerable.Range(0, 201).Select(step => corner.PointAt(step / 200f)).ToArray();
            float[] distances = seen.sharedMesh.vertices.Select(vertex => road.Min(point => point.DistanceTo(new TrackPoint(vertex.x, vertex.z)))).ToArray();
            Assert.That(distances.Min(), Is.GreaterThan(TrackGrid.RoadWidth * 0.5f));
            Assert.That(distances.Max(), Is.LessThan(TrackGrid.CellSize * 0.5f + 0.01f));
            Assert.That(seen.sharedMesh.bounds.max.y, Is.EqualTo(solid.bounds.max.y).Within(0.03f));

            // From outside, a third of the way along: how much of its height is air.
            var probe = new GameObject("Probe").AddComponent<MeshCollider>();
            try
            {
                probe.sharedMesh = seen.sharedMesh;
                Physics.SyncTransforms();
                TrackPoint on = corner.PointAt(0.36f);
                TrackPoint next = corner.PointAt(0.37f);
                Vector3 inwards = Vector3.Cross(Vector3.up, new Vector3(next.X - on.X, 0f, next.Z - on.Z)).normalized;
                Vector3 outside = new Vector3(on.X, 0f, on.Z) - inwards * 4f;
                int open = Enumerable.Range(1, 69).Count(step => !probe.Raycast(new Ray(outside + Vector3.up * step * 0.01f, inwards), out _, 4f));
                Assert.That(open / 69f, Is.InRange(0.35f, 0.7f));
            }
            finally
            {
                Object.DestroyImmediate(probe.gameObject);
            }
        }

        /// <summary>Building only half of the low-poly things would leave it plain.</summary>
        [Test]
        public void Palette_HasItsShine()
        {
            foreach (string name in new[] { "Palette", "Look/PaletteOrange", "Look/MenuKartRed", "Look/MenuKartBlue", "Look/MenuKartYellow" })
            {
                var material = AssetDatabase.LoadAssetAtPath<Material>($"Assets/_Project/Art/LowPoly/{name}.mat");
                Assert.That(material.GetTexture("_MetallicGlossMap"), Is.Not.Null, name);
                Assert.That(material.GetFloat("_Smoothness"), Is.EqualTo(1f), name);
            }
        }

        [Test]
        public void Menu_HasABackground_ThatOnlyStandsThere()
        {
            InScene("Assets/_Project/Scenes/MainMenu.unity", roots =>
            {
                GameObject background = roots.Single(root => root.name == "Background");
                Assert.That(background.GetComponentsInChildren<MeshRenderer>().Length, Is.GreaterThan(50));
                Assert.That(background.GetComponentsInChildren<Collider>(true), Is.Empty);
                Assert.That(background.GetComponentsInChildren<Rigidbody>(true), Is.Empty);
                Assert.That(background.GetComponentsInChildren<TextMesh>(true), Is.Empty);
                Camera camera = All<Camera>(roots).Single();
                Assert.That(camera.clearFlags, Is.EqualTo(CameraClearFlags.Skybox));
                Assert.That(camera.cullingMask, Is.EqualTo(~0));
            });
        }

        [Test]
        public void ParkingPlaces_AreWhiteUntilTheyTakeTheColourOfTheirKart()
        {
            InScene(LowPolyLot.ScenePath, roots =>
            {
                var palette = new Texture2D(2, 2);
                foreach (ParkingPlace place in All<ParkingPlace>(roots))
                {
                    var mark = (MeshRenderer)new SerializedObject(place).FindProperty("mark").objectReferenceValue;
                    Assert.That(mark.enabled && mark.gameObject.activeInHierarchy, Is.True);
                    palette.LoadImage(System.IO.File.ReadAllBytes(AssetDatabase.GetAssetPath(mark.sharedMaterial.GetTexture("_BaseMap"))));
                    Assert.That(mark.GetComponent<MeshFilter>().sharedMesh.uv.Select(at => palette.GetPixelBilinear(at.x, at.y)), Is.All.EqualTo(Color.white));
                    Vector3 size = mark.bounds.size;
                    Assert.That(size.x * size.z, Is.GreaterThan(2f), "Too little of it is painted to be told from the others.");
                }

                Object.DestroyImmediate(palette);
            });
        }

        [Test]
        public void Gauges_AreReadableFromFourMetres_AndTheirBarsAreSeen([Values] Language language)
        {
            InScene(LowPolyLot.ScenePath, roots =>
            {
                foreach (KartGauge gauge in All<KartGauge>(roots))
                {
                    Bounds board = gauge.transform.Find("Visual/GaugeBoard").GetComponent<MeshRenderer>().bounds;
                    var fields = new SerializedObject(gauge);
                    Bounds[] bars = new[] { "fuel", "strength" }.Select(name =>
                    {
                        var bar = (Transform)fields.FindProperty(name).objectReferenceValue;
                        // The gauge paints the first renderer it finds.
                        var painted = (MeshRenderer)bar.GetComponentInChildren<Renderer>(true);
                        Assert.That(painted.enabled && painted.gameObject.activeSelf, Is.True);
                        Assert.That(painted.sharedMaterial.GetColor("_BaseColor"), Is.EqualTo(Color.white));
                        Assert.That(painted.bounds.min.x, Is.EqualTo(bar.position.x).Within(0.001f), "It has to shrink to its left end.");
                        return painted.bounds;
                    }).ToArray();
                    Bounds[] words = gauge.GetComponentsInChildren<LocalizedText>().Select(sign => Say(sign.GetComponent<TextMesh>(), TextOf(language, sign.Key))).ToArray();
                    Assert.That(words.Length, Is.EqualTo(2));
                    foreach (Bounds part in bars.Concat(words))
                    {
                        Assert.That(part.min.x > board.min.x && part.max.x < board.max.x && part.min.y > board.min.y && part.max.y < board.max.y, Is.True, "It reaches past the board.");
                        // 1.3 degrees at 4 m; at 1080 lines and 60 degrees that is 24 lines.
                        Assert.That(part.size.y, Is.GreaterThan(0.09f));
                    }

                    foreach (Bounds word in words)
                    {
                        Assert.That(word.max.x, Is.LessThan(bars[0].min.x), "A word covers its bar.");
                    }

                    Color good = fields.FindProperty("good").colorValue;
                    Color warning = fields.FindProperty("warning").colorValue;
                    Assert.That(good.g - good.r, Is.GreaterThan(0.3f));
                    Assert.That(warning.r - warning.g, Is.GreaterThan(0.5f));
                }
            });
        }

        /// <summary>Four lamps throw shadows, ten do not. The garage was lit without adding to that.</summary>
        [Test]
        public void EveningLamps_StayWithinTheirNumber_AndReachTheGarage()
        {
            InScene(LowPolyLot.ScenePath, roots =>
            {
                Light[] lamps = All<Light>(roots).Where(light => light.type != LightType.Directional).ToArray();
                Assert.That(lamps.Length, Is.EqualTo(14));
                Assert.That(lamps.Count(lamp => lamp.shadows != LightShadows.None), Is.EqualTo(4));
                foreach (ParkingPlace place in All<ParkingPlace>(roots))
                {
                    Assert.That(lamps.Any(lamp => lamp.type == LightType.Point && Vector3.Distance(lamp.transform.position, place.transform.position) < lamp.range * 0.6f), Is.True, place.name);
                }
            });
        }

        [Test]
        public void Tools_AreSmallEnoughForTheHands([Values] ToolKind tool)
        {
            InScene(LowPolyLot.ScenePath, roots =>
            {
                Transform held = All<ToolHook>(roots).Single(hook => hook.Kind == tool).Tool;
                Bounds bounds = held.GetComponentInChildren<MeshRenderer>().bounds;
                Assert.That(bounds.size.x, Is.LessThan(0.5f));
                // The hands are 0.42 m below the eyes and 0.95 m ahead: what is higher than this comes near the middle of the view.
                Assert.That(bounds.max.y - held.position.y, Is.LessThan(0.17f));
            });
        }

        static Vector2 Flat(Vector3 point) => new Vector2(point.x, point.z);

        static void AssertRespectsDepth(TextMesh text)
        {
            Assert.That(text.GetComponent<WorldText>(), Is.Not.Null, text.name);
            Assert.That(text.GetComponent<MeshRenderer>().sharedMaterial.shader.name, Is.EqualTo("Track Tycoon/World Text"), text.name);
        }

        static List<string> Colliders(GameObject prefab)
        {
            return prefab.GetComponentsInChildren<Collider>(true)
                .Select(part => $"{part.name} {part.enabled} {part.gameObject.activeSelf} {part.transform.localToWorldMatrix} {EditorJsonUtility.ToJson(part)}")
                .Select(WithoutIds)
                .ToList();
        }

        // Which object a collider sits on differs by nature; its shape and settings may not.
        static string WithoutIds(string json) => System.Text.RegularExpressions.Regex.Replace(json, "\"m_(GameObject|CorrespondingSourceObject|PrefabInstance|PrefabAsset)\":\\{[^}]*\\}", string.Empty);
    }
}
