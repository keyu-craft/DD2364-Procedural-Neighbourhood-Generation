using System.Collections.Generic;
using UnityEngine;

namespace NeighbourhoodStudio
{
    internal readonly struct GenerationSettings
    {
        public readonly float RoadDensity;
        public readonly float BuildingSpacing;
        public readonly float BuildingHeight;
        public readonly int Seed;

        public GenerationSettings(float roadDensity, float spacing, float height, int seed)
        {
            RoadDensity = Mathf.Clamp01(roadDensity);
            BuildingSpacing = Mathf.Max(1f, spacing);
            BuildingHeight = Mathf.Max(1f, height);
            Seed = seed;
        }
    }

    internal readonly struct RoadSegment
    {
        public readonly Vector2 Start;
        public readonly Vector2 End;
        public readonly float Width;
        public readonly int ParentBranch;
        public Vector2 Direction => (End - Start).normalized;
        public float Length => Vector2.Distance(Start, End);

        public RoadSegment(Vector2 start, Vector2 end, float width, int parentBranch = -1)
        {
            Start = start;
            End = end;
            Width = width;
            ParentBranch = parentBranch;
        }

        public float DistanceTo(Vector2 point) =>
            Vector2.Distance(point, RoadLayout.Project(point, Start, End));
    }

    internal readonly struct Building
    {
        public readonly Vector2 Centre;
        public readonly Vector2 Direction;
        public readonly float Width;
        public readonly float Depth;
        public readonly float Height;

        public Building(Vector2 centre, Vector2 direction, float width, float depth, float height)
        {
            Centre = centre;
            Direction = direction;
            Width = width;
            Depth = depth;
            Height = height;
        }

        public float Radius => new Vector2(Width, Depth).magnitude / 2f;

        public Vector2 Corner(int along, int across) => Centre + Direction * (along * Width / 2f)
            + new Vector2(-Direction.y, Direction.x) * (across * Depth / 2f);
    }

    internal sealed class GeneratedLayout
    {
        public readonly List<RoadSegment> Secondary = new();
        public readonly List<Building> Buildings = new();
    }

    // Sample generation for the Unity UI trial. Replace this entry point with the team's C# generators.
    internal static class DemoGenerator
    {
        public const float MainWidth = 4f;
        public const float BranchWidth = 3.2f;
        private const float SecondaryWidth = 2.5f;

        public static GeneratedLayout Generate(RoadLayout roads, GenerationSettings settings)
        {
            var random = new System.Random(settings.Seed);
            var result = new GeneratedLayout();
            var primary = Segments(roads.Main, MainWidth);
            var input = new List<RoadSegment>(primary);
            foreach (var branch in roads.Branches)
                input.AddRange(Segments(branch, BranchWidth));

            for (int i = 0; i < roads.Branches.Count; i++)
                GrowBranches(roads.Branches[i], i, input, primary, result.Secondary, settings.RoadDensity, random);

            input.AddRange(result.Secondary);
            PlaceBuildings(input, result.Buildings, settings, random);
            return result;
        }

        public static List<RoadSegment> Segments(IReadOnlyList<Vector2> path, float width)
        {
            var segments = new List<RoadSegment>();
            for (int i = 1; i < path.Count; i++)
            {
                if (Vector2.Distance(path[i - 1], path[i]) > 0.01f)
                    segments.Add(new RoadSegment(path[i - 1], path[i], width));
            }
            return segments;
        }

        private static void GrowBranches(IReadOnlyList<Vector2> path, int parent,
            List<RoadSegment> input, List<RoadSegment> primary, List<RoadSegment> output,
            float density, System.Random random)
        {
            float interval = 25f - density * 14f;
            float offset = interval * 0.45f;
            foreach (var road in Segments(path, BranchWidth))
            {
                float length = road.Length;
                Vector2 tangent = road.Direction;
                while (offset < length)
                {
                    Vector2 start = road.Start + tangent * offset;
                    offset += interval;
                    if (!RoadLayout.Inside(start, 4f) ||
                        primary.Exists(main => main.DistanceTo(start) < main.Width / 2f + 3f))
                        continue;

                    for (int side = -1; side <= 1; side += 2)
                    {
                        float angle = Mathf.Atan2(tangent.y, tangent.x) * Mathf.Rad2Deg +
                            side * 90f + (Next(random) - 0.5f) * 8f;
                        Vector2 direction = RoadLayout.Direction(angle);
                        float branchLength = 11f + 9f * Next(random);
                        while (branchLength >= 7f && !RoadLayout.Inside(start + direction * branchLength, 3f))
                            branchLength -= 2f;
                        if (branchLength < 7f)
                            continue;

                        Vector2 end = start + direction * branchLength;
                        if (!input.Exists(existing => Conflicts(start, end, existing)) &&
                            !output.Exists(existing => Conflicts(start, end, existing)))
                            output.Add(new RoadSegment(start, end, SecondaryWidth, parent));
                    }
                }
                offset -= length;
            }
        }

        private static bool Conflicts(Vector2 start, Vector2 end, RoadSegment road)
        {
            if (road.DistanceTo(end) < 3.7f)
                return true;
            float sideA = Cross(end - start, road.Start - start);
            float sideB = Cross(end - start, road.End - start);
            float sideC = Cross(road.End - road.Start, start - road.Start);
            float sideD = Cross(road.End - road.Start, end - road.Start);
            // A branch endpoint is allowed to meet its parent.
            if (road.DistanceTo(start) < 0.001f)
                return false;
            return sideA * sideB < 0f && sideC * sideD < 0f;
        }

        private static float Cross(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;

        internal static void PlaceBuildings(List<RoadSegment> roads, List<Building> buildings,
            GenerationSettings settings, System.Random random)
        {
            for (int index = 0; index < roads.Count; index++)
            {
                RoadSegment road = roads[index];
                Vector2 direction = road.Direction;
                Vector2 normal = new(-direction.y, direction.x);
                for (float offset = 4.8f; offset < road.Length - 2f; offset += settings.BuildingSpacing)
                {
                    for (int side = -1; side <= 1; side += 2)
                    {
                        float width = 3f + Next(random) * 1.8f;
                        float depth = 3.7f + Next(random) * 2.1f;
                        Vector2 centre = road.Start + direction * offset
                            + normal * (side * (road.Width / 2f + depth / 2f + 0.85f));
                        var block = new Building(centre, direction, width, depth, settings.BuildingHeight);
                        if (!RoadLayout.Inside(block.Corner(-1, -1), 0.3f) ||
                            !RoadLayout.Inside(block.Corner(1, -1), 0.3f) ||
                            !RoadLayout.Inside(block.Corner(1, 1), 0.3f) ||
                            !RoadLayout.Inside(block.Corner(-1, 1), 0.3f))
                            continue;

                        bool nearOtherRoad = false;
                        for (int other = 0; other < roads.Count; other++)
                        {
                            if (other != index && roads[other].DistanceTo(centre) < block.Radius + roads[other].Width / 2f)
                            {
                                nearOtherRoad = true;
                                break;
                            }
                        }
                        if (!nearOtherRoad && !buildings.Exists(existing =>
                            Vector2.Distance(existing.Centre, centre) < (existing.Radius + block.Radius) * 0.87f))
                            buildings.Add(block);
                    }
                }
            }
        }

        private static float Next(System.Random random) => (float)random.NextDouble();
    }
}
