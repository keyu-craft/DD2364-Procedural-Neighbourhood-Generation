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
        private RoadLayout ActiveRoads => useSketch ? sketch : parameters;
        private GeneratedLayout ActiveResult => useSketch ? sketchResult : parameterResult;

        private DropdownField shape;
        private FloatField x;
        private FloatField z;
        private FloatField length;
        private FloatField angle;
        private TextField points;
        private TextField firstLevel;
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
            length.SetValueWithoutNotify(240f);
            angle.SetValueWithoutNotify(0f);
            points.SetValueWithoutNotify(RoadLayout.ExamplePolyline);
            firstLevel.SetValueWithoutNotify(RoadLayout.PresetBranches);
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

        private void RefreshSettings()
        {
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
                    ? $"{siteSize} · Drag 1 to 3 main roads."
                    : $"{siteSize} · Edit the starting roads in Road geometry.");
            View<Label>("counts").text = $"{ActiveResult?.Secondary.Count ?? 0} second-level branches · " +
                $"{ActiveResult?.Buildings.Count ?? 0} buildings";
            RefreshSettings();
            sitePlan.Show(ActiveRoads, ActiveResult, showPlan, useSketch && showPlan);
            siteVolume.Show(!showPlan, ActiveRoads, ActiveResult);
        }

        private void OnDestroy() => siteVolume?.ReleaseTexture();
    }
}
