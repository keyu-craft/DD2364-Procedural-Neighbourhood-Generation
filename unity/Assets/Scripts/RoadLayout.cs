using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace NeighbourhoodStudio
{
    internal sealed class RoadLayout
    {
        public static float Width = 300f;
        public static float Depth = 200f;
        public const float MinimumLength = 3f;
        public const string PresetBranches = "50, 45, 90\n125, 45, -90\n200, 45, -90";
        public const string ExamplePolyline = "50, 52\n250, 52\n50, 148\n250, 148";

        public readonly List<Vector2> Main = new();
        public readonly List<List<Vector2>> AdditionalMain = new();   // temporary: main roads 2 and 3
        public readonly List<List<Vector2>> Branches = new();

        public static RoadLayout FromSketchExample()
        {
            var layout = new RoadLayout();
            layout.Main.AddRange(new Vector2[] { new(25, 112), new(105, 98), new(190, 102), new(275, 84) });
            layout.Branches.Add(new List<Vector2> { new(105, 98), new(98, 62), new(110, 38) });
            layout.Branches.Add(new List<Vector2> { new(190, 102), new(205, 138), new(198, 166) });
            return layout;
        }

        public static RoadLayout FromParameters(Vector2 centre, float length, float angle,
            string polyline, string branches)
        {
            var layout = new RoadLayout();
            if (polyline == null)
            {
                if (!float.IsFinite(length) || length < MinimumLength ||
                    !float.IsFinite(angle) || Mathf.Abs(angle) > 180f)
                    throw new FormatException("Enter a road length of at least 3 m and an angle from −180° to 180°.");

                var radius = Direction(angle) * (length / 2f);
                layout.Main.Add(centre - radius);
                layout.Main.Add(centre + radius);
            }
            else
            {
                foreach (float[] row in NumberRows(polyline, 2, "Main road point"))
                    layout.Main.Add(new Vector2(row[0], row[1]));
            }

            if (layout.Main.Count < 2 || Length(layout.Main) < MinimumLength)
                throw new FormatException("The main road needs two or more points and a length of at least 3 m.");
            for (int i = 0; i < layout.Main.Count; i++)
            {
                if (!Inside(layout.Main[i]))
                    throw new FormatException("The main road must fit inside the site.");
                if (i > 0 && Vector2.Distance(layout.Main[i - 1], layout.Main[i]) < 0.001f)
                    throw new FormatException("Consecutive main road points must be distinct.");
            }

            float mainLength = Length(layout.Main);
            foreach (float[] row in NumberRows(branches, 3, "Additional main road"))
            {
                if (layout.AdditionalMain.Count >= 2)
                    throw new FormatException("Enter up to 2 additional main roads (max 3 total).");

                int number = layout.AdditionalMain.Count + 2;
                float distance = row[0];
                float branchLength = row[1];
                float angleDegrees = row[2];
                if (distance < 0f || distance > mainLength || branchLength < MinimumLength ||
                    Mathf.Abs(angleDegrees) > 180f || Mathf.Abs(Mathf.Sin(angleDegrees * Mathf.Deg2Rad)) < 0.0001f)
                    throw new FormatException($"Main road {number} needs a start on road 1, length >= 3 m and non-parallel angle.");

                var (start, tangent) = PointAlong(layout.Main, distance);
                float heading = Mathf.Atan2(tangent.y, tangent.x) * Mathf.Rad2Deg + angleDegrees;
                Vector2 end = start + Direction(heading) * branchLength;
                if (!Inside(end))
                    throw new FormatException($"Main road {number} must fit inside the site.");
                layout.AdditionalMain.Add(new List<Vector2> { start, end });
            }
            return layout;
        }

        private static IEnumerable<float[]> NumberRows(string text, int columns, string label)
        {
            int rowNumber = 0;
            foreach (string line in text.Split('\n'))
            {
                if (string.IsNullOrWhiteSpace(line))
                    continue;

                rowNumber++;
                string[] cells = line.Split(',');
                var values = new float[columns];
                if (cells.Length != columns)
                    throw new FormatException($"{label} {rowNumber} needs {columns} comma-separated values.");
                for (int i = 0; i < columns; i++)
                {
                    if (!float.TryParse(cells[i], NumberStyles.Float, CultureInfo.InvariantCulture, out values[i]) ||
                        !float.IsFinite(values[i]))
                        throw new FormatException($"{label} {rowNumber} contains an invalid number.");
                }
                yield return values;
            }
        }

        public static float Length(IReadOnlyList<Vector2> path)
        {
            float length = 0f;
            for (int i = 1; i < path.Count; i++)
                length += Vector2.Distance(path[i - 1], path[i]);
            return length;
        }

        private static (Vector2, Vector2) PointAlong(IReadOnlyList<Vector2> path, float distance)
        {
            for (int i = 1; i < path.Count; i++)
            {
                Vector2 delta = path[i] - path[i - 1];
                float length = delta.magnitude;
                if (distance <= length || i == path.Count - 1)
                    return (path[i - 1] + delta * Mathf.Clamp01(distance / length), delta / length);
                distance -= length;
            }
            throw new ArgumentException("A road needs at least two points.", nameof(path));
        }

        public static Vector2 Closest(Vector2 point, IReadOnlyList<Vector2> path)
        {
            Vector2 nearest = path[0];
            for (int i = 1; i < path.Count; i++)
            {
                Vector2 candidate = Project(point, path[i - 1], path[i]);
                if ((candidate - point).sqrMagnitude < (nearest - point).sqrMagnitude)
                    nearest = candidate;
            }
            return nearest;
        }

        public static Vector2 Project(Vector2 point, Vector2 start, Vector2 end)
        {
            Vector2 delta = end - start;
            return delta.sqrMagnitude > 0f
                ? start + delta * Mathf.Clamp01(Vector2.Dot(point - start, delta) / delta.sqrMagnitude)
                : start;
        }

        public static Vector2 Direction(float degrees)
        {
            float radians = degrees * Mathf.Deg2Rad;
            return new Vector2(Mathf.Cos(radians), Mathf.Sin(radians));
        }

        public static bool Inside(Vector2 point, float margin = 0f) =>
            point.x >= margin && point.x <= Width - margin &&
            point.y >= margin && point.y <= Depth - margin;
    }
}
