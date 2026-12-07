using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace NeighbourhoodStudio
{
    [RequireComponent(typeof(UIDocument))]
    public sealed class RoadMapPreview : MonoBehaviour
    {
        private const string StraightRoad = "Straight road";
        private const string BentRoads = "Bent roads";

        private DropdownField fixturePicker;
        private Toggle graphToggle;
        private RoadMapView map;

        private void OnEnable()
        {
            VisualElement root = GetComponent<UIDocument>().rootVisualElement;
            fixturePicker = root.Q<DropdownField>("fixture");
            graphToggle = root.Q<Toggle>("show-graph");
            map = new RoadMapView(new Rect(0f, 0f, RoadLayout.Width, RoadLayout.Depth))
            {
                name = "road-map"
            };
            map.style.flexGrow = 1f;
            root.Q("map-host").Add(map);

            fixturePicker.choices = new List<string> { StraightRoad, BentRoads };
            fixturePicker.SetValueWithoutNotify(StraightRoad);
            fixturePicker.RegisterValueChangedCallback(OnFixtureChanged);
            graphToggle.RegisterValueChangedCallback(OnOverlayChanged);

            map.SetGraph(RoadGraphFixtures.CreateStraightRoad());
            map.SetGraphOverlayVisible(graphToggle.value);
        }

        private void OnDisable()
        {
            fixturePicker?.UnregisterValueChangedCallback(OnFixtureChanged);
            graphToggle?.UnregisterValueChangedCallback(OnOverlayChanged);
            map?.RemoveFromHierarchy();
        }

        private void OnFixtureChanged(ChangeEvent<string> change)
        {
            RoadGraph graph = change.newValue == BentRoads
                ? RoadGraph.FromLayout(RoadLayout.FromSketchExample())
                : RoadGraphFixtures.CreateStraightRoad();
            map.SetGraph(graph);
        }

        private void OnOverlayChanged(ChangeEvent<bool> change)
        {
            map.SetGraphOverlayVisible(change.newValue);
        }
    }
}
