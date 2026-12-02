using System.Collections.Generic;
using UnityEngine;

namespace NeighbourhoodStudio
{
    public sealed class RoadGraphDebugView : MonoBehaviour
    {
        [SerializeField, Range(0, 3)] private int growthSteps = 2;
        [SerializeField] private int seed = 42;
        [SerializeField] private bool useSketchExample;
        [SerializeField] private bool showContinuation;

        private void OnDrawGizmos()
        {
            var graph = useSketchExample
                ? RoadGraph.FromLayout(RoadLayout.FromSketchExample())
                : CreateFixture();
            Vector2 start = new Vector2(40, 55);

            var sourceEdges = new List<int>();

            for (int i = 0; i < graph.Edges.Count; i++)
            {
                if (graph.Edges[i].Kind == RoadKind.SketchedBranch)
                    sourceEdges.Add(i);
            }

            var steps = RoadGrowth.Run(graph, sourceEdges, growthSteps, seed);

            Gizmos.color = Color.gray;
            foreach (var step in steps)
                Gizmos.DrawLine(ToWorld(step.Start), ToWorld(step.ProposedEnd));

            var degree = new int[graph.Nodes.Count];

            for (int i = 0; i < graph.Edges.Count; i++)
            {
                var edge = graph.Edges[i];
                Gizmos.color = edge.Kind switch
                {
                    RoadKind.Main => Color.cyan,
                    RoadKind.SketchedBranch => Color.yellow,
                    RoadKind.Generated => Color.magenta,
                    _ => Color.white
                };

                Gizmos.DrawLine(ToWorld(graph.Nodes[edge.Start]),
                    ToWorld(graph.Nodes[edge.End]));

                degree[edge.Start]++;
                degree[edge.End]++;
            }

            for (int i = 0; i < graph.Nodes.Count; i++)
            {
                Vector3 position = ToWorld(graph.Nodes[i]);
                Gizmos.color = degree[i] > 2 ? Color.green : Color.white;
                Gizmos.DrawSphere(position, 0.8f);

#if UNITY_EDITOR
                UnityEditor.Handles.Label(position + new Vector3(1f, 0f, 1f),
                    $"Node {i} | Degree {degree[i]}");
#endif
            }
        }

        private static RoadGraph CreateFixture()
        {
            var layout = new RoadLayout();
            layout.Main.Add(new Vector2(20, 40));
            layout.Main.Add(new Vector2(100, 40));

            layout.Branches.Add(new List<Vector2>
            {
                new Vector2(40, 40), new Vector2(40, 70)
            });
            layout.Branches.Add(new List<Vector2>
            {
                new Vector2(80, 40), new Vector2(80, 70)
            });

            return RoadGraph.FromLayout(layout);
        }

        private static Vector3 ToWorld(Vector2 point)
        {
            return new Vector3(point.x, 0f, point.y);
        }
    }
}