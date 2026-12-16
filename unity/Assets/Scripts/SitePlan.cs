using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace NeighbourhoodStudio
{
    internal sealed class SitePlan
    {
        internal static readonly Color MainColour = new Color32(52, 75, 114, 255);
        internal static readonly Color BranchColour = new Color32(83, 117, 173, 255);
        internal static readonly Color SecondaryColour = new Color32(116, 128, 146, 255);
        internal static readonly Color BuildingColour = new Color32(194, 201, 212, 255);
        internal static readonly Color SiteColour = new Color32(249, 250, 252, 255);

        // Temporary: off while every stroke is a main road.
        // To sketch branches again, set this to true and restore NeighbourhoodStudio.AddRoad.
        private static readonly bool sketchBranches = false;

        private readonly VisualElement map;
        private readonly List<Vector2> stroke = new();
        private int pointer = -1;
        private int panPointer = -1;
        private Vector2 lastPanPos;
        private float planZoom = 1f;
        private Vector2 planPan = Vector2.zero;
        private Vector2 lastPoint;
        private float travelled;
        private Vector2? snapPoint;
        private bool editable;
        private bool showPlan = true;
        private RoadLayout roads = new();
        private GeneratedLayout result;

        public event Action<List<Vector2>> StrokeCompleted;
        public event Action<string> Feedback;

        public SitePlan(VisualElement map)
        {
            this.map = map;
            map.generateVisualContent += Paint;
            map.RegisterCallback<PointerDownEvent>(Begin);
            map.RegisterCallback<PointerMoveEvent>(Move);
            map.RegisterCallback<PointerUpEvent>(End);
            map.RegisterCallback<PointerCancelEvent>(evt => Cancel(evt.pointerId));
            map.RegisterCallback<PointerCaptureOutEvent>(evt => Cancel(evt.pointerId));
            map.RegisterCallback<WheelEvent>(OnWheel);
            map.RegisterCallback<PointerLeaveEvent>(_ =>
            {
                if (pointer == -1)
                {
                    snapPoint = null;
                    map.MarkDirtyRepaint();
                }
            });
        }

        public void Show(RoadLayout layout, GeneratedLayout generated, bool plan, bool interactive)
        {
            if (layout != roads || !interactive)
            {
                Cancel(pointer);
                snapPoint = null;
            }
            if (!plan)
                Cancel(panPointer);
            roads = layout;
            result = generated;
            showPlan = plan;
            editable = interactive;
            map.MarkDirtyRepaint();
        }

        private Rect DrawingRect()
        {
            Rect area = map.contentRect;
            float baseScale = Mathf.Max(0f, Mathf.Min((area.width - 12f) / RoadLayout.Width,
                (area.height - 12f) / RoadLayout.Depth));
            Vector2 size = new Vector2(RoadLayout.Width, RoadLayout.Depth) * (baseScale * planZoom);
            if (planZoom <= 1.001f)
            {
                planPan = Vector2.zero;
            }
            else
            {
                float maxX = Mathf.Max(0f, (size.x - area.width) * 0.5f + 24f);
                float maxY = Mathf.Max(0f, (size.y - area.height) * 0.5f + 24f);
                planPan = new Vector2(Mathf.Clamp(planPan.x, -maxX, maxX), Mathf.Clamp(planPan.y, -maxY, maxY));
            }
            return new Rect(area.center - size / 2f + planPan, size);
        }

        private void OnWheel(WheelEvent evt)
        {
            if (!showPlan || Mathf.Abs(evt.delta.y) < 0.001f)
                return;

            Rect area = map.contentRect;
            float oldZoom = planZoom;
            float factor = evt.delta.y < 0f ? 1.15f : (1f / 1.15f);
            planZoom = Mathf.Clamp(planZoom * factor, 1f, 3.5f);
            if (planZoom <= 1.001f)
            {
                planZoom = 1f;
                planPan = Vector2.zero;
            }
            else
            {
                Vector2 cursor = evt.localMousePosition;
                Vector2 fromCenter = cursor - (area.center + planPan);
                planPan = cursor - area.center - fromCenter * (planZoom / oldZoom);
            }
            map.MarkDirtyRepaint();
            evt.StopPropagation();
        }

        private static Vector2 ToSite(Vector2 local, Rect rect) => new(
            Mathf.Clamp01((local.x - rect.x) / rect.width) * RoadLayout.Width,
            Mathf.Clamp01((local.y - rect.y) / rect.height) * RoadLayout.Depth);

        private static float SnapThreshold => Mathf.Max(8f, RoadLayout.Width * 0.04f);

        public void ZoomBy(float factor)
        {
            planZoom = Mathf.Clamp(planZoom * factor, 1f, 3.5f);
            if (planZoom <= 1.001f)
            {
                planZoom = 1f;
                planPan = Vector2.zero;
            }
            map.MarkDirtyRepaint();
        }

        public void ResetView()
        {
            planZoom = 1f;
            planPan = Vector2.zero;
            map.MarkDirtyRepaint();
        }

        private void Begin(PointerDownEvent evt)
        {
            if (evt.target != map)
                return;
            if (showPlan && pointer == -1 && panPointer == -1 && (evt.button == 1 || evt.button == 2))
            {
                panPointer = evt.pointerId;
                lastPanPos = evt.localPosition;
                map.CapturePointer(panPointer);
                evt.StopPropagation();
                return;
            }
            Rect rect = DrawingRect();
            if (!editable || pointer != -1 || panPointer != -1 || evt.button != 0 || !rect.Contains(evt.localPosition))
                return;

            Vector2 drawnPoint = ToSite(evt.localPosition, rect);
            Vector2 start = drawnPoint;
            if (sketchBranches && roads.Main.Count >= 2)
            {
                start = RoadLayout.Closest(drawnPoint, roads.Main);
                if (Vector2.Distance(start, drawnPoint) > SnapThreshold)
                {
                    Feedback?.Invoke($"Start a first-level branch within {SnapThreshold:0} m of the main road.");
                    return;
                }
            }
            pointer = evt.pointerId;
            map.CapturePointer(pointer);
            lastPoint = drawnPoint;
            travelled = 0f;
            stroke.Add(start);
            snapPoint = null;
            map.MarkDirtyRepaint();
            evt.StopPropagation();
        }

        private void Move(PointerMoveEvent evt)
        {
            if (showPlan && evt.pointerId == panPointer)
            {
                planPan += (Vector2)evt.localPosition - lastPanPos;
                lastPanPos = evt.localPosition;
                map.MarkDirtyRepaint();
                evt.StopPropagation();
                return;
            }
            if (!editable)
                return;
            Rect rect = DrawingRect();
            if (rect.width <= 0f || rect.height <= 0f)
                return;
            if (evt.pointerId == pointer)
            {
                Sample(ToSite(evt.localPosition, rect), 0.6f);
                evt.StopPropagation();
            }
            else if (sketchBranches && pointer == -1 && roads.Main.Count >= 2)
            {
                snapPoint = null;
                if (rect.Contains(evt.localPosition))
                {
                    Vector2 point = ToSite(evt.localPosition, rect);
                    Vector2 closest = RoadLayout.Closest(point, roads.Main);
                    if (Vector2.Distance(point, closest) <= SnapThreshold)
                        snapPoint = closest;
                }
            }
            map.MarkDirtyRepaint();
        }

        private void Sample(Vector2 point, float minimumStep)
        {
            travelled += Vector2.Distance(lastPoint, point);
            lastPoint = point;
            if (travelled > 0f && Vector2.Distance(stroke[stroke.Count - 1], point) >= minimumStep)
                stroke.Add(point);
        }

        private void End(PointerUpEvent evt)
        {
            if (evt.pointerId == panPointer)
            {
                Cancel(evt.pointerId);
                evt.StopPropagation();
                return;
            }
            if (evt.pointerId != pointer)
                return;

            Rect rect = DrawingRect();
            if (rect.width > 0f && rect.height > 0f)
                Sample(ToSite(evt.localPosition, rect), 0.01f);
            var finished = Simplify(stroke, 1.1f);
            float length = travelled;
            Cancel(evt.pointerId);
            if (length < RoadLayout.MinimumLength || RoadLayout.Length(finished) < RoadLayout.MinimumLength)
                Feedback?.Invoke("Drag at least 3 m to save a road.");
            else if (sketchBranches && roads.Main.Count >= 2 && !finished.Exists(point =>
                Vector2.Distance(point, RoadLayout.Closest(point, roads.Main)) >= 2.5f))
                Feedback?.Invoke("Move at least 2.5 m away from the main road to save a branch.");
            else
                StrokeCompleted?.Invoke(finished);
            evt.StopPropagation();
        }

        private void Cancel(int id)
        {
            if (id < 0)
                return;
            if (id == panPointer)
            {
                panPointer = -1;
                if (map.HasPointerCapture(id))
                    map.ReleasePointer(id);
                return;
            }
            if (id != pointer)
                return;
            pointer = -1;
            stroke.Clear();
            if (map.HasPointerCapture(id))
                map.ReleasePointer(id);
            map.MarkDirtyRepaint();
        }

        internal static List<Vector2> Simplify(List<Vector2> points, float tolerance)
        {
            if (points.Count < 3)
                return new List<Vector2>(points);
            var keep = new bool[points.Count];
            keep[0] = keep[points.Count - 1] = true;
            var spans = new Stack<(int start, int end)>();
            spans.Push((0, points.Count - 1));
            while (spans.TryPop(out var span))
            {
                int farthest = -1;
                float distance = tolerance;
                for (int i = span.start + 1; i < span.end; i++)
                {
                    float candidate = Vector2.Distance(points[i],
                        RoadLayout.Project(points[i], points[span.start], points[span.end]));
                    if (candidate > distance)
                    {
                        farthest = i;
                        distance = candidate;
                    }
                }
                if (farthest < 0)
                    continue;
                keep[farthest] = true;
                spans.Push((span.start, farthest));
                spans.Push((farthest, span.end));
            }
            var simplified = new List<Vector2>();
            for (int i = 0; i < points.Count; i++)
            {
                if (keep[i])
                    simplified.Add(points[i]);
            }
            return simplified;
        }

        private void Paint(MeshGenerationContext ctx)
        {
            Rect rect = DrawingRect();
            if (!showPlan || rect.width <= 0f || rect.height <= 0f)
                return;
            float scale = rect.width / RoadLayout.Width;
            Vector2 Pixel(Vector2 site) => rect.position + site * scale;
            Painter2D pen = ctx.painter2D;

            pen.fillColor = SiteColour;
            pen.strokeColor = new Color32(171, 183, 199, 255);
            pen.lineWidth = 1f;
            pen.BeginPath();
            pen.MoveTo(rect.min);
            pen.LineTo(new Vector2(rect.xMax, rect.yMin));
            pen.LineTo(rect.max);
            pen.LineTo(new Vector2(rect.xMin, rect.yMax));
            pen.ClosePath();
            pen.Fill();
            pen.Stroke();

            pen.strokeColor = new Color32(226, 231, 238, 255);
            int gridStep = RoadLayout.Width >= 200f ? 25 : 10;
            for (int x = gridStep; x < (int)RoadLayout.Width; x += gridStep)
                Line(pen, Pixel(new Vector2(x, 0)), Pixel(new Vector2(x, RoadLayout.Depth)));
            for (int z = gridStep; z < (int)RoadLayout.Depth; z += gridStep)
                Line(pen, Pixel(new Vector2(0, z)), Pixel(new Vector2(RoadLayout.Width, z)));

            pen.lineCap = LineCap.Round;
            pen.lineJoin = LineJoin.Round;
            if (result != null)
            {
                pen.strokeColor = SecondaryColour;
                foreach (var road in result.Secondary)
                {
                    pen.lineWidth = Mathf.Max(1f, road.Width * scale);
                    Line(pen, Pixel(road.Start), Pixel(road.End));
                }
                pen.fillColor = BuildingColour;
                pen.strokeColor = new Color32(126, 140, 159, 255);
                pen.lineWidth = 0.75f;
                foreach (var building in result.Buildings)
                {
                    pen.BeginPath();
                    pen.MoveTo(Pixel(building.Corner(-1, -1)));
                    pen.LineTo(Pixel(building.Corner(1, -1)));
                    pen.LineTo(Pixel(building.Corner(1, 1)));
                    pen.LineTo(Pixel(building.Corner(-1, 1)));
                    pen.ClosePath();
                    pen.Fill();
                    pen.Stroke();
                }
            }

            void Path(IReadOnlyList<Vector2> points, Color colour, float width)
            {
                if (points.Count < 2)
                    return;
                pen.strokeColor = colour;
                pen.lineWidth = Mathf.Max(1.5f, width * scale);
                pen.BeginPath();
                pen.MoveTo(Pixel(points[0]));
                for (int i = 1; i < points.Count; i++)
                    pen.LineTo(Pixel(points[i]));
                pen.Stroke();
            }
            foreach (var branch in roads.Branches)
                Path(branch, BranchColour, DemoGenerator.BranchWidth);
            Path(roads.Main, MainColour, DemoGenerator.MainWidth);
            foreach (var main in roads.AdditionalMain)   // temporary
                Path(main, MainColour, DemoGenerator.MainWidth);
            Path(stroke, sketchBranches && roads.Main.Count >= 2 ? BranchColour : MainColour, 2.5f);
            if (snapPoint.HasValue)
            {
                pen.fillColor = BranchColour;
                pen.BeginPath();
                pen.Arc(Pixel(snapPoint.Value), 4f, 0f, 360f);
                pen.ClosePath();
                pen.Fill();
            }
        }

        private static void Line(Painter2D pen, Vector2 start, Vector2 end)
        {
            pen.BeginPath();
            pen.MoveTo(start);
            pen.LineTo(end);
            pen.Stroke();
        }
    }
}
