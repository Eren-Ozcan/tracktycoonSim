using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TrackTycoon.Core.Business;
using TrackTycoon.Core.Track;
using TrackTycoon.Gameplay;
using TrackTycoon.Gameplay.Building;
using TrackTycoon.Gameplay.Business;
using TrackTycoon.Gameplay.Day;
using TrackTycoon.Gameplay.Karts;
using TrackTycoon.Gameplay.Track;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace TrackTycoon.EditorTools
{
    /// <summary>
    /// Dresses the grey-box game in the low-poly set without changing it: prefab variants that only swap what
    /// is seen, and LowPolyLot, a copy of the BuildLot scene that uses them. The meshes come from
    /// Tools/Blender/build_lowpoly_set.py. Run it again after BuildLot or the set has changed.
    /// </summary>
    public static class LowPolyLot
    {
        public const string ScenePath = "Assets/_Project/Scenes/LowPolyLot.unity";
        const string SourceScenePath = "Assets/_Project/Scenes/BuildLot.unity";
        const string ArtFolder = "Assets/_Project/Art/LowPoly";
        const string PrefabFolder = "Assets/_Project/Prefabs/LowPoly";
        const string ModelPath = ArtFolder + "/LowPolySet.fbx";
        const string MarkerPath = "Assets/_Project/Prefabs/Track/OpenEndMarker.prefab";
        const string CustomerFolder = "Assets/_Project/Prefabs/Customers";
        const float FenceDistance = 48.7f;
        const float FenceLength = 4f;
        const float GateZ = -28.5f;
        const float CustomerGateZ = -22.5f;

        static Dictionary<string, Mesh> meshes;
        static Material palette;

        public static string PrefabPath(string name) => $"{PrefabFolder}/{name}.prefab";

        [MenuItem("Track Tycoon/Build Low-poly Lot")]
        public static void Build()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                return;
            }

            LoadArt();
            Directory.CreateDirectory(PrefabFolder);
            AssetDatabase.Refresh();
            foreach (TrackPieceType type in Enum.GetValues(typeof(TrackPieceType)))
            {
                SaveVariant(GreyboxTrackPieces.PrefabPath(type), type.ToString(), piece => DressPiece(piece, type));
            }

            SaveVariant(TrackBuilding.KartPrefabPath, "Kart", kart =>
            {
                DressKart(kart);
                AddMesh(kart.transform.Find("Visual"), "KartDriver");
            });
            SaveVariant(MarkerPath, "OpenEndMarker", marker =>
            {
                HideRenderers(marker);
                AddMesh(marker.transform, "OpenEndMarker");
            });
            foreach (CustomerType type in Enum.GetValues(typeof(CustomerType)))
            {
                SaveVariant($"{CustomerFolder}/{type}.prefab", $"Customer{type}", figure =>
                {
                    HideRenderers(figure);
                    MeshRenderer body = AddMesh(figure.transform.Find("Body"), $"Customer{type}");
                    Set(figure.GetComponent<CustomerFigure>(), "look", body.GetComponent<MeshFilter>());
                    Set(figure.GetComponent<CustomerFigure>(), "looks", meshes.Values.Where(mesh => mesh.name.StartsWith($"Customer{type}")).OrderBy(mesh => mesh.name).ToArray<Object>());
                });
            }

            BuildScene();
            AssetDatabase.SaveAssets();
        }

        static void LoadArt()
        {
            AssetDatabase.Refresh();
            var model = (ModelImporter)AssetImporter.GetAtPath(ModelPath);
            model.materialImportMode = ModelImporterMaterialImportMode.None;
            model.importAnimation = false;
            model.importNormals = ModelImporterNormals.Import;
            model.SaveAndReimport();
            var texture = (TextureImporter)AssetImporter.GetAtPath(ArtFolder + "/Palette.png");
            texture.filterMode = FilterMode.Point;
            texture.mipmapEnabled = false;
            texture.textureCompression = TextureImporterCompression.Uncompressed;
            texture.SaveAndReimport();

            meshes = AssetDatabase.LoadAllAssetsAtPath(ModelPath).OfType<Mesh>().ToDictionary(mesh => mesh.name);
            palette = LoadOrCreateMaterial("Palette", Color.white);
            palette.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(ArtFolder + "/Palette.png"));
        }

        static Material LoadOrCreateMaterial(string name, Color color)
        {
            string path = $"{ArtFolder}/{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(material, path);
            }

            material.color = color;
            material.SetFloat("_Smoothness", 0.1f);
            EditorUtility.SetDirty(material);
            return material;
        }

        static void SaveVariant(string basePath, string name, Action<GameObject> dress)
        {
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(basePath));
            dress(instance);
            PrefabUtility.SaveAsPrefabAsset(instance, PrefabPath(name));
            Object.DestroyImmediate(instance);
        }

        static void DressPiece(GameObject piece, TrackPieceType type)
        {
            piece.transform.Find("Visual").gameObject.SetActive(false);
            AddMesh(piece.transform, type.ToString());
        }

        static void DressKart(GameObject kart)
        {
            HideRenderers(kart);
            Transform visual = kart.transform.Find("Visual");
            AddMesh(visual, "KartFrame");
            MeshRenderer paint = AddMesh(visual, "KartPaint");
            foreach (string wheel in new[] { "FrontLeft", "FrontRight" })
            {
                AddMesh(visual.Find(wheel), "KartFrontWheel");
            }

            foreach (string wheel in new[] { "RearLeft", "RearRight" })
            {
                AddMesh(visual.Find(wheel), "KartRearWheel");
            }

            Set(kart.GetComponent<Kart>(), "paint", paint);
        }

        /// <summary>Objects that only show something are switched off; those that also collide lose just their renderer. Texts stay.</summary>
        static void HideRenderers(GameObject root)
        {
            foreach (MeshRenderer renderer in root.GetComponentsInChildren<MeshRenderer>())
            {
                if (renderer.GetComponentInParent<TextMesh>() != null)
                {
                    continue;
                }

                if (renderer.GetComponent<Collider>() == null && renderer.transform.childCount == 0)
                {
                    renderer.gameObject.SetActive(false);
                }
                else
                {
                    renderer.enabled = false;
                }
            }
        }

        static MeshRenderer AddMesh(Transform parent, string mesh, Vector3 position = default, float yaw = 0f)
        {
            var child = new GameObject(mesh, typeof(MeshFilter), typeof(MeshRenderer));
            child.transform.SetParent(parent, false);
            child.transform.SetLocalPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            child.GetComponent<MeshFilter>().sharedMesh = meshes[mesh];
            var renderer = child.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = palette;
            return renderer;
        }

        static void BuildScene()
        {
            var scene = EditorSceneManager.OpenScene(SourceScenePath);
            var site = Object.FindFirstObjectByType<BuildSite>();
            var types = (TrackPieceType[])Enum.GetValues(typeof(TrackPieceType));
            Set(site, "piecePrefabs", types.Select(type => (Object)Variant<TrackPiece>(type.ToString())).ToArray());
            Set(site.GetComponent<KartFleet>(), "kartPrefab", Variant<Kart>("Kart"));
            Set(site.GetComponent<OpenEndMarkers>(), "markerPrefab", AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath("OpenEndMarker")));
            foreach (TrackPiece piece in Object.FindObjectsByType<TrackPiece>(FindObjectsSortMode.None))
            {
                var dressed = (TrackPiece)PrefabUtility.InstantiatePrefab(Variant<TrackPiece>(piece.Type.ToString()), piece.transform.parent);
                dressed.transform.SetLocalPositionAndRotation(piece.transform.localPosition, piece.transform.localRotation);
                dressed.transform.localScale = piece.transform.localScale;
                Object.DestroyImmediate(piece.gameObject);
            }

            DressKart(Object.FindFirstObjectByType<RideableKart>().gameObject);
            DressCustomerArea();
            DressSwitch(Object.FindFirstObjectByType<KartSwitch>());
            DressTruck(Object.FindFirstObjectByType<DeliveryTruck>());
            DressOrderBoard();
            DressSurroundings();
            // Saved under its own name, so BuildLot itself stays as it is.
            EditorSceneManager.SaveScene(scene, ScenePath);
        }

        static void DressSwitch(KartSwitch lever)
        {
            HideRenderers(lever.gameObject);
            AddMesh(lever.transform, "SwitchBox");
            AddMesh(lever.transform.Find("Lever"), "SwitchLever");
        }

        static void DressCustomerArea()
        {
            foreach (ParkedKart kart in Object.FindObjectsByType<ParkedKart>(FindObjectsSortMode.None))
            {
                DressKart(kart.gameObject);
                AddMesh(kart.transform.Find("Driver"), "KartDriver");
            }

            Dress(Object.FindFirstObjectByType<TicketBooth>(), "TicketBooth");
            Dress(Object.FindFirstObjectByType<KartOffer>(), "KartOffer");
            Dress(Object.FindFirstObjectByType<DayBoard>(), "DayBoard");
            Set(
                Object.FindFirstObjectByType<CustomerCrowd>(),
                "figurePrefabs",
                Enum.GetNames(typeof(CustomerType)).Select(type => (Object)Variant<CustomerFigure>($"Customer{type}")).ToArray());
        }

        static void Dress(Component thing, string mesh)
        {
            HideRenderers(thing.gameObject);
            AddMesh(thing.transform, mesh);
        }

        static void DressTruck(DeliveryTruck truck)
        {
            Transform body = truck.transform.Find("Body");
            HideRenderers(body.gameObject);
            AddMesh(body, "Truck");
        }

        static void DressOrderBoard()
        {
            OrderButton[] buttons = Object.FindObjectsByType<OrderButton>(FindObjectsSortMode.None);
            Transform board = buttons[0].transform.parent;
            foreach (Transform part in board.Cast<Transform>().ToList())
            {
                if (part.name.StartsWith("Sample"))
                {
                    foreach (MeshRenderer renderer in part.GetComponentsInChildren<MeshRenderer>())
                    {
                        renderer.gameObject.SetActive(false);
                    }

                    AddMesh(part, part.name.Substring("Sample ".Length));
                }
                else
                {
                    part.GetComponent<MeshRenderer>().enabled = false;
                }
            }

            AddMesh(board, "OrderBoard");
            AddSign(board, "SİPARİŞ", new Vector3(0f, 1.86f, 0.045f), 0.024f);
            foreach (OrderButton button in buttons)
            {
                AddMesh(board, "OrderTile", button.transform.localPosition);
            }
        }

        // Texts move to localization in Step 8.
        static void AddSign(Transform parent, string words, Vector3 position, float size)
        {
            var text = new GameObject("Sign").AddComponent<TextMesh>();
            text.transform.SetParent(parent, false);
            text.transform.localPosition = position;
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.fontSize = 64;
            text.characterSize = size;
            text.anchor = TextAnchor.MiddleCenter;
            text.color = Color.white;
            text.text = words;
            text.GetComponent<MeshRenderer>().sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Art/WorldText.mat");
            text.gameObject.AddComponent<WorldText>();
        }

        static void DressSurroundings()
        {
            Transform decor = new GameObject("Surroundings").transform;
            Material grass = LoadOrCreateMaterial("Grass", new Color(0.42f, 0.6f, 0.33f));
            Material slab = LoadOrCreateMaterial("Slab", new Color(0.6f, 0.61f, 0.63f));
            GameObject.Find("Ground").GetComponent<MeshRenderer>().sharedMaterial = grass;
            Show(PrimitiveType.Plane, "Far Grass", decor, new Vector3(0f, -0.05f, 0f), new Vector3(100f, 1f, 100f), grass);
            Show(PrimitiveType.Cube, "Storage Slab", decor, new Vector3(-1f, -0.046f, -26.5f), new Vector3(46f, 0.1f, 8f), slab);

            Show(PrimitiveType.Cube, "Customer Slab", decor, new Vector3(35.5f, -0.045f, -21.5f), new Vector3(25f, 0.1f, 12.5f), slab);

            foreach (Vector3 side in new[] { Vector3.forward, Vector3.right, Vector3.back, Vector3.left })
            {
                Quaternion turn = Quaternion.LookRotation(side);
                for (float along = -FenceDistance + 2f; along < FenceDistance; along += FenceLength)
                {
                    Vector3 position = turn * new Vector3(along, 0f, FenceDistance);
                    bool isGate = (side == Vector3.left && Mathf.Abs(position.z - GateZ) < FenceLength)
                        || (side == Vector3.right && Mathf.Abs(position.z - CustomerGateZ) < FenceLength * 0.5f);
                    if (!isGate)
                    {
                        AddMesh(decor, "Fence", position, turn.eulerAngles.y);
                    }
                }
            }

            var dice = new System.Random(7);
            for (int i = 0; i < 90; i++)
            {
                float angle = (float)(dice.NextDouble() * Math.PI * 2);
                float distance = 74f + (float)dice.NextDouble() * 60f;
                MeshRenderer tree = AddMesh(
                    decor,
                    dice.Next(3) == 0 ? "TreeRound" : "TreeTall",
                    new Vector3(Mathf.Cos(angle) * distance, -0.05f, Mathf.Sin(angle) * distance),
                    dice.Next(360));
                tree.transform.localScale = Vector3.one * (1.2f + (float)dice.NextDouble());
            }

            for (int i = 0; i < 220; i++)
            {
                // Tufts and bushes keep off the lot itself, where road will lie.
                var spot = new Vector3((float)dice.NextDouble() * 94f - 47f, 0f, (float)dice.NextDouble() * 94f - 47f);
                bool onLotOrSlab = Mathf.Abs(spot.x) < 27f && spot.z > -32f && spot.z < 31f;
                bool onDrive = spot.x < 0f && Mathf.Abs(spot.z - GateZ) < 3f;
                bool onCustomerSlab = spot.x > 22.5f && Mathf.Abs(spot.z + 21.5f) < 6.8f;
                if (!onLotOrSlab && !onDrive && !onCustomerSlab)
                {
                    MeshRenderer tuft = AddMesh(decor, "GrassTuft", spot, dice.Next(360));
                    tuft.transform.localScale = Vector3.one * (0.8f + (float)dice.NextDouble());
                }
            }

            for (int i = 0; i < 36; i++)
            {
                float along = (float)dice.NextDouble() * 100f - 50f;
                Vector3 spot = Quaternion.Euler(0f, dice.Next(4) * 90f, 0f) * new Vector3(along, 0f, 51f + (float)dice.NextDouble() * 6f);
                AddMesh(decor, "Bush", spot, dice.Next(360)).transform.localScale = Vector3.one * (1f + (float)dice.NextDouble());
            }

            for (int i = 0; i < 9; i++)
            {
                Vector3 far = Quaternion.Euler(0f, i * 40f + dice.Next(18), 0f) * Vector3.forward;
                AddMesh(decor, "Hill", far * (215f + dice.Next(40)), dice.Next(360));
                Vector3 high = Quaternion.Euler(0f, i * 40f + 20f + dice.Next(16), 0f) * new Vector3(0f, 58f + dice.Next(30), 170f + dice.Next(60));
                MeshRenderer cloud = AddMesh(decor, "Cloud", high, dice.Next(360));
                cloud.transform.localScale = Vector3.one * (1f + (float)dice.NextDouble() * 0.8f);
                cloud.shadowCastingMode = ShadowCastingMode.Off;
            }

            var lamps = new List<Light>();
            foreach (Vector3 corner in new[] { new Vector3(-29f, 0f, -20f), new Vector3(29f, 0f, -11f), new Vector3(-29f, 0f, 32f), new Vector3(29f, 0f, 32f) })
            {
                Vector3 inwards = new Vector3(0f, 0f, 4f) - corner;
                MeshRenderer mast = AddMesh(decor, "LightMast", corner, Quaternion.LookRotation(inwards).eulerAngles.y);
                var pole = mast.gameObject.AddComponent<CapsuleCollider>();
                pole.radius = 0.3f;
                pole.height = 7f;
                pole.center = Vector3.up * 3.5f;
                lamps.Add(AddLamp(mast.transform));
            }

            SetUpLight(lamps);
        }

        static Light AddLamp(Transform mast)
        {
            var lamp = new GameObject("Lamp").AddComponent<Light>();
            lamp.transform.SetParent(mast, false);
            lamp.transform.SetLocalPositionAndRotation(new Vector3(0f, 6.8f, 0.6f), Quaternion.Euler(16f, 0f, 0f));
            lamp.type = LightType.Spot;
            lamp.color = new Color(1f, 0.9f, 0.7f);
            lamp.intensity = 160f;
            lamp.range = 70f;
            lamp.spotAngle = 100f;
            lamp.innerSpotAngle = 20f;
            return lamp;
        }

        static void SetUpLight(List<Light> lamps)
        {
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogStartDistance = 70f;
            RenderSettings.fogEndDistance = 420f;
            Light sun = Object.FindObjectsByType<Light>(FindObjectsSortMode.None).First(light => light.type == LightType.Directional);
            sun.shadows = LightShadows.Soft;
            var light = new GameObject("Day Light").AddComponent<DayLight>();
            Set(light, "day", Object.FindFirstObjectByType<DayManager>());
            Set(light, "sun", sun);
            Set(light, "lamps", lamps.Cast<Object>().ToArray());
            Set(light, "skybox", LoadOrCreateSky());
            SetMood(light, "daytime", new Vector3(50f, -35f, 0f), 1.15f, "FFF3DE", "4B93DB", "CFE8F5", "8A9BB0", "7C8A8C", "565F50");
            SetMood(light, "evening", new Vector3(24f, -62f, 0f), 0.95f, "FFD0A0", "46568F", "F7BE93", "7F8799", "7F7B78", "50504C");
        }

        static void SetMood(DayLight light, string name, Vector3 sunAngles, float sunIntensity, params string[] colors)
        {
            var serialized = new SerializedObject(light);
            SerializedProperty mood = serialized.FindProperty(name);
            mood.FindPropertyRelative("SunAngles").vector3Value = sunAngles;
            mood.FindPropertyRelative("SunIntensity").floatValue = sunIntensity;
            string[] fields = { "SunColor", "SkyTop", "SkyHorizon", "AmbientSky", "AmbientSides", "AmbientGround" };
            for (int i = 0; i < fields.Length; i++)
            {
                ColorUtility.TryParseHtmlString("#" + colors[i], out Color color);
                mood.FindPropertyRelative(fields[i]).colorValue = color;
            }

            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        static Material LoadOrCreateSky()
        {
            const string path = ArtFolder + "/Sky.mat";
            var sky = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (sky == null)
            {
                sky = new Material(AssetDatabase.LoadAssetAtPath<Shader>(ArtFolder + "/GradientSky.shader"));
                AssetDatabase.CreateAsset(sky, path);
            }

            RenderSettings.skybox = sky;
            return sky;
        }

        static void Show(PrimitiveType shape, string name, Transform parent, Vector3 position, Vector3 scale, Material material)
        {
            GameObject shown = GameObject.CreatePrimitive(shape);
            Object.DestroyImmediate(shown.GetComponent<Collider>());
            shown.name = name;
            shown.transform.SetParent(parent, false);
            shown.transform.localPosition = position;
            shown.transform.localScale = scale;
            shown.GetComponent<MeshRenderer>().sharedMaterial = material;
        }

        static T Variant<T>(string name)
            where T : Component
        {
            return AssetDatabase.LoadAssetAtPath<T>(PrefabPath(name));
        }

        static void Set(Object target, string property, params Object[] values)
        {
            var serialized = new SerializedObject(target);
            SerializedProperty field = serialized.FindProperty(property);
            if (field.isArray)
            {
                field.arraySize = values.Length;
                for (int i = 0; i < values.Length; i++)
                {
                    field.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
                }
            }
            else
            {
                field.objectReferenceValue = values[0];
            }

            serialized.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
