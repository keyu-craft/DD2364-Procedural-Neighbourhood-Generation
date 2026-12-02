using System.Collections.Generic;

namespace NeighbourhoodStudio
{
    internal static class GraphPreviewGenerator
    {
        public static GeneratedLayout Generate(RoadLayout roads, int seed)
        {
            var graph = RoadGraph.FromLayout(roads);
            var sourceEdges = new List<int>();

            for (int i = 0; i < graph.Edges.Count; i++)
            {
                if (graph.Edges[i].Kind == RoadKind.SketchedBranch)
                    sourceEdges.Add(i);
            }

            RoadGrowth.Run(graph, sourceEdges, maxSteps: 8, seed: seed);

            var result = new GeneratedLayout();

            foreach (var edge in graph.Edges)
            {
                if (edge.Kind == RoadKind.Generated)
                {
                    result.Secondary.Add(new RoadSegment(
                        graph.Nodes[edge.Start],
                        graph.Nodes[edge.End],
                        edge.Width));
                }
            }

            return result;
        }
    }
}