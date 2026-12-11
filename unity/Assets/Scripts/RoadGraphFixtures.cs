using System.Collections.Generic;
using UnityEngine;

namespace NeighbourhoodStudio
{
    internal static class RoadGraphFixtures
    {
        internal static RoadGraph CreateStraightRoad()
        {
            var layout = new RoadLayout();
            layout.Main.Add(new Vector2(40, 150));
            layout.Main.Add(new Vector2(260, 150));
            layout.Branches.Add(new List<Vector2>
            {
                new Vector2(100, 150), new Vector2(100, 225)
            });
            layout.Branches.Add(new List<Vector2>
            {
                new Vector2(200, 150), new Vector2(200, 225)
            });
            return RoadGraph.FromLayout(layout);
        }
    }
}
