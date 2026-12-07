using System;
using UnityEngine;

namespace NeighbourhoodStudio
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(RoadGraphRenderer))]
    public sealed class NeighbourhoodGenerator : MonoBehaviour
    {
        [SerializeField] private bool generateOnPlay = true;
        [Tooltip("The ground's world X/Z bounds define the generation area.")]
        [SerializeField] private MeshRenderer ground;
        [Tooltip("Metres along world X/Z from the ground's minimum X/Z corner.")]
        [SerializeField] private Vector2[] mainRoadPoints =
        {
            new Vector2(20f, 43f), new Vector2(100f, 43f)
        };
        [SerializeField, Min(0)] private int seed = 42;
        [SerializeField, Range(0f, 1f)] private float density = 0.2f;
        [SerializeField, Min(1f)] private float maximumRoadLength = 40f;

        private RoadGraphRenderer roadRenderer;

        private void Start()
        {
            if (generateOnPlay)
                Generate();
        }

        [ContextMenu("Generate")]
        public void Generate()
        {
            if (!Application.isPlaying)
                return;

            try
            {
                if (ground == null)
                    throw new InvalidOperationException("Assign the Ground object's Mesh Renderer.");

                Bounds bounds = ground.bounds;
                var layout = new RoadLayout();
                if (mainRoadPoints != null)
                    layout.Main.AddRange(mainRoadPoints);

                RoadGraph graph = GraphPreviewGenerator.GenerateLSystemGraph(
                    layout, seed, density, maximumRoadLength, bounds.size.x, bounds.size.z);
                GetRoadRenderer().Render(graph, SiteOrigin(bounds));
            }
            catch (Exception exception)
            {
                Debug.LogError("Road generation failed: " + exception.Message, this);
            }
        }

        [ContextMenu("Generate", true)]
        private bool CanGenerate() => Application.isPlaying && isActiveAndEnabled;

        [ContextMenu("Clear")]
        public void Clear()
        {
            if (Application.isPlaying)
                GetRoadRenderer().Clear();
        }

        [ContextMenu("Clear", true)]
        private bool CanClear() => Application.isPlaying;

        private RoadGraphRenderer GetRoadRenderer()
        {
            if (roadRenderer == null)
                roadRenderer = GetComponent<RoadGraphRenderer>();
            return roadRenderer;
        }

        private static Vector3 SiteOrigin(Bounds bounds) =>
            new Vector3(bounds.min.x, bounds.max.y, bounds.min.z);

        private void OnDrawGizmosSelected()
        {
            if (ground == null)
                return;

            Bounds bounds = ground.bounds;
            Matrix4x4 previous = Gizmos.matrix;
            Gizmos.matrix = Matrix4x4.Translate(SiteOrigin(bounds));
            Gizmos.color = new Color(0.5f, 0.7f, 0.5f, 0.8f);
            Gizmos.DrawWireCube(new Vector3(bounds.extents.x, 0f, bounds.extents.z),
                new Vector3(bounds.size.x, 0.1f, bounds.size.z));
            Gizmos.color = Color.cyan;
            if (mainRoadPoints != null)
            {
                for (int i = 1; i < mainRoadPoints.Length; i++)
                {
                    Vector2 a = mainRoadPoints[i - 1];
                    Vector2 b = mainRoadPoints[i];
                    Gizmos.DrawLine(new Vector3(a.x, 0.1f, a.y), new Vector3(b.x, 0.1f, b.y));
                }
            }
            Gizmos.matrix = previous;
        }
    }
}
