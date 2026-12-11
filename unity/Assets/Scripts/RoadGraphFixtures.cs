using System.Collections.Generic;
using UnityEngine;

namespace NeighbourhoodStudio
{
    internal static class RoadGraphFixtures
    {
        internal static RoadGraph CreateStraightRoad()
        {
            var layout = new RoadLayout();
            layout.Main.Add(new Vector2(40, 100));
            layout.Main.Add(new Vector2(260, 100));
            layout.Branches.Add(new List<Vector2>
            {
                new Vector2(100, 100), new Vector2(100, 160)
            });
            layout.Branches.Add(new List<Vector2>
            {
                new Vector2(200, 100), new Vector2(200, 160)
            });
            return RoadGraph.FromLayout(layout);
        }
    }
}
