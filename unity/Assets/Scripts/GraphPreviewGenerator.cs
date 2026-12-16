using System;
using System.Collections.Generic;
using UnityEngine;

namespace NeighbourhoodStudio
{
    internal static class GraphPreviewGenerator
    {
        // Keep the full graph for scene renderers, including the main road and junctions.
        public static RoadGraph GenerateLSystemGraph(RoadLayout roads, int seed,
            float density = 0.2f, float maximumRoadLength = 40f,
            float siteWidth = -1f, float siteDepth = -1f)
        {
            if (siteWidth <= 0f) siteWidth = RoadLayout.Width;
            if (siteDepth <= 0f) siteDepth = RoadLayout.Depth;
            if (roads == null || roads.Main.Count < 2)
                throw new ArgumentException("The main road needs at least two points.", nameof(roads));
            if (seed < 0)
                throw new ArgumentOutOfRangeException(nameof(seed), "Use a non-negative seed.");
            if (!float.IsFinite(density) || density < 0f || density > 1f)
                throw new ArgumentOutOfRangeException(nameof(density), "Density must be between zero and one.");
            if (!float.IsFinite(maximumRoadLength) || maximumRoadLength < 1f)
                throw new ArgumentOutOfRangeException(nameof(maximumRoadLength), "Maximum road length must be at least one metre.");

            if (!float.IsFinite(siteWidth) || siteWidth <= 0f)
                throw new ArgumentOutOfRangeException(nameof(siteWidth), "Site width must be positive and finite.");
            if (!float.IsFinite(siteDepth) || siteDepth <= 0f)
                throw new ArgumentOutOfRangeException(nameof(siteDepth), "Site depth must be positive and finite.");

            for (int i = 0; i < roads.Main.Count; i++)
            {
                Vector2 point = roads.Main[i];
                if (!float.IsFinite(point.x) || !float.IsFinite(point.y) ||
                    point.x < 0f || point.x > siteWidth || point.y < 0f || point.y > siteDepth)
                    throw new ArgumentException(
                        $"Main road points must fit inside the {siteWidth:g} by {siteDepth:g} metre site.", nameof(roads));
                if (i > 0 && (point - roads.Main[i - 1]).sqrMagnitude < 0.000001f)
                    throw new ArgumentException("Consecutive main road points must be distinct.", nameof(roads));
            }

            return LSystem.Generate(roads, seed, density, maximumRoadLength, siteWidth, siteDepth);
        }

        public static GeneratedLayout Generate(RoadLayout roads, GenerationSettings settings)
        {
            const float roadLength = 140f;
            RoadGraph graph = GenerateLSystemGraph(roads, settings.Seed, settings.RoadDensity, roadLength);
            var result = new GeneratedLayout();
            var allRoads = new List<RoadSegment>(graph.Edges.Count);

            foreach (var edge in graph.Edges)
            {
                var segment = new RoadSegment(
                    graph.Nodes[edge.Start],
                    graph.Nodes[edge.End],
                    edge.Width);
                allRoads.Add(segment);
                if (edge.Kind == RoadKind.Generated)
                    result.Secondary.Add(segment);
            }

            // Include any user-sketched branches when placing/avoiding buildings.
            foreach (var branch in roads.Branches)
                allRoads.AddRange(DemoGenerator.Segments(branch, DemoGenerator.BranchWidth));

            DemoGenerator.PlaceBuildings(allRoads, result.Buildings, settings, new System.Random(settings.Seed));
            return result;
        }

        public static GeneratedLayout Generate(RoadLayout roads, int seed, float density)
        {
            return Generate(roads, new GenerationSettings(density, 8f, 12f, seed));
        }
    }
}
