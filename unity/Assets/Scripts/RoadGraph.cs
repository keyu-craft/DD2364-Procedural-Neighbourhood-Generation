using System.Collections.Generic;
using UnityEngine;

namespace NeighbourhoodStudio
{
    internal enum RoadKind
    {
        Main,
        SketchedBranch,
        Generated
    }
    internal sealed class RoadGraph
    {
        private const float MergeDistanceSquared = 0.000001f;

        public readonly List<Vector2> Nodes = new();
        public readonly List<(int Start, int End, float Width, RoadKind Kind)> Edges = new();

        public static RoadGraph FromLayout(RoadLayout layout)
        {
            var graph = new RoadGraph();

            for (int i = 1; i < layout.Main.Count; i++)
            {
                Vector2 start = layout.Main[i - 1];
                Vector2 end = layout.Main[i];
                var splitPoints = new List<Vector2> { start, end };

                foreach (var branch in layout.Branches)
                {
                    if (branch.Count < 2)
                        continue;

                    Vector2 anchor = branch[0];
                    Vector2 projected = RoadLayout.Project(anchor, start, end);
                    if ((anchor - projected).sqrMagnitude <= MergeDistanceSquared)
                        splitPoints.Add(projected);
                }

                splitPoints.Sort((a, b) =>
                    (a - start).sqrMagnitude.CompareTo((b - start).sqrMagnitude));

                for (int j = 1; j < splitPoints.Count; j++)
                {
                    graph.AddEdge(splitPoints[j - 1], splitPoints[j],
                        DemoGenerator.MainWidth, RoadKind.Main);
                }
            }

            foreach (var branch in layout.Branches)
            {
                for (int i = 1; i < branch.Count; i++)
                {
                    graph.AddEdge(branch[i - 1], branch[i],
                        DemoGenerator.BranchWidth, RoadKind.SketchedBranch);
                }
            }

            return graph;
        }

        private void AddEdge(Vector2 start, Vector2 end, float width, RoadKind kind)
        {
            int startId = GetOrAddNode(start);
            int endId = GetOrAddNode(end);

            if (startId != endId)
                Edges.Add((startId, endId, width, kind));
        }

        public int SplitEdgeAt(int edgeIndex, Vector2 point)
        {
            var edge = Edges[edgeIndex];
            Vector2 onEdge = RoadLayout.Project(point, Nodes[edge.Start], Nodes[edge.End]);
            int junction = GetOrAddNode(onEdge);

            if (junction == edge.Start || junction == edge.End)
                return junction;

            Edges[edgeIndex] = (edge.Start, junction, edge.Width, edge.Kind);
            Edges.Add((junction, edge.End, edge.Width, edge.Kind));
            return junction;
        }
        internal int GetOrAddNode(Vector2 point)
        {
            int existing = Nodes.FindIndex(node =>
                (node - point).sqrMagnitude <= MergeDistanceSquared);

            if (existing >= 0)
                return existing;

            Nodes.Add(point);
            return Nodes.Count - 1;
        }
    }
}