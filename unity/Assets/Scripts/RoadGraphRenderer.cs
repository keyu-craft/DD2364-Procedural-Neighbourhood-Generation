using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace NeighbourhoodStudio
{
    [DisallowMultipleComponent]
    public sealed class RoadGraphRenderer : MonoBehaviour
    {
        [SerializeField] private Material roadMaterial;
        [SerializeField, Min(0.001f)] private float surfaceHeight = 0.04f;
        [SerializeField, Min(0.001f)] private float roadThickness = 0.04f;
        [SerializeField] private bool showGraphGizmos;

        private GameObject generatedRoot;
        private Mesh junctionMesh;
        private Material fallbackMaterial;
        private RoadGraph renderedGraph;

        internal void Render(RoadGraph graph, Vector3 siteOrigin)
        {
            Validate(graph);
            Mesh cubeMesh = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            if (cubeMesh == null)
                throw new InvalidOperationException("Unity's built-in cube mesh could not be loaded.");

            Material material = GetRoadMaterial();
            if (junctionMesh == null)
                junctionMesh = CreateJunctionMesh();

            var replacement = new GameObject("Generated Roads");
            replacement.transform.position = siteOrigin;
            replacement.transform.SetParent(transform, true);
            replacement.layer = gameObject.layer;
            replacement.SetActive(false);

            try
            {
                Transform segments = MakeGroup("Segments", replacement.transform);
                Transform junctions = MakeGroup("Junctions", replacement.transform);
                var degree = new int[graph.Nodes.Count];
                var radius = new float[graph.Nodes.Count];

                for (int i = 0; i < graph.Edges.Count; i++)
                {
                    var edge = graph.Edges[i];
                    Vector2 start = graph.Nodes[edge.Start];
                    Vector2 end = graph.Nodes[edge.End];
                    Vector2 delta = end - start;
                    if (delta.sqrMagnitude < 0.000001f)
                        continue;

                    Vector2 centre = (start + end) / 2f;
                    GameObject road = MakeMeshObject("Road " + i.ToString("D3") + " (" + edge.Kind + ")",
                        segments, cubeMesh, material);
                    road.transform.localPosition = new Vector3(centre.x,
                        surfaceHeight - roadThickness / 2f, centre.y);
                    road.transform.localRotation = Quaternion.Euler(0f,
                        -Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg, 0f);
                    road.transform.localScale = new Vector3(delta.magnitude, roadThickness, edge.Width);
                    degree[edge.Start]++;
                    degree[edge.End]++;
                    radius[edge.Start] = Mathf.Max(radius[edge.Start], edge.Width / 2f);
                    radius[edge.End] = Mathf.Max(radius[edge.End], edge.Width / 2f);
                }

                // Simple raised patches close corners without coplanar overlap with the road tops.
                // These are preview junctions, not a joined road-surface mesh.
                for (int i = 0; i < graph.Nodes.Count; i++)
                {
                    if (degree[i] < 2)
                        continue;
                    GameObject junction = MakeMeshObject("Junction " + i.ToString("D3"),
                        junctions, junctionMesh, material);
                    Vector2 node = graph.Nodes[i];
                    junction.transform.localPosition = new Vector3(node.x, surfaceHeight + 0.002f, node.y);
                    junction.transform.localScale = new Vector3(radius[i], 1f, radius[i]);
                }
            }
            catch
            {
                Destroy(replacement);
                throw;
            }

            Clear();
            generatedRoot = replacement;
            renderedGraph = graph;
            generatedRoot.SetActive(true);
        }

        public void Clear()
        {
            if (generatedRoot != null)
            {
                generatedRoot.SetActive(false);
                Destroy(generatedRoot);
                generatedRoot = null;
            }
            renderedGraph = null;
        }

        private void Validate(RoadGraph graph)
        {
            if (graph == null)
                throw new ArgumentNullException(nameof(graph));
            if (!float.IsFinite(surfaceHeight) || surfaceHeight <= 0f ||
                !float.IsFinite(roadThickness) || roadThickness <= 0f)
                throw new ArgumentException("Road surface height and thickness must be positive finite values.");
            foreach (Vector2 node in graph.Nodes)
                if (!float.IsFinite(node.x) || !float.IsFinite(node.y))
                    throw new ArgumentException("The road graph contains a non-finite position.");
            foreach (var edge in graph.Edges)
                if (edge.Start < 0 || edge.Start >= graph.Nodes.Count ||
                    edge.End < 0 || edge.End >= graph.Nodes.Count ||
                    !float.IsFinite(edge.Width) || edge.Width <= 0f)
                    throw new ArgumentException("The road graph contains an invalid edge or road width.");
        }

        private Material GetRoadMaterial()
        {
            if (roadMaterial != null)
                return roadMaterial;
            if (fallbackMaterial == null)
            {
                Shader shader = Shader.Find("Standard");
                if (shader == null)
                    throw new InvalidOperationException("Assign a road material to Road Graph Renderer.");
                fallbackMaterial = new Material(shader)
                {
                    name = "Preview road (runtime)",
                    hideFlags = HideFlags.DontSave,
                    color = new Color32(75, 79, 84, 255)
                };
                fallbackMaterial.SetFloat("_Metallic", 0f);
                fallbackMaterial.SetFloat("_Glossiness", 0.1f);
            }
            return fallbackMaterial;
        }

        private Transform MakeGroup(string name, Transform parent)
        {
            var group = new GameObject(name);
            group.layer = gameObject.layer;
            group.transform.SetParent(parent, false);
            return group.transform;
        }

        private GameObject MakeMeshObject(string name, Transform parent, Mesh mesh, Material material)
        {
            var item = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            item.layer = gameObject.layer;
            item.transform.SetParent(parent, false);
            item.GetComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer renderer = item.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = true;
            return item;
        }

        private static Mesh CreateJunctionMesh()
        {
            const int sides = 24;
            var vertices = new Vector3[sides + 1];
            var normals = new Vector3[sides + 1];
            var uv = new Vector2[sides + 1];
            var triangles = new int[sides * 3];
            normals[0] = Vector3.up;
            uv[0] = new Vector2(0.5f, 0.5f);
            for (int i = 0; i < sides; i++)
            {
                float angle = i * Mathf.PI * 2f / sides;
                vertices[i + 1] = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                normals[i + 1] = Vector3.up;
                uv[i + 1] = new Vector2(vertices[i + 1].x, vertices[i + 1].z) / 2f + uv[0];
                triangles[i * 3] = 0;
                triangles[i * 3 + 1] = (i + 1) % sides + 1;
                triangles[i * 3 + 2] = i + 1;
            }
            var mesh = new Mesh
            {
                name = "Preview junction (runtime)", hideFlags = HideFlags.DontSave,
                vertices = vertices, normals = normals, uv = uv, triangles = triangles
            };
            mesh.RecalculateBounds();
            return mesh;
        }

        private void OnDrawGizmosSelected()
        {
            if (!showGraphGizmos || renderedGraph == null || generatedRoot == null)
                return;
            Matrix4x4 previous = Gizmos.matrix;
            Gizmos.matrix = generatedRoot.transform.localToWorldMatrix;
            Gizmos.color = Color.yellow;
            foreach (var edge in renderedGraph.Edges)
            {
                Vector2 a = renderedGraph.Nodes[edge.Start];
                Vector2 b = renderedGraph.Nodes[edge.End];
                Gizmos.DrawLine(new Vector3(a.x, surfaceHeight + 0.1f, a.y),
                    new Vector3(b.x, surfaceHeight + 0.1f, b.y));
            }
            foreach (Vector2 node in renderedGraph.Nodes)
                Gizmos.DrawSphere(new Vector3(node.x, surfaceHeight + 0.1f, node.y), 0.3f);
            Gizmos.matrix = previous;
        }

        private void OnDestroy()
        {
            Clear();
            if (junctionMesh != null)
                Destroy(junctionMesh);
            if (fallbackMaterial != null)
                Destroy(fallbackMaterial);
        }
    }
}
