using System;
using System.Linq;
using TrackTycoon.Visuals;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace TrackTycoon.EditorTools
{
    /// <summary>
    /// What stands behind the main menu: a finished track in the evening, seen by a camera that does not move. It is
    /// made of the meshes of the low-poly set only; nothing in it runs or collides. Run it again after the set, the
    /// look or the lot has changed.
    /// </summary>
    public static class LowPolyMenu
    {
        const string ScenePath = "Assets/_Project/Scenes/MainMenu.unity";
        const string ChequerPath = "Assets/_Project/Screens/Chequer.png";
        const string LookFolder = "Assets/_Project/Art/LowPoly/Look";
        const string Name = "Background";

        // The page covers the middle half of the picture, so the karts stand to its left and right.
        static readonly Vector3 Eye = new Vector3(0f, 1.75f, -7.2f);
        static readonly Vector3 LookedAt = new Vector3(0f, 1.1f, 2f);
        const float FieldOfView = 50f;

        // The sun is low; from here it shines from behind the left shoulder.
        const float Facing = 78f;

        [MenuItem("Track Tycoon/Build Menu Background")]
        public static void Build()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                return;
            }

            LowPolyLot.LoadArt();
            LowPolyLook.GiveShine();
            ImportChequer();
            var scene = EditorSceneManager.OpenScene(ScenePath);
            foreach (GameObject old in scene.GetRootGameObjects().Where(root => root.name == Name))
            {
                Object.DestroyImmediate(old);
            }

            Transform all = new GameObject(Name).transform;
            AddTrack(all);
            AddKart(all, new Vector3(-4.4f, 0f, -0.3f), 82f, "Red", new Color32(217, 68, 58, 255));
            AddKart(all, new Vector3(4.75f, 0f, 0.55f), 96f, "Blue", new Color32(63, 143, 208, 255));
            AddKart(all, new Vector3(-1.5f, 0f, 16.4f), 268f, "Yellow", new Color32(245, 184, 61, 255));
            AddSurroundings(all);
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.transform.SetParent(all, false);
            all.rotation = Quaternion.Euler(0f, Facing, 0f);
            LowPolyLook.ShowEvening(sun);
            Object.FindFirstObjectByType<PictureQuality>().transform.SetParent(all);

            Camera camera = Object.FindFirstObjectByType<Camera>();
            camera.clearFlags = CameraClearFlags.Skybox;
            camera.cullingMask = ~0;
            camera.fieldOfView = FieldOfView;
            Vector3 eye = all.TransformPoint(Eye);
            camera.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(all.TransformPoint(LookedAt) - eye));
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
        }

        static void ImportChequer()
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(ChequerPath);
            importer.mipmapEnabled = false;
            importer.wrapMode = TextureWrapMode.Repeat;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
        }

        /// <summary>A closed lap. In front it runs past the camera from left to right, and behind it comes back.</summary>
        static void AddTrack(Transform all)
        {
            Transform track = Group(all, "Track");
            for (int i = -1; i <= 1; i++)
            {
                LowPolyLot.AddMesh(track, i == 0 ? "StartLine" : "Straight", new Vector3(i * 4f, 0f, 0f), 90f);
                LowPolyLot.AddMesh(track, "Straight", new Vector3(i * 4f, 0f, 16f), 270f);
            }

            foreach (float side in new[] { -1f, 1f })
            {
                LowPolyLot.AddMesh(track, "Straight", new Vector3(side * 12f, 0f, 8f), side > 0f ? 0f : 180f);
            }

            // All of them turn left, so each is a right corner that is driven the other way round.
            foreach ((Vector3 place, float yaw) in new[]
            {
                (new Vector3(12f, 0f, 4f), 180f), (new Vector3(8f, 0f, 16f), 90f), (new Vector3(-12f, 0f, 12f), 0f), (new Vector3(-8f, 0f, 0f), 270f),
            })
            {
                LowPolyLot.AddMesh(track, "CornerRight", place, yaw);
                LowPolyLot.AddMesh(track, "BarrierTight", place, yaw);
            }
        }

        static void AddKart(Transform all, Vector3 place, float yaw, string paint, Color color)
        {
            const float RoadHeight = 0.1f;
            Transform kart = Group(all, "Kart " + paint);
            kart.SetLocalPositionAndRotation(place + Vector3.up * RoadHeight, Quaternion.Euler(0f, yaw, 0f));
            LowPolyLot.AddMesh(kart, "KartFrame");
            LowPolyLot.AddMesh(kart, "KartDriver");
            LowPolyLot.AddMesh(kart, "KartPaint").sharedMaterial = Paint(paint, color);
            foreach (float side in new[] { -0.48f, 0.48f })
            {
                LowPolyLot.AddMesh(kart, "KartFrontWheel", new Vector3(side, 0f, 0.62f));
                LowPolyLot.AddMesh(kart, "KartRearWheel", new Vector3(side, 0f, -0.6f));
            }
        }

        /// <summary>In the game each kart is given its colour while it runs; here nothing runs.</summary>
        static Material Paint(string name, Color color)
        {
            string path = $"{LookFolder}/MenuKart{name}.mat";
            var paint = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (paint == null)
            {
                paint = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(paint, path);
            }

            paint.CopyPropertiesFromMaterial(AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Art/LowPoly/Palette.mat"));
            paint.color = color;
            EditorUtility.SetDirty(paint);
            return paint;
        }

        static void AddSurroundings(Transform all)
        {
            Transform decor = Group(all, "Surroundings");
            // The same sheets as on the lot, so the drawing of the grass has the same size.
            Ground(decor, "Meadow", -0.05f, Resources.GetBuiltinResource<Mesh>("New-Plane.fbx"), 100f, "RoughFar");
            Ground(decor, "Lawn", 0.003f, AssetDatabase.LoadAssetAtPath<Mesh>(LookFolder + "/Lot Ground.asset"), 1f, "LotLawn");
            LowPolyLot.AddMesh(decor, "Garage", new Vector3(-9f, 0f, 27f), 0f);
            foreach (Vector3 foot in new[] { new Vector3(-18f, 0f, 21f), new Vector3(17.5f, 0f, 21f) })
            {
                LowPolyLot.AddMesh(decor, "LightMast", foot, Quaternion.LookRotation(new Vector3(0f, 0f, 8f) - foot).eulerAngles.y);
            }

            LowPolyLot.AddMesh(decor, "Truck", new Vector3(9.5f, 0f, 24.5f), 62f);
            for (int i = 0; i < 3; i++)
            {
                LowPolyLot.AddMesh(decor, "TyreStack", new Vector3(8.1f + i * 0.75f, 0f, 2.9f + i % 2 * 0.2f), i * 40f);
                LowPolyLot.AddMesh(decor, "TyreStack", new Vector3(-9.6f + i * 0.75f, 0f, 3.1f - i % 2 * 0.2f), i * 40f);
            }

            for (float x = -42f; x <= 42f; x += 4f)
            {
                LowPolyLot.AddMesh(decor, "Fence", new Vector3(x, 0f, 31f));
            }

            var dice = new System.Random(11);
            for (int i = 0; i < 44; i++)
            {
                // In front of the camera only.
                Vector3 spot = Around(dice, 58f, 36f + (float)dice.NextDouble() * 55f);
                Scaled(LowPolyLot.AddMesh(decor, dice.Next(3) == 0 ? "TreeRound" : "TreeTall", spot, dice.Next(360)), 1.2f + (float)dice.NextDouble());
            }

            for (int i = 0; i < 26; i++)
            {
                var spot = new Vector3((float)dice.NextDouble() * 60f - 30f, 0f, 28.5f + (float)dice.NextDouble() * 2f);
                bool isBehindGarage = spot.x > -16f && spot.x < -2f;
                if (!isBehindGarage)
                {
                    Scaled(LowPolyLot.AddMesh(decor, i % 3 == 0 ? "Bush" : "GrassTuft", spot, dice.Next(360)), 0.9f + (float)dice.NextDouble());
                }
            }

            for (int i = -2; i <= 2; i++)
            {
                LowPolyLot.AddMesh(decor, "Hill", Quaternion.Euler(0f, i * 26f + dice.Next(10), 0f) * Vector3.forward * (215f + dice.Next(40)), dice.Next(360));
                Vector3 high = Quaternion.Euler(0f, i * 19f + dice.Next(8), 0f) * new Vector3(0f, 58f + dice.Next(26), 180f + dice.Next(50));
                Scaled(LowPolyLot.AddMesh(decor, "Cloud", high, dice.Next(360)), 1f + (float)dice.NextDouble() * 0.8f);
            }
        }

        static Vector3 Around(System.Random dice, float degrees, float distance)
        {
            float angle = ((float)dice.NextDouble() * 2f - 1f) * degrees;
            return Quaternion.Euler(0f, angle, 0f) * Vector3.forward * distance + Vector3.down * 0.05f;
        }

        static void Scaled(MeshRenderer part, float scale) => part.transform.localScale = Vector3.one * scale;

        static void Ground(Transform parent, string name, float height, Mesh sheet, float scale, string material)
        {
            var ground = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            ground.transform.SetParent(parent, false);
            ground.transform.localPosition = Vector3.up * height;
            ground.transform.localScale = new Vector3(scale, 1f, scale);
            ground.GetComponent<MeshFilter>().sharedMesh = sheet;
            ground.GetComponent<MeshRenderer>().sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>($"{LookFolder}/{material}.mat");
        }

        static Transform Group(Transform parent, string name)
        {
            Transform group = new GameObject(name).transform;
            group.SetParent(parent, false);
            return group;
        }
    }
}
