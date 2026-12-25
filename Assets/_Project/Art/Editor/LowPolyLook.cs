using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TrackTycoon.Gameplay.Building;
using TrackTycoon.Gameplay.Business;
using TrackTycoon.Gameplay.Day;
using TrackTycoon.Gameplay.Karts;
using TrackTycoon.Visuals;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace TrackTycoon.EditorTools
{
    public enum EveningLook { GoldenHour, BlueHour, PinkDusk }

    public enum GroundLook { Lawn, Dirt, Concrete }

    public enum ShineLook { Matte, Satin, Gloss }

    public enum MarkerLook { Red, Orange }

    public enum FlagSize { Normal, Tall }

    public struct Look
    {
        public EveningLook Evening;
        public GroundLook Ground;
        public ShineLook Shine;
        public MarkerLook Marker;
        public FlagSize Flag;
    }

    /// <summary>
    /// Light, ground, shine and marker colour of the low-poly lot. LowPolyLot builds the scene and then calls this.
    /// </summary>
    public static class LowPolyLook
    {
        /// <summary>
        /// The one place where the look of the game is chosen. Change a line, then run "Track Tycoon/Build Low-poly Lot".
        /// </summary>
        public static readonly Look Chosen = new Look
        {
            Evening = EveningLook.GoldenHour,
            Ground = GroundLook.Lawn,
            Shine = ShineLook.Satin,
            Marker = MarkerLook.Orange,
            Flag = FlagSize.Tall,
        };

        const string Art = "Assets/_Project/Art/LowPoly";
        const string Sources = Art + "/LookTextures";
        const string OwnFolder = Art + "/Look";

        // Where the materials, sheets and reflections of the look being built go.
        static string folder;

        [InitializeOnLoadMethod]
        static void Register() => LowPolyLot.Finishing = () =>
        {
            LowPolyPlayer.Dress();
            LowPolyKart.Dress();
            LowPolyHud.Dress();
            Apply(Chosen, OwnFolder);
        };

        /// <summary>Gives the open low-poly scene a look. Any other folder than the game's own leaves the game's prefabs alone.</summary>
        public static void Apply(Look look, string madeIn)
        {
            folder = madeIn;
            Directory.CreateDirectory(folder);
            AssetDatabase.Refresh();
            ImportTextures();
            DressGround(look.Ground);
            Material palette = AssetDatabase.LoadAssetAtPath<Material>(Art + "/Palette.mat");
            SetShine(palette, Chosen.Shine);
            if (look.Shine != Chosen.Shine)
            {
                palette = Repaint(palette, look.Shine);
            }

            DressMarker(look, palette);
            GameObject lamps = AddLamps(look.Evening);
            AddPictureEffects();
            AddLight(look.Evening, lamps);
        }

        /// <summary>LoadArt leaves the palette plain. Whoever does not go on to Apply gives it the shine back.</summary>
        public static void GiveShine() => SetShine(AssetDatabase.LoadAssetAtPath<Material>(Art + "/Palette.mat"), Chosen.Shine);

        /// <summary>The evening of the lot for another scene that only shows something. The lot has to be built before.</summary>
        public static void ShowEvening(Light sun)
        {
            folder = OwnFolder;
            AddPictureEffects();
            sun.shadows = LightShadows.Soft;
            Mood evening = EveningOf(Chosen.Evening);
            evening.Reflection = AssetDatabase.LoadAssetAtPath<Texture>(ReflectionPath(Chosen.Evening.ToString()));
            evening.Show(sun, Sky());
        }

        // ------------------------------------------------------------ materials

        static void ImportTextures()
        {
            foreach (string name in new[] { "Lawn", "Rough", "Dirt", "Concrete" })
            {
                Import($"{Sources}/{name}.png", importer =>
                {
                    importer.wrapMode = TextureWrapMode.Repeat;
                    importer.filterMode = FilterMode.Trilinear;
                    importer.anisoLevel = 9;
                });
            }

            foreach (string shine in Enum.GetNames(typeof(ShineLook)))
            {
                // Red is metal and alpha is smoothness, one swatch for each colour of the palette.
                Import($"{Sources}/Shine{shine}.png", importer =>
                {
                    importer.sRGBTexture = false;
                    KeepSwatches(importer);
                });
            }
        }

        static void Import(string path, Action<TextureImporter> set)
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            string before = EditorJsonUtility.ToJson(importer);
            set(importer);
            if (EditorJsonUtility.ToJson(importer) != before)
            {
                importer.SaveAndReimport();
            }
        }

        static void KeepSwatches(TextureImporter importer)
        {
            importer.filterMode = FilterMode.Point;
            importer.mipmapEnabled = false;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
        }

        static Material Material(string name, Action<Material> set)
        {
            string path = $"{folder}/{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(material, path);
            }

            set(material);
            EditorUtility.SetDirty(material);
            return material;
        }

        static void SetShine(Material palette, ShineLook shine)
        {
            palette.SetTexture("_MetallicGlossMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{Sources}/Shine{shine}.png"));
            palette.EnableKeyword("_METALLICSPECGLOSSMAP");
            palette.SetFloat("_Smoothness", 1f);
            EditorUtility.SetDirty(palette);
        }

        static Material GroundMaterial(string name, string texture, float tiling, float smoothness)
        {
            return Material(name, material =>
            {
                material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{Sources}/{texture}.png"));
                material.SetTextureScale("_BaseMap", new Vector2(tiling, tiling));
                material.color = Color.white;
                material.SetFloat("_Smoothness", smoothness);
            });
        }

        static void DressGround(GroundLook ground)
        {
            // The drawing of the meadow repeats every 32 m.
            GameObject.Find("Ground").GetComponent<MeshRenderer>().sharedMaterial = GroundMaterial("RoughNear", "Rough", 100f / 32f, 0.05f);
            Transform decor = GameObject.Find("Surroundings").transform;
            decor.Find("Far Grass").GetComponent<MeshRenderer>().sharedMaterial = GroundMaterial("RoughFar", "Rough", 1000f / 32f, 0.05f);
            Material slabs = GroundMaterial("Slabs", "Concrete", 1f, 0.15f);
            foreach (string slab in new[] { "Storage Slab", "Customer Slab" })
            {
                Transform old = decor.Find(slab);
                old.GetComponent<MeshRenderer>().enabled = false;
                Vector3 size = old.localScale;
                Sheet(slab + " Top", decor, new Rect(old.position.x - size.x / 2f, old.position.z - size.z / 2f, size.x, size.z), 0.004f, slabs);
            }

            // The lot is 13 cells of 4 m wide and long; cell borders lie at 2, 6, 10 ...
            Material lot = GroundMaterial("Lot" + ground, ground.ToString(), 1f, ground == GroundLook.Concrete ? 0.15f : 0.05f);
            Sheet("Lot Ground", decor, new Rect(-26f, -22f, 52f, 52f), 0.003f, lot);
        }

        /// <summary>A flat sheet whose texture repeats every 16 m, in step with the cells of the lot.</summary>
        static void Sheet(string name, Transform parent, Rect area, float height, Material material)
        {
            string path = $"{folder}/{name}.asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (mesh == null)
            {
                mesh = new Mesh { name = name };
                AssetDatabase.CreateAsset(mesh, path);
            }

            Vector3[] corners =
            {
                new Vector3(area.xMin, 0f, area.yMin), new Vector3(area.xMin, 0f, area.yMax),
                new Vector3(area.xMax, 0f, area.yMax), new Vector3(area.xMax, 0f, area.yMin),
            };
            mesh.vertices = corners;
            mesh.uv = corners.Select(corner => new Vector2(corner.x + 2f, corner.z + 2f) / 16f).ToArray();
            mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);
            var sheet = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            sheet.transform.SetParent(parent, false);
            sheet.transform.position = Vector3.up * height;
            sheet.GetComponent<MeshFilter>().sharedMesh = mesh;
            var shown = sheet.GetComponent<MeshRenderer>();
            shown.sharedMaterial = material;
            shown.shadowCastingMode = ShadowCastingMode.Off;
        }

        /// <summary>Another shine than the game's: every part that wears the palette, in the scene and in the prefabs that appear during play.</summary>
        static Material Repaint(Material before, ShineLook shine)
        {
            Material after = Material("Palette" + shine, material => material.CopyPropertiesFromMaterial(before));
            SetShine(after, shine);
            Swap(Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None), before, after);
            var site = Object.FindFirstObjectByType<BuildSite>();
            Replace(site, "piecePrefabs", before, after, shine);
            Replace(site, "barrierPrefab", before, after, shine);
            Replace(site.GetComponent<KartFleet>(), "kartPrefab", before, after, shine);
            Replace(Object.FindFirstObjectByType<CustomerCrowd>(), "figurePrefabs", before, after, shine);
            return after;
        }

        static void Swap(IEnumerable<MeshRenderer> parts, Material before, Material after)
        {
            foreach (MeshRenderer part in parts.Where(part => part.sharedMaterial == before))
            {
                part.sharedMaterial = after;
            }
        }

        static void Replace(Object owner, string field, Material before, Material after, ShineLook shine)
        {
            var serialized = new SerializedObject(owner);
            SerializedProperty property = serialized.FindProperty(field);
            IEnumerable<SerializedProperty> slots = property.isArray
                ? Enumerable.Range(0, property.arraySize).Select(property.GetArrayElementAtIndex)
                : new[] { property };
            foreach (SerializedProperty slot in slots)
            {
                Object old = slot.objectReferenceValue;
                GameObject prefab = old is Component component ? component.gameObject : (GameObject)old;
                GameObject repainted = Variant(prefab, $"{prefab.name}-{shine}", copy => Swap(copy.GetComponentsInChildren<MeshRenderer>(true), before, after));
                slot.objectReferenceValue = old is Component ? repainted.GetComponent(old.GetType()) : repainted;
            }

            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        static GameObject Variant(GameObject prefab, string name, Action<GameObject> change)
        {
            var copy = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            change(copy);
            GameObject saved = PrefabUtility.SaveAsPrefabAsset(copy, $"{folder}/{name}.prefab");
            Object.DestroyImmediate(copy);
            return saved;
        }

        static void DressMarker(Look look, Material palette)
        {
            Material paint = look.Marker == MarkerLook.Red ? palette : OrangePalette(palette);
            string mesh = look.Flag == FlagSize.Tall ? "OpenEndMarkerTall" : "OpenEndMarker";
            Mesh shape = AssetDatabase.LoadAllAssetsAtPath(Art + "/LowPolySet.fbx").OfType<Mesh>().Single(candidate => candidate.name == mesh);
            Action<GameObject> dress = marker =>
            {
                Transform shown = marker.transform.Find("OpenEndMarker");
                shown.GetComponent<MeshFilter>().sharedMesh = shape;
                shown.GetComponent<MeshRenderer>().sharedMaterial = paint;
            };
            string own = LowPolyLot.PrefabPath("OpenEndMarker");
            if (folder == OwnFolder)
            {
                using var open = new PrefabUtility.EditPrefabContentsScope(own);
                dress(open.prefabContentsRoot);
                return;
            }

            var markers = new SerializedObject(Object.FindFirstObjectByType<OpenEndMarkers>());
            markers.FindProperty("markerPrefab").objectReferenceValue =
                Variant(AssetDatabase.LoadAssetAtPath<GameObject>(own), $"OpenEndMarker-{look.Marker}-{look.Shine}-{look.Flag}", dress);
            markers.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>The palette with its red swatches turned orange.</summary>
        static Material OrangePalette(Material palette)
        {
            string path = folder + "/PaletteOrange.png";
            var pixels = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            pixels.LoadImage(File.ReadAllBytes(Art + "/Palette.png"));
            Color orange = Hex("FF7A1A");
            pixels.SetPixels(pixels.GetPixels().Select(color => ColorUtility.ToHtmlStringRGB(color) == "D9443A" ? orange : color).ToArray());
            File.WriteAllBytes(path, pixels.EncodeToPNG());
            Object.DestroyImmediate(pixels);
            AssetDatabase.ImportAsset(path);
            Import(path, KeepSwatches);
            return Material("PaletteOrange" + (palette.name == "Palette" ? string.Empty : "-" + palette.name), material =>
            {
                material.CopyPropertiesFromMaterial(palette);
                material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(path));
            });
        }

        // ------------------------------------------------------------ light

        static GameObject AddLamps(EveningLook evening)
        {
            float power = evening == EveningLook.BlueHour ? 380f : evening == EveningLook.GoldenHour ? 260f : 200f;
            Color warm = Hex("FFE2B0");
            bool dark = evening == EveningLook.BlueHour;
            Material lens = Glow("LampLens", new Color(1f, 0.86f, 0.62f), 5f);
            Material bulb = Glow("Bulb", new Color(1f, 0.72f, 0.38f), 5f);
            Transform decor = GameObject.Find("Surroundings").transform;
            var root = new GameObject("Evening Lamps");
            foreach (Transform mast in decor.Cast<Transform>().Where(part => part.name == "LightMast").ToList())
            {
                Floodlight(root.transform, mast, power, warm, lens, shadows: true);
            }

            Transform pattern = decor.Find("LightMast");
            foreach ((Vector3 foot, Vector3 aim) in new[]
            {
                (new Vector3(-29f, 0f, 6f), new Vector3(0f, 0f, 4f)), (new Vector3(29f, 0f, 12f), new Vector3(0f, 0f, 4f)),
                (new Vector3(-9f, 0f, -31.6f), new Vector3(-7f, 0f, -20f)), (new Vector3(11f, 0f, -31.6f), new Vector3(8f, 0f, -20f)),
                (new Vector3(47f, 0f, -16.5f), new Vector3(32f, 0f, -23f)),
            })
            {
                Transform mast = Object.Instantiate(pattern.gameObject, decor).transform;
                mast.name = "LightMast";
                mast.SetPositionAndRotation(foot, Quaternion.LookRotation(aim - foot));
                Floodlight(root.transform, mast, power * 0.45f, warm, lens, shadows: false);
            }

            Transform booth = Object.FindFirstObjectByType<TicketBooth>().transform;
            // One bulb under the middle of each stripe of the roof, close behind its front edge.
            for (int i = 0; i < 8; i++)
            {
                Ball(root.transform, booth.TransformPoint(new Vector3(-0.875f + i * 0.25f, 2.39f, -0.57f)), 0.09f, bulb);
            }

            PointLamp(root.transform, booth.TransformPoint(new Vector3(0f, 2.25f, -1.7f)), 7f, dark ? 3.2f : 2f);
            Transform board = Object.FindFirstObjectByType<OrderButton>().transform.parent.Find("OrderBoard");
            Transform day = Object.FindFirstObjectByType<DayBoard>().transform;
            // One lamp for the two bulbs of a sign: the two that this saves light the garage.
            foreach ((Transform sign, float height, float forward, float apart, float light) in new[] { (board, 2.02f, -0.3f, 1.15f, 3.4f), (day, 2.72f, -0.35f, 0.85f, 2.8f) })
            {
                Ball(root.transform, sign.TransformPoint(new Vector3(-apart, height, forward)), 0.12f, bulb);
                Ball(root.transform, sign.TransformPoint(new Vector3(apart, height, forward)), 0.12f, bulb);
                PointLamp(root.transform, sign.TransformPoint(new Vector3(0f, height, forward - 1.1f)), 6f, dark ? light * 1.6f : light);
            }

            Transform garage = GameObject.Find("Workshop").transform.Find("Garage");
            for (int place = -2; place <= 2; place++)
            {
                Ball(root.transform, garage.TransformPoint(new Vector3(place * 2.2f, 2.69f, -1.3f)), 0.14f, bulb);
            }

            foreach (float x in new[] { -2.9f, 2.9f })
            {
                // Well below the bulbs: close to them, it burns a bright spot into the roof.
                PointLamp(root.transform, garage.TransformPoint(new Vector3(x, 1.9f, -1.7f)), 8f, dark ? 4.5f : 3f);
            }

            return root;
        }

        static Material Glow(string name, Color color, float strength)
        {
            return Material(name, material =>
            {
                material.color = color;
                material.EnableKeyword("_EMISSION");
                material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                material.SetColor("_EmissionColor", color.linear * strength);
            });
        }

        static void Floodlight(Transform root, Transform mast, float power, Color color, Material lens, bool shadows)
        {
            foreach (float x in new[] { -1.1f, 0f, 1.1f })
            {
                GameObject face = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Object.DestroyImmediate(face.GetComponent<Collider>());
                face.transform.SetParent(root, false);
                face.transform.SetPositionAndRotation(mast.TransformPoint(new Vector3(x, 6.93f, 0.475f)), mast.rotation);
                face.transform.localScale = new Vector3(0.76f, 0.46f, 0.04f);
                var shown = face.GetComponent<MeshRenderer>();
                shown.sharedMaterial = lens;
                shown.shadowCastingMode = ShadowCastingMode.Off;
            }

            var lamp = new GameObject("Floodlight").AddComponent<Light>();
            lamp.transform.SetParent(root, false);
            lamp.transform.SetPositionAndRotation(mast.TransformPoint(new Vector3(0f, 6.9f, 0.7f)), mast.rotation * Quaternion.Euler(27f, 0f, 0f));
            lamp.type = LightType.Spot;
            lamp.color = color;
            lamp.intensity = power;
            lamp.range = 60f;
            lamp.spotAngle = 118f;
            lamp.innerSpotAngle = 40f;
            lamp.shadows = shadows ? LightShadows.Soft : LightShadows.None;
        }

        static void PointLamp(Transform root, Vector3 position, float range, float power)
        {
            var lamp = new GameObject("Small Lamp").AddComponent<Light>();
            lamp.transform.SetParent(root, false);
            lamp.transform.position = position;
            lamp.type = LightType.Point;
            lamp.color = new Color(1f, 0.82f, 0.56f);
            lamp.range = range;
            lamp.intensity = power;
        }

        static void Ball(Transform root, Vector3 position, float size, Material material)
        {
            GameObject ball = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Object.DestroyImmediate(ball.GetComponent<Collider>());
            ball.transform.SetParent(root, false);
            ball.transform.position = position;
            ball.transform.localScale = Vector3.one * size;
            var shown = ball.GetComponent<MeshRenderer>();
            shown.sharedMaterial = material;
            shown.shadowCastingMode = ShadowCastingMode.Off;
        }

        static void AddPictureEffects()
        {
            string path = folder + "/PictureEffects.asset";
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, path);
                profile.Add<Tonemapping>();
                profile.Add<Bloom>();
                profile.Add<ColorAdjustments>();
                profile.Add<Vignette>();
                foreach (VolumeComponent part in profile.components)
                {
                    AssetDatabase.AddObjectToAsset(part, profile);
                }
            }

            // The threshold lies above lit concrete and sky: only the sun, lamps and small glints glow.
            profile.TryGet(out Tonemapping tones);
            tones.mode.Override(TonemappingMode.Neutral);
            profile.TryGet(out Bloom bloom);
            bloom.threshold.Override(1.3f);
            bloom.intensity.Override(0.3f);
            bloom.scatter.Override(0.6f);
            profile.TryGet(out ColorAdjustments grade);
            grade.postExposure.Override(0.25f);
            grade.contrast.Override(8f);
            grade.saturation.Override(6f);
            profile.TryGet(out Vignette vignette);
            vignette.intensity.Override(0.12f);
            foreach (VolumeComponent part in profile.components)
            {
                EditorUtility.SetDirty(part);
            }

            EditorUtility.SetDirty(profile);
            var effects = new GameObject("Picture Effects");
            effects.AddComponent<PictureQuality>();
            var volume = effects.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = profile;
        }

        static void AddLight(EveningLook look, GameObject lamps)
        {
            Light sun = Object.FindObjectsByType<Light>(FindObjectsSortMode.None).First(candidate => candidate.type == LightType.Directional);
            sun.shadows = LightShadows.Soft;
            Material sky = Sky();
            Mood daytime = Daytime();
            Mood evening = EveningOf(look);
            daytime.Reflection = Reflection(daytime, sun, sky, "Day", 0.65f);
            evening.Reflection = Reflection(evening, sun, sky, look.ToString(), 0.3f);
            var light = new GameObject("Day Light").AddComponent<DayLight>();
            light.SetUp(Object.FindFirstObjectByType<DayManager>(), sun, lamps, sky, daytime, evening);
            evening.Show(sun, sky);
        }

        static Mood EveningOf(EveningLook look) => look == EveningLook.GoldenHour ? GoldenHour() : look == EveningLook.BlueHour ? BlueHour() : PinkDusk();

        static string ReflectionPath(string name) => $"{folder}/Reflection-{name}.exr";

        static Material Sky()
        {
            string path = folder + "/Sky.mat";
            var shader = AssetDatabase.LoadAssetAtPath<Shader>(Art + "/LowSunSky.shader");
            var sky = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (sky == null)
            {
                sky = new Material(shader);
                AssetDatabase.CreateAsset(sky, path);
            }

            sky.shader = shader;

            return sky;
        }

        /// <summary>
        /// What shiny things mirror: only the sky, paler than it is, above grey ground. The real lawn turned bare metal
        /// green and the real blue sky turned the road far away teal.
        /// </summary>
        static Texture Reflection(Mood mood, Light sun, Material sky, string name, float pale)
        {
            string path = ReflectionPath(name);
            Color ground = Paler(mood.AmbientSides, 0.75f) * 0.85f;
            ground.a = 1f;
            mood.SkyTop = Paler(mood.SkyTop, pale);
            mood.SkyMiddle = Paler(mood.SkyMiddle, pale);
            mood.SkyHorizon = Paler(mood.SkyHorizon, pale);
            mood.Glow = Paler(mood.Glow, pale);
            mood.DiscPower = 0f;
            mood.Show(sun, sky);
            sky.SetColor("_GroundColor", ground);
            var probe = new GameObject("Probe").AddComponent<ReflectionProbe>();
            probe.mode = ReflectionProbeMode.Baked;
            probe.resolution = 256;
            probe.hdr = true;
            probe.clearFlags = ReflectionProbeClearFlags.Skybox;
            probe.cullingMask = 0;
            bool baked = Lightmapping.BakeReflectionProbe(probe, path);
            Object.DestroyImmediate(probe.gameObject);
            sky.SetColor("_GroundColor", Color.clear);
            AssetDatabase.ImportAsset(path);
            var cube = AssetDatabase.LoadAssetAtPath<Texture>(path);
            if (!baked || cube == null)
            {
                throw new InvalidOperationException($"The reflection {path} was not baked.");
            }

            return cube;
        }

        static Color Paler(Color color, float amount) => Color.Lerp(color, new Color(color.grayscale, color.grayscale, color.grayscale), amount);

        static Color Hex(string code)
        {
            ColorUtility.TryParseHtmlString("#" + code, out Color color);
            return color;
        }

        static Mood Daytime() => new Mood
        {
            SunAngles = new Vector3(48f, -35f, 0f), SunColor = Hex("FFF1D6"), SunIntensity = 1.3f,
            SkyTop = Hex("3F8FDC"), SkyMiddle = Hex("86BFE9"), SkyHorizon = Hex("D6ECF7"), MiddleHeight = 0.35f,
            Glow = Hex("FFF6E4"), GlowAmount = 0.5f, GlowNear = 9f, GlowWide = 26f, Disc = Hex("FFF6E0"), DiscPower = 6f,
            AmbientSky = Hex("9DB7D9"), AmbientSides = Hex("A9ADB0"), AmbientGround = Hex("706E67"),
            FogStart = 90f, FogEnd = 450f,
        };

        static Mood GoldenHour() => new Mood
        {
            SunAngles = new Vector3(14f, 130f, 0f), SunColor = Hex("FFB070"), SunIntensity = 1.5f,
            SkyTop = Hex("3E5596"), SkyMiddle = Hex("D08E80"), SkyHorizon = Hex("FBB56E"), MiddleHeight = 0.34f,
            Glow = Hex("FFA45C"), GlowAmount = 0.75f, GlowNear = 10f, GlowWide = 34f, Disc = Hex("FFC070"), DiscPower = 6f,
            AmbientSky = Hex("7B86B4"), AmbientSides = Hex("A08C90"), AmbientGround = Hex("5C5A50"),
            FogStart = 60f, FogEnd = 380f,
        };

        static Mood BlueHour() => new Mood
        {
            SunAngles = new Vector3(35f, 130f, 0f), SunColor = Hex("8FA6E8"), SunIntensity = 0.12f,
            SkyTop = Hex("0F1A40"), SkyMiddle = Hex("33488A"), SkyHorizon = Hex("B97F86"), MiddleHeight = 0.2f,
            AmbientSky = Hex("3F5088"), AmbientSides = Hex("3E4670"), AmbientGround = Hex("2A2E40"),
            FogStart = 60f, FogEnd = 380f,
        };

        static Mood PinkDusk() => new Mood
        {
            SunAngles = new Vector3(24f, -62f, 0f), SunColor = Hex("FFD0A0"), SunIntensity = 0.95f,
            SkyTop = Hex("46568F"), SkyMiddle = Hex("B98BA0"), SkyHorizon = Hex("F7BE93"), MiddleHeight = 0.45f,
            AmbientSky = Hex("7F8799"), AmbientSides = Hex("7F7B78"), AmbientGround = Hex("50504C"),
            FogStart = 70f, FogEnd = 420f,
        };
    }
}
