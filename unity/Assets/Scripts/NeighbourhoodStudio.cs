using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace NeighbourhoodStudio
{
    [RequireComponent(typeof(UIDocument))]
    public sealed class NeighbourhoodStudio : MonoBehaviour
    {
        [SerializeField] private Material siteMaterial = null;
        [SerializeField] private Mesh siteBoxMesh = null;
        [SerializeField] private bool useGraphPreview = true;

        private VisualElement root;
        private VisualElement map;
        private SitePlan sitePlan;
        private SiteVolume siteVolume;
        private RoadLayout sketch = new();
        private RoadLayout parameters;
        private GeneratedLayout sketchResult;
        private GeneratedLayout parameterResult;
        private bool useSketch = true;
        private bool showPlan = true;
        private bool isExpanded;
        private Button expandButton;
        private RoadLayout ActiveRoads => useSketch ? sketch : parameters;
        private GeneratedLayout ActiveResult => useSketch ? sketchResult : parameterResult;

        private DropdownField shape;
        private FloatField x;
        private FloatField z;
        private FloatField length;
        private FloatField angle;
        private TextField points;
        private TextField firstLevel;
        private SliderInt siteWidth;
        private SliderInt siteDepth;
        private SliderInt density;
        private SliderInt spacing;
        private SliderInt height;
        private IntegerField seed;

        private void Start()
        {
            var document = GetComponent<UIDocument>();
            if (document.panelSettings == null || document.visualTreeAsset == null)
            {
                Debug.LogError("Studio UI is missing its panel or layout. In Edit Mode, select Neighbourhood Studio → Open Prototype to restore the scene bindings.", this);
                return;
            }
            root = document.rootVisualElement;
            map = View<VisualElement>("map");
            sitePlan = new SitePlan(map);
            siteVolume = new SiteVolume(transform, map, siteMaterial, siteBoxMesh);
            sitePlan.StrokeCompleted += AddRoad;
            sitePlan.Feedback += SetStatus;

            shape = View<DropdownField>("shape");
            shape.choices = new List<string> { "Straight", "Polyline" };
            x = View<FloatField>("centre-x");
            z = View<FloatField>("centre-z");
            length = View<FloatField>("length");
            angle = View<FloatField>("angle");
            points = View<TextField>("points");
            firstLevel = View<TextField>("branches");
            siteWidth = View<SliderInt>("site-width");
            siteDepth = View<SliderInt>("site-depth");
            RoadLayout.Width = siteWidth.value;
            RoadLayout.Depth = siteDepth.value;
            density = View<SliderInt>("density");
            spacing = View<SliderInt>("spacing");
            height = View<SliderInt>("height");
            seed = View<IntegerField>("seed");

            shape.RegisterValueChangedCallback(_ => ReadParameters());
            x.RegisterValueChangedCallback(_ => ReadParameters());
            z.RegisterValueChangedCallback(_ => ReadParameters());
            length.RegisterValueChangedCallback(_ => ReadParameters());
            angle.RegisterValueChangedCallback(_ => ReadParameters());
            points.RegisterValueChangedCallback(_ => ReadParameters());
            firstLevel.RegisterValueChangedCallback(_ => ReadParameters());
            siteWidth.RegisterValueChangedCallback(_ => UpdateSiteSize());
            siteDepth.RegisterValueChangedCallback(_ => UpdateSiteSize());
            density.RegisterValueChangedCallback(_ => RefreshSettings());
            spacing.RegisterValueChangedCallback(_ => RefreshSettings());
            height.RegisterValueChangedCallback(_ => RefreshSettings());
            seed.RegisterValueChangedCallback(evt =>
            {
                if (evt.previousValue < 0 && evt.newValue >= 0)
                    SetStatus("");
                RefreshSettings();
            });

            Button("sketch-mode").clicked += () => SelectMode(true);
            Button("parameter-mode").clicked += () => SelectMode(false);
            Button("plan").clicked += () => SelectView(true);
            Button("volume").clicked += () => SelectView(false);
            Button("generate").clicked += Generate;
            Button("undo").clicked += Undo;
            Button("clear").clicked += Clear;
            Button("example").clicked += LoadExample;
            Button("restore").clicked += RestorePreset;
            expandButton = Button("expand");
            expandButton.generateVisualContent += PaintExpandIcon;
            expandButton.clicked += ToggleExpand;
            root.RegisterCallback<GeometryChangedEvent>(evt =>
                View<VisualElement>("studio").EnableInClassList("narrow", evt.newRect.width < 900f));
            map.RegisterCallback<GeometryChangedEvent>(_ => siteVolume.Resize());
            RestorePreset();
        }

        private T View<T>(string name) where T : VisualElement => root.Q<T>(name);
        private Button Button(string name) => View<Button>(name);
        private void SetStatus(string message) => View<Label>("status").text = message;

        private void RestorePreset()
        {
            shape.SetValueWithoutNotify("Straight");
            x.SetValueWithoutNotify(RoadLayout.Width / 2f);
            z.SetValueWithoutNotify(RoadLayout.Depth / 2f);
            float mainLen = Mathf.Round(RoadLayout.Width * 0.8f);
            float sideLen = Mathf.Round(Mathf.Min(RoadLayout.Width, RoadLayout.Depth) * 0.32f);
            string presetExtras = $"{Mathf.Round(mainLen * 0.3f):0}, {sideLen:0}, 90\n{Mathf.Round(mainLen * 0.7f):0}, {sideLen:0}, -90";
            length.SetValueWithoutNotify(mainLen);
            angle.SetValueWithoutNotify(0f);
            points.SetValueWithoutNotify(RoadLayout.ExamplePolyline);
            firstLevel.SetValueWithoutNotify(presetExtras);
            ReadParameters();
        }

        private void ReadParameters()
        {
            bool polyline = shape.value == "Polyline";
            string parameterError;
            try
            {
                parameters = RoadLayout.FromParameters(new Vector2(x.value, z.value), length.value,
                    angle.value, polyline ? points.value : null, firstLevel.value);
                parameterError = "";
            }
            catch (FormatException error)
            {
                parameters = new RoadLayout();
                parameterError = error.Message;
            }
            parameterResult = null;
            View<VisualElement>("straight-fields").style.display = polyline ? DisplayStyle.None : DisplayStyle.Flex;
            View<VisualElement>("polyline-fields").style.display = polyline ? DisplayStyle.Flex : DisplayStyle.None;
            View<Label>("road-error").text = parameterError;
            View<Label>("road-error").style.display = string.IsNullOrEmpty(parameterError) ? DisplayStyle.None : DisplayStyle.Flex;
            SetStatus("");
            Refresh();
        }

        private void SelectMode(bool sketchMode)
        {
            useSketch = sketchMode;
            SetStatus("");
            Refresh();
        }

        private void SelectView(bool plan)
        {
            showPlan = plan;
            Refresh();
        }

        private void AddRoad(List<Vector2> pointsOnRoad)
        {
            // Temporary: strokes 2 and 3 are main roads too, not branches.
            if (sketch.Main.Count == 0)
                sketch.Main.AddRange(pointsOnRoad);
            else if (sketch.AdditionalMain.Count < 2)
                sketch.AdditionalMain.Add(pointsOnRoad);
            else
            {
                SetStatus("You can draw up to 3 main roads.");
                return;
            }
            sketchResult = null;
            SetStatus("Main road saved.");
            Refresh();
        }

        private void Undo()
        {
            if (sketch.AdditionalMain.Count > 0)   // temporary
                sketch.AdditionalMain.RemoveAt(sketch.AdditionalMain.Count - 1);
            else if (sketch.Branches.Count > 0)
                sketch.Branches.RemoveAt(sketch.Branches.Count - 1);
            else
                sketch.Main.Clear();
            sketchResult = null;
            SetStatus("");
            Refresh();
        }

        private void Clear()
        {
            if (useSketch)
            {
                sketch = new RoadLayout();
                sketchResult = null;
            }
            else
            {
                parameterResult = null;
            }
            SetStatus("");
            Refresh();
        }

        private void LoadExample()
        {
            sketch = RoadLayout.FromSketchExample();
            RescalePoints(sketch.Main, 300f, 200f, RoadLayout.Width, RoadLayout.Depth);
            foreach (var branch in sketch.Branches)
                RescalePoints(branch, 300f, 200f, RoadLayout.Width, RoadLayout.Depth);
            sketchResult = null;
            Generate();
            if (seed.value < 0)
                Refresh();
        }

        private void Generate()
        {
            if (ActiveRoads.Main.Count < 2 || seed.value < 0)
                return;

            var settings = new GenerationSettings(density.value / 100f, spacing.value, height.value, seed.value);
            var stopwatch = System.Diagnostics.Stopwatch.StartNew();
            GeneratedLayout result = useGraphPreview
                ? GraphPreviewGenerator.Generate(ActiveRoads, settings)
                : DemoGenerator.Generate(ActiveRoads, settings);
            stopwatch.Stop();

            if (useSketch)
                sketchResult = result;
            else
                parameterResult = result;
            SetStatus($"Layout generated in {stopwatch.Elapsed.TotalMilliseconds:0.0} ms (seed {settings.Seed}).");
            Refresh();
        }

        private void UpdateSiteSize()
        {
            float oldW = RoadLayout.Width;
            float oldD = RoadLayout.Depth;
            RoadLayout.Width = siteWidth.value;
            RoadLayout.Depth = siteDepth.value;
            RescalePoints(sketch.Main, oldW, oldD, RoadLayout.Width, RoadLayout.Depth);
            foreach (var main in sketch.AdditionalMain)
                RescalePoints(main, oldW, oldD, RoadLayout.Width, RoadLayout.Depth);
            foreach (var branch in sketch.Branches)
                RescalePoints(branch, oldW, oldD, RoadLayout.Width, RoadLayout.Depth);
            sketchResult = null;
            parameterResult = null;
            RestorePreset();
        }

        private static void RescalePoints(List<Vector2> pts, float oldW, float oldD, float newW, float newD)
        {
            if (oldW <= 0f || oldD <= 0f)
                return;
            for (int i = 0; i < pts.Count; i++)
                pts[i] = new Vector2(pts[i].x * (newW / oldW), pts[i].y * (newD / oldD));
        }

        private void RefreshSettings()
        {
            View<Label>("site-width-label").text = "X (m)";
            View<Label>("site-depth-label").text = "Y (m)";
            View<Label>("density-label").text = $"Second-level density    {density.value}%";
            View<Label>("spacing-label").text = $"Building spacing    {spacing.value} m";
            View<Label>("height-label").text = $"Building height    {height.value} m";
            Button("generate").SetEnabled(ActiveRoads.Main.Count >= 2 && seed.value >= 0);
            if (seed.value < 0)
                SetStatus("Enter a non-negative integer seed.");
        }

        private void Refresh()
        {
            View<VisualElement>("road-fields").style.display = useSketch ? DisplayStyle.None : DisplayStyle.Flex;
            Button("sketch-mode").EnableInClassList("selected", useSketch);
            Button("parameter-mode").EnableInClassList("selected", !useSketch);
            Button("plan").EnableInClassList("selected", showPlan);
            Button("volume").EnableInClassList("selected", !showPlan);
            Button("example").style.display = useSketch && sketch.Main.Count == 0 ? DisplayStyle.Flex : DisplayStyle.None;
            Button("undo").style.display = useSketch ? DisplayStyle.Flex : DisplayStyle.None;
            Button("undo").SetEnabled(sketch.Main.Count >= 2);
            Button("clear").text = useSketch ? "Clear sketch" : "Clear result";
            Button("clear").SetEnabled(useSketch ? sketch.Main.Count > 0 : parameterResult != null);

            string siteSize = $"{RoadLayout.Width:0} × {RoadLayout.Depth:0} m";
            View<Label>("instructions").text = !showPlan
                ? $"{siteSize} · Drag to orbit, scroll to zoom, right-drag to pan, double-click to reset."
                : (useSketch
                    ? $"{siteSize} · Drag 1 to 3 main roads · Scroll to zoom, right-drag to pan."
                    : $"{siteSize} · Edit the starting roads in Road geometry.");
            View<Label>("counts").text = $"{ActiveResult?.Secondary.Count ?? 0} generated streets · " +
                $"{ActiveResult?.Buildings.Count ?? 0} buildings";
            RefreshSettings();
            sitePlan.Show(ActiveRoads, ActiveResult, showPlan, useSketch && showPlan);
            siteVolume.Show(!showPlan, ActiveRoads, ActiveResult);
        }

        private void ToggleExpand()
        {
            isExpanded = !isExpanded;
            View<VisualElement>("studio").EnableInClassList("expanded", isExpanded);
            expandButton?.MarkDirtyRepaint();
            siteVolume.Resize();
            map.MarkDirtyRepaint();
        }

        private void PaintExpandIcon(MeshGenerationContext ctx)
        {
            Rect r = expandButton.contentRect;
            if (r.width < 4f || r.height < 4f)
                return;
            float s = Mathf.Min(r.width, r.height) * 0.52f;
            float x0 = r.center.x - s * 0.5f;
            float y0 = r.center.y - s * 0.5f;
            float x1 = r.center.x + s * 0.5f;
            float y1 = r.center.y + s * 0.5f;
            float head = s * 0.42f;

            Painter2D pen = ctx.painter2D;
            pen.strokeColor = new Color32(36, 49, 79, 255);
            pen.lineWidth = 1.6f;
            pen.lineCap = LineCap.Round;
            pen.lineJoin = LineJoin.Round;

            if (!isExpanded)
            {
                pen.BeginPath();
                pen.MoveTo(new Vector2(x1 - head, y0));
                pen.LineTo(new Vector2(x1, y0));
                pen.LineTo(new Vector2(x1, y0 + head));
                pen.MoveTo(new Vector2(x1, y0));
                pen.LineTo(new Vector2(r.center.x + 1.5f, r.center.y - 1.5f));

                pen.MoveTo(new Vector2(x0 + head, y1));
                pen.LineTo(new Vector2(x0, y1));
                pen.LineTo(new Vector2(x0, y1 - head));
                pen.MoveTo(new Vector2(x0, y1));
                pen.LineTo(new Vector2(r.center.x - 1.5f, r.center.y + 1.5f));
                pen.Stroke();
            }
            else
            {
                float cx = r.center.x;
                float cy = r.center.y;
                pen.BeginPath();
                pen.MoveTo(new Vector2(x1, y0));
                pen.LineTo(new Vector2(cx + 1.5f, cy - 1.5f));
                pen.MoveTo(new Vector2(cx + 1.5f + head, cy - 1.5f));
                pen.LineTo(new Vector2(cx + 1.5f, cy - 1.5f));
                pen.LineTo(new Vector2(cx + 1.5f, cy - 1.5f - head));

                pen.MoveTo(new Vector2(x0, y1));
                pen.LineTo(new Vector2(cx - 1.5f, cy + 1.5f));
                pen.MoveTo(new Vector2(cx - 1.5f - head, cy + 1.5f));
                pen.LineTo(new Vector2(cx - 1.5f, cy + 1.5f));
                pen.LineTo(new Vector2(cx - 1.5f, cy + 1.5f + head));
                pen.Stroke();
            }
        }

        private void OnDestroy() => siteVolume?.ReleaseTexture();
    }
}
