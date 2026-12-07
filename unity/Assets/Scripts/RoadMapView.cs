using UnityEngine;
using UnityEngine.UIElements;

namespace NeighbourhoodStudio
{
    internal sealed class RoadMapView : VisualElement
    {
        private const float Padding = 18f;
        private const float BorderWidth = 0.6f;
        private static readonly Color Ground = new Color32(237, 241, 231, 255);
        private static readonly Color SiteBoundary = new Color32(192, 203, 184, 255);
        private static readonly Color RoadBorder = new Color32(53, 65, 72, 255);
        private static readonly Color Asphalt = new Color32(97, 108, 116, 255);
        private static readonly Color MainCenterline = new Color32(117, 229, 244, 255);
        private static readonly Color BranchCenterline = new Color32(255, 213, 122, 255);
        private static readonly Color GeneratedCenterline = new Color32(242, 154, 227, 255);

        private readonly Rect siteBounds;
        private RoadGraph graph;
        private bool showGraph;

        public RoadMapView(Rect siteBounds)
        {
            this.siteBounds = siteBounds;
            pickingMode = PickingMode.Ignore;
            generateVisualContent += Paint;
        }

        // Treat the supplied graph as read-only. Call SetGraph again after any changes.
        public void SetGraph(RoadGraph graph)
        {
            this.graph = graph;
            MarkDirtyRepaint();
        }

        public void SetGraphOverlayVisible(bool visible)
        {
            showGraph = visible;
            MarkDirtyRepaint();
        }

        private void Paint(MeshGenerationContext context)
        {
            Rect area = contentRect;
            float scale = Mathf.Min((area.width - 2f * Padding) / siteBounds.width,
                (area.height - 2f * Padding) / siteBounds.height);
            if (!float.IsFinite(scale) || scale <= 0f)
                return;

            Vector2 size = siteBounds.size * scale;
            var site = new Rect(area.center - size / 2f, size);
            Vector2 ToPanel(Vector2 point) => site.min + (point - siteBounds.min) * scale;

            Painter2D pen = context.painter2D;
            pen.fillColor = Ground;
            pen.strokeColor = SiteBoundary;
            pen.lineWidth = 1f;
            pen.lineJoin = LineJoin.Miter;
            pen.BeginPath();
            pen.MoveTo(site.min);
            pen.LineTo(new Vector2(site.xMax, site.yMin));
            pen.LineTo(site.max);
            pen.LineTo(new Vector2(site.xMin, site.yMax));
            pen.ClosePath();
            pen.Fill();
            pen.Stroke();

            if (graph == null)
                return;

            pen.lineCap = LineCap.Round;

            // Draw the full network twice so asphalt covers borders inside junctions.
            DrawRoads(RoadBorder, BorderWidth);
            DrawRoads(Asphalt, 0f);

            if (showGraph)
                DrawGraphOverlay();

            void DrawRoads(Color colour, float extraWidth)
            {
                pen.strokeColor = colour;
                foreach (var edge in graph.Edges)
                {
                    pen.lineWidth = (edge.Width + extraWidth) * scale;
                    StrokeSegment(pen, ToPanel(graph.Nodes[edge.Start]), ToPanel(graph.Nodes[edge.End]));
                }
            }

            void DrawGraphOverlay()
            {
                pen.lineWidth = 1.5f;
                foreach (var edge in graph.Edges)
                {
                    pen.strokeColor = edge.Kind switch
                    {
                        RoadKind.Main => MainCenterline,
                        RoadKind.SketchedBranch => BranchCenterline,
                        _ => GeneratedCenterline
                    };
                    StrokeSegment(pen, ToPanel(graph.Nodes[edge.Start]), ToPanel(graph.Nodes[edge.End]));
                }

                pen.fillColor = Color.white;
                pen.strokeColor = RoadBorder;
                pen.lineWidth = 1f;
                foreach (Vector2 node in graph.Nodes)
                {
                    pen.BeginPath();
                    pen.Arc(ToPanel(node), 3f, 0f, 360f);
                    pen.ClosePath();
                    pen.Fill();
                    pen.Stroke();
                }
            }
        }

        private static void StrokeSegment(Painter2D pen, Vector2 start, Vector2 end)
        {
            pen.BeginPath();
            pen.MoveTo(start);
            pen.LineTo(end);
            pen.Stroke();
        }
    }
}
