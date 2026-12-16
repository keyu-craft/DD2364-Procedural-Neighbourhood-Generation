using System.Collections.Generic;
using UnityEngine;

namespace NeighbourhoodStudio
{

    internal static class LSystem
    {
        const float MinBlockSize = 10f;      
        const float MaxBlockSize = 35f;      
        const float SnapRadius = 4f;          
        const float CollectorWidth = 3f;
        const float SideStreetWidth = 1.5f;
        const float backwardsChance = 0.3f;
        const float StepLength = 10f;         // how far a road grows per turn, the same at every density
        const float StepVariation = 0.2f;     // each step is up to 20% shorter or longer
        const int MaxTurn = 20;               // degrees a road may turn after each step



        private struct Road
        {
            public int Node;                  
            public Vector2 Direction;        
            public float Grown;            
            public bool IsCollector;
            public Vector2 SideDirection;
            public float SinceSideStreet;     // collectors only: distance grown since the last side street
        }

        public static RoadGraph Generate(RoadLayout layout, int seed, float density = 0.2f, float maxRoadLength = 40f,
            float siteWidth = -1f, float siteDepth = -1f)
        {
            if (siteWidth <= 0f) siteWidth = RoadLayout.Width;
            if (siteDepth <= 0f) siteDepth = RoadLayout.Depth;
            float blockSize = Mathf.Lerp(MaxBlockSize, MinBlockSize, density);
            var site = new Vector2(siteWidth, siteDepth);

            // Values from the LSystemTuning component, if one is in the scene; otherwise the defaults above.
            LSystemTuning tuning = LSystemTuning.Active;
            int maxTurn = tuning != null ? tuning.curviness : MaxTurn;
            float stepVariation = tuning != null ? tuning.irregularity : StepVariation;
            float backwardChance = tuning != null ? tuning.extraSideStreets : backwardsChance;
            if (tuning != null)
                maxRoadLength = tuning.reach;

            RoadGraph graph = new RoadGraph();

            AddMainRoad(graph, layout.Main);

            for (int i = 0; i < layout.AdditionalMain.Count; i++)
            {
                AddMainRoad(graph, layout.AdditionalMain[i]);

            }






            Queue<Road> collectors = PlaceCollectors(graph, blockSize, new System.Random(seed));

            var random = new System.Random(seed);

            var sideStreets = new Queue<Road>();


       
            while (collectors.Count > 0 || sideStreets.Count > 0)
            {
                Road road = collectors.Count > 0 ? collectors.Dequeue() : sideStreets.Dequeue();



                float thisStep = StepLength * (1f + stepVariation * (2f * (float)random.NextDouble() - 1f));

                float length = Mathf.Min(thisStep, maxRoadLength - road.Grown);

                bool canContinue = Build(graph, ref road, length, site);

                if (!canContinue || length < thisStep) continue;

                float turn = random.Next(-maxTurn, maxTurn);
                road.Direction = Quaternion.Euler(0f, 0f, turn) * road.Direction;
                road.SideDirection = Quaternion.Euler(0f, 0f, turn) * road.SideDirection;


                if (!road.IsCollector)
                {
                    sideStreets.Enqueue(road);
                    continue;
                }

                // Side streets come once per block of distance, not once per step.
                road.SinceSideStreet += length;
                bool spawnSideStreets = road.SinceSideStreet >= blockSize;
                if (spawnSideStreets)
                    road.SinceSideStreet -= blockSize;   // keep the leftover so the average spacing stays right

                collectors.Enqueue(road);

                if (!spawnSideStreets) continue;

                sideStreets.Enqueue(new Road { Node = road.Node, Direction = road.SideDirection });


                float backwards = (float)random.NextDouble();

                if ( backwards < backwardChance)
                {
                    sideStreets.Enqueue(new Road { Node = road.Node, Direction = -road.SideDirection });
                }
            }

            return graph;
        }

        private static Queue<Road> PlaceCollectors(RoadGraph graph, float blockSize, System.Random random)
        {
            var collectors = new Queue<Road>();
            int mainEdges = graph.Edges.Count;
            float walked = 0f;
            float next = blockSize / 2f;
            int previousEnd = -1;

            for (int i = 0; i < mainEdges; i++)
            {
                int startNode = graph.Edges[i].Start;
                int endNode = graph.Edges[i].End;

                Vector2 start = graph.Nodes[startNode];
                Vector2 end = graph.Nodes[endNode];
                Vector2 forward = (end - start).normalized;
                Vector2 left = new Vector2(-forward.y, forward.x);
                float length = Vector2.Distance(start, end);
                int edge = i;

                if (startNode != previousEnd)
                {
                    walked = 0f;
                    next = blockSize / 2f;
                }

                while (next <= walked + length)
                {
                    Vector2 point = start + forward * (next - walked);
                    int node = NearestNode(graph, point);
                    if (node < 0)
                    {
                        node = graph.SplitEdgeAt(edge, point);
                        edge = graph.Edges.Count - 1;
                    }

                    collectors.Enqueue(new Road { Node = node, Direction = left, SideDirection = forward, IsCollector = true });
                    collectors.Enqueue(new Road { Node = node, Direction = -left, SideDirection = forward, IsCollector = true });

                    next += blockSize * (0.7f + 0.3f * (float)random.NextDouble());
                }

                walked += length;
                previousEnd = endNode;
            }
            return collectors;
        }

        private static bool Build(RoadGraph graph, ref Road road, float length, Vector2 site)
        {
            Vector2 start = graph.Nodes[road.Node];
            bool canContinue = true;

            if (TooSharp(graph, road.Node, road.Direction))
                return false;

            // Rule 1: stop at the site edge.
            float toEdge = DistanceToSiteEdge(start, road.Direction, site);
            if (length + SnapRadius > toEdge)
            {
                length = toEdge;
                canContinue = false;
            }
            Vector2 end = start + road.Direction * length;

            // Rule 2: stop at the first road in the way (also looks SnapRadius further ahead).
            Vector2 lookAhead = start + road.Direction * Mathf.Min(length + SnapRadius, toEdge);
            int hitEdge = FirstCrossing(graph, start, lookAhead, road.Node, -1, out Vector2 hitPoint);
            if (hitEdge >= 0)
            {
                end = hitPoint;
                canContinue = false;
            }

            // Rule 3: if there is a node close to the end, join that one instead of making a new one.
            int endNode = NearestNode(graph, end);
            if (endNode >= 0)
            {
                canContinue = false;
                if (endNode == road.Node || AreConnected(graph, road.Node, endNode) ||
                    FirstCrossing(graph, start, graph.Nodes[endNode], road.Node, endNode, out _) >= 0)
                    return false;              // too short, already there, or another road is in between
            }
            else
            {
                endNode = hitEdge >= 0 ? graph.SplitEdgeAt(hitEdge, end) : graph.GetOrAddNode(end);
            }

            // Rule 4: no sharp angles at either end (joining a nearby node can change the angle a little).
            Vector2 line = graph.Nodes[endNode] - start;
            if (TooSharp(graph, road.Node, line) || TooSharp(graph, endNode, -line))
                return false;

            graph.Edges.Add((road.Node, endNode, road.IsCollector ? CollectorWidth : SideStreetWidth, RoadKind.Generated));
            road.Node = endNode;
            road.Grown += length;
            return canContinue;
        }

        private static float DistanceToSiteEdge(Vector2 start, Vector2 direction, Vector2 site)
        {
            float distance = float.PositiveInfinity;
            if (direction.x > 0f) distance = Mathf.Min(distance, (site.x - start.x) / direction.x);
            if (direction.x < 0f) distance = Mathf.Min(distance, -start.x / direction.x);
            if (direction.y > 0f) distance = Mathf.Min(distance, (site.y - start.y) / direction.y);
            if (direction.y < 0f) distance = Mathf.Min(distance, -start.y / direction.y);
            return Mathf.Max(0f, distance);
        }

        private static int NearestNode(RoadGraph graph, Vector2 point)
        {
            int nearest = -1;
            float nearestDistance = SnapRadius;
            for (int i = 0; i < graph.Nodes.Count; i++)
            {
                float distance = Vector2.Distance(graph.Nodes[i], point);
                if (distance < nearestDistance)
                {
                    nearest = i;
                    nearestDistance = distance;
                }
            }
            return nearest;
        }



        private static void AddMainRoad(RoadGraph roadGraph, List<Vector2> sketchedRoad)
        {
            for (int i = 0; i < sketchedRoad.Count - 1; i++)
            {

                int currentNode = roadGraph.GetOrAddNode(sketchedRoad[i]); 
                int nextNode = roadGraph.GetOrAddNode(sketchedRoad[i + 1]);

                while (true)
                {
                    int crossedEdge = FirstCrossing(roadGraph, roadGraph.Nodes[currentNode], sketchedRoad[i + 1], currentNode , nextNode, out Vector2 crossedPoint);


                    if (crossedEdge == -1){ break; } 

                    int newNode = roadGraph.SplitEdgeAt(crossedEdge, crossedPoint);

                    if (nextNode == newNode){ break; }


                    if (currentNode != newNode)
                    {
                        roadGraph.Edges.Add((currentNode, newNode, DemoGenerator.MainWidth, RoadKind.Main));

                    }


                    currentNode = newNode;

                }     

                if (currentNode != nextNode)
                {
                    roadGraph.Edges.Add((currentNode, nextNode, DemoGenerator.MainWidth, RoadKind.Main));

                }

                
            }
        }





        private static bool TooSharp(RoadGraph graph, int node, Vector2 Direction)
        {

            foreach (var edge in graph.Edges)
            {
                if (edge.Start != node && edge.End != node)
                    continue;


                int other;
                if (edge.Start == node)
                    other = edge.End; 
                else
                    other = edge.Start;
                Vector2 otherDirection = graph.Nodes[other] - graph.Nodes[node];

                
                if (Vector2.Angle(Direction, otherDirection) < 30){
                    return true;
                }
               

            }
            return false;
        }


        private static bool AreConnected(RoadGraph graph, int a, int b) =>
            graph.Edges.Exists(edge => (edge.Start == a && edge.End == b) || (edge.Start == b && edge.End == a));

            



        private static int FirstCrossing(RoadGraph graph, Vector2 start, Vector2 end, int startNode, int endNode, out Vector2 hitPoint)
        {
            int hitEdge = -1;
            float closest = 1f;
            Vector2 line = end - start;

            for (int i = 0; i < graph.Edges.Count; i++)
            {
                var edge = graph.Edges[i];
                if (edge.Start == startNode || edge.End == startNode || edge.Start == endNode || edge.End == endNode)
                    continue;

                Vector2 roadStart = graph.Nodes[edge.Start];
                Vector2 road = graph.Nodes[edge.End] - roadStart;
                float cross = Cross(line, road);
                if (Mathf.Abs(cross) < 0.0001f)
                    continue;

                float alongLine = Cross(roadStart - start, road) / cross;
                float alongRoad = Cross(roadStart - start, line) / cross;
                if (alongLine >= 0f && alongLine <= closest && alongRoad >= -0.001f && alongRoad <= 1.001f)
                {
                    closest = alongLine;
                    hitEdge = i;
                }
            }

            hitPoint = start + line * closest;
            return hitEdge;
        }

        private static float Cross(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;
    }
}
