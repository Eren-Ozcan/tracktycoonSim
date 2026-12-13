using System;
using System.Collections.Generic;
using System.IO;
using TrackTycoon.Core.Track;
using TrackTycoon.Gameplay.Track;
using UnityEditor;
using UnityEngine;

namespace TrackTycoon.EditorTools
{
    /// <summary>
    /// Builds the grey-box road meshes and piece prefabs from the shapes in Core. Meshes are refreshed in
    /// place; a prefab that already exists is never touched, so later art changes to it are safe.
    /// </summary>
    public static class GreyboxTrackPieces
    {
        const string PrefabFolder = "Assets/_Project/Prefabs/Track";
        const string ArtFolder = "Assets/_Project/Art/Greybox";
        const float RoadHeight = 0.1f;
        const float MarkingHeight = 0.01f;
        const int CornerSegmentsPerCell = 8;

        public static string PrefabPath(TrackPieceType type) => $"{PrefabFolder}/{type}.prefab";

        [MenuItem("Track Tycoon/Build Missing Grey-box Pieces")]
        public static void Build()
        {
            Directory.CreateDirectory(PrefabFolder);
            Directory.CreateDirectory(ArtFolder);
            AssetDatabase.Refresh();

            Material road = LoadOrCreateMaterial("Road", new Color(0.28f, 0.28f, 0.3f));
            Material marking = LoadOrCreateMaterial("Marking", new Color(0.9f, 0.9f, 0.9f));
            Mesh startMarking = SaveMesh("StartMarking", FillStartMarking);

            foreach (TrackPieceType type in Enum.GetValues(typeof(TrackPieceType)))
            {
                Mesh mesh = SaveMesh(type.ToString(), target => FillRoad(target, TrackPieceShape.Of(type)));
                if (AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath(type)) == null)
                {
                    CreatePrefab(type, mesh, road, type == TrackPieceType.StartLine ? startMarking : null, marking);
                }
            }

            AssetDatabase.SaveAssets();
        }

        static void CreatePrefab(TrackPieceType type, Mesh mesh, Material road, Mesh markingMesh, Material marking)
        {
            var root = new GameObject(type.ToString());
            var serialized = new SerializedObject(root.AddComponent<TrackPiece>());
            serialized.FindProperty("type").intValue = (int)type;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            // Visual and collision are separate children so the art step can replace one without the other.
            GameObject visual = AddChild(root, "Visual");
            AddRenderer(visual, mesh, road);
            if (markingMesh != null)
            {
                AddRenderer(AddChild(visual, "Marking"), markingMesh, marking);
            }

            AddChild(root, "Collision").AddComponent<MeshCollider>().sharedMesh = mesh;

            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath(type));
            UnityEngine.Object.DestroyImmediate(root);
        }

        static GameObject AddChild(GameObject parent, string name)
        {
            var child = new GameObject(name);
            child.transform.SetParent(parent.transform, false);
            return child;
        }

        static void AddRenderer(GameObject target, Mesh mesh, Material material)
        {
            target.AddComponent<MeshFilter>().sharedMesh = mesh;
            target.AddComponent<MeshRenderer>().sharedMaterial = material;
        }

        static Material LoadOrCreateMaterial(string name, Color color)
        {
            string path = $"{ArtFolder}/{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                Shader shader = Shader.Find("Universal Render Pipeline/Lit");
                if (shader == null)
                {
                    throw new InvalidOperationException("The URP Lit shader was not found.");
                }

                material = new Material(shader) { color = color };
                AssetDatabase.CreateAsset(material, path);
            }

            return material;
        }

        static Mesh SaveMesh(string name, Action<Mesh> fill)
        {
            string path = $"{ArtFolder}/{name}.asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            bool isNew = mesh == null;
            if (isNew)
            {
                mesh = new Mesh();
            }

            mesh.Clear();
            fill(mesh);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            if (isNew)
            {
                AssetDatabase.CreateAsset(mesh, path);
            }
            else
            {
                EditorUtility.SetDirty(mesh);
            }

            return mesh;
        }

        static void FillRoad(Mesh mesh, TrackPieceShape shape)
        {
            int segments = shape.IsCorner
                ? Mathf.CeilToInt(shape.Radius / TrackGrid.CellSize * CornerSegmentsPerCell)
                : 1;
            var vertices = new List<Vector3>();
            var triangles = new List<int>();

            for (int i = 0; i < segments; i++)
            {
                Section(shape, i / (float)segments, out Vector3 left, out Vector3 right);
                Section(shape, (i + 1) / (float)segments, out Vector3 nextLeft, out Vector3 nextRight);
                AddQuad(vertices, triangles, left, nextLeft, nextRight, right);
                AddQuad(vertices, triangles, Ground(left), Ground(nextLeft), nextLeft, left);
                AddQuad(vertices, triangles, Ground(nextRight), Ground(right), right, nextRight);
            }

            Section(shape, 0f, out Vector3 startLeft, out Vector3 startRight);
            Section(shape, 1f, out Vector3 endLeft, out Vector3 endRight);
            AddQuad(vertices, triangles, Ground(startRight), Ground(startLeft), startLeft, startRight);
            AddQuad(vertices, triangles, Ground(endLeft), Ground(endRight), endRight, endLeft);

            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
        }

        /// <summary>A line across the road and an arrow in the driving direction.</summary>
        static void FillStartMarking(Mesh mesh)
        {
            const float y = RoadHeight + MarkingHeight;
            const float half = TrackGrid.RoadWidth * 0.5f;
            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            AddQuad(
                vertices,
                triangles,
                new Vector3(-half, y, -0.25f),
                new Vector3(-half, y, 0.25f),
                new Vector3(half, y, 0.25f),
                new Vector3(half, y, -0.25f));

            int first = vertices.Count;
            vertices.Add(new Vector3(-0.6f, y, 0.6f));
            vertices.Add(new Vector3(0f, y, 1.6f));
            vertices.Add(new Vector3(0.6f, y, 0.6f));
            triangles.AddRange(new[] { first, first + 1, first + 2 });

            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
        }

        static void Section(TrackPieceShape shape, float t, out Vector3 left, out Vector3 right)
        {
            TrackPoint centre = shape.PointAt(t);
            TrackPoint across = shape.DirectionAt(t).Rotated(1) * (TrackGrid.RoadWidth * 0.5f);
            left = new Vector3(centre.X - across.X, RoadHeight, centre.Z - across.Z);
            right = new Vector3(centre.X + across.X, RoadHeight, centre.Z + across.Z);
        }

        static Vector3 Ground(Vector3 point) => new Vector3(point.x, 0f, point.z);

        /// <summary>Corners in clockwise order as seen from the visible side; edges stay hard.</summary>
        static void AddQuad(List<Vector3> vertices, List<int> triangles, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            int first = vertices.Count;
            vertices.AddRange(new[] { a, b, c, d });
            triangles.AddRange(new[] { first, first + 1, first + 2, first, first + 2, first + 3 });
        }
    }
}
