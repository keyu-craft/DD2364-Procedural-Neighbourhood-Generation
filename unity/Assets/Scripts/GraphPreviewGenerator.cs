namespace NeighbourhoodStudio
{
    internal static class GraphPreviewGenerator
    {
        public static GeneratedLayout Generate(RoadLayout roads, int seed, float density)
        {

            float roadLength = 140f;

            var graph = LSystem.Generate(roads, seed, density, roadLength);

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