using UnityEngine;
using System.Collections.Generic;

namespace NeighbourhoodStudio
{
    internal static class RoadGrowth
    {
        public static List<(Vector2 Start, Vector2 ProposedEnd, int AddedEdge)> Run(
    RoadGraph graph, IReadOnlyList<int> sourceEdges, int maxSteps, int seed)
        {
            var steps = new List<(Vector2 Start, Vector2 ProposedEnd, int AddedEdge)>();

            var random = new System.Random(seed);
            var pending = new Queue<(Vector2 Start, Vector2 End, int TipNode)>();

            foreach (int sourceEdge in sourceEdges)
            {
                if (sourceEdge < 0 || sourceEdge >= graph.Edges.Count)
                    continue;

                var source = graph.Edges[sourceEdge];
                Vector2 a = graph.Nodes[source.Start];
                Vector2 b = graph.Nodes[source.End];
                Vector2 tangent = (b - a).normalized;
                Vector2 start = (a + b) * 0.5f;
                Vector2 perpendicular = new Vector2(tangent.y, -tangent.x);

                pending.Enqueue((start, start + perpendicular * 20f, -1));
            }

            while (steps.Count < maxSteps && pending.Count > 0)
            {
                var candidate = pending.Dequeue();

                // Another street may have connected to this tip while it was waiting.
                if (candidate.TipNode >= 0 && graph.Edges.FindAll(
                        edge => edge.Start == candidate.TipNode ||
                                edge.End == candidate.TipNode).Count != 1)
                    continue;

                int sourceEdge = graph.Edges.FindIndex(edge =>
                    (RoadLayout.Project(candidate.Start, graph.Nodes[edge.Start],
                        graph.Nodes[edge.End]) - candidate.Start).sqrMagnitude <= 0.000001f);

                int addedEdge = AddConnectingStreet(
                    graph, sourceEdge, candidate.Start, candidate.End);

                steps.Add((candidate.Start, candidate.End, addedEdge));

                // This fixture allows one continuation from the first street.
                if (addedEdge < 0)
                    continue;

                var accepted = graph.Edges[addedEdge];
                int connections = graph.Edges.FindAll(
                    edge => edge.Start == accepted.End || edge.End == accepted.End).Count;

                if (connections != 1)
                    continue;

                Vector2 tip = graph.Nodes[accepted.End];
                Vector2 incoming = tip - graph.Nodes[accepted.Start];
                float heading = Mathf.Atan2(incoming.y, incoming.x);
                float turn = (15f + 15f * (float)random.NextDouble()) * Mathf.Deg2Rad;
                float angle = heading + turn;
                Vector2 direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));

                pending.Enqueue((tip, tip + direction * 35f, accepted.End));
            }

            return steps;
        }
        public static int AddConnectingStreet(
            RoadGraph graph, int sourceEdgeIndex, Vector2 start, Vector2 proposedEnd)
        {
            if (sourceEdgeIndex < 0 || sourceEdgeIndex >= graph.Edges.Count)
                return -1;

            if (!RoadLayout.Inside(start))
                return -1;

            proposedEnd = LimitToSite(start, proposedEnd);
            Vector2 direction = proposedEnd - start;
            int hitEdgeIndex = -1;
            float firstHit = float.PositiveInfinity;

            for (int i = 0; i < graph.Edges.Count; i++)
            {
                if (i == sourceEdgeIndex)
                    continue;

                var edge = graph.Edges[i];
                Vector2 edgeStart = graph.Nodes[edge.Start];
                Vector2 edgeDirection = graph.Nodes[edge.End] - edgeStart;
                float denominator = Cross(direction, edgeDirection);

                if (Mathf.Abs(denominator) < 0.00001f)
                    continue;

                Vector2 offset = edgeStart - start;
                float alongCandidate = Cross(offset, edgeDirection) / denominator;
                float alongEdge = Cross(offset, direction) / denominator;

                if (alongCandidate > 0.00001f && alongCandidate <= 1f &&
                    alongEdge >= 0f && alongEdge <= 1f &&
                    alongCandidate < firstHit)
                {
                    firstHit = alongCandidate;
                    hitEdgeIndex = i;
                }
            }

            if (direction.sqrMagnitude <= 0.000001f)
                return -1;

            int startNode = graph.SplitEdgeAt(sourceEdgeIndex, start);

            int endNode = hitEdgeIndex >= 0
                ? graph.SplitEdgeAt(hitEdgeIndex, start + direction * firstHit)
                : graph.GetOrAddNode(proposedEnd);

            graph.Edges.Add((startNode, endNode, 2.5f, RoadKind.Generated));
            return graph.Edges.Count - 1;
        }
        private static Vector2 LimitToSite(Vector2 start, Vector2 end)
        {
            Vector2 delta = end - start;
            float t = 1f;

            if (end.x < 0f)
                t = Mathf.Min(t, -start.x / delta.x);
            else if (end.x > RoadLayout.Width)
                t = Mathf.Min(t, (RoadLayout.Width - start.x) / delta.x);

            if (end.y < 0f)
                t = Mathf.Min(t, -start.y / delta.y);
            else if (end.y > RoadLayout.Depth)
                t = Mathf.Min(t, (RoadLayout.Depth - start.y) / delta.y);

            Vector2 clipped = start + delta * t;
            return new Vector2(
                Mathf.Clamp(clipped.x, 0f, RoadLayout.Width),
                Mathf.Clamp(clipped.y, 0f, RoadLayout.Depth));
        }

        private static float Cross(Vector2 a, Vector2 b)
        {
            return a.x * b.y - a.y * b.x;
        }
    }
}