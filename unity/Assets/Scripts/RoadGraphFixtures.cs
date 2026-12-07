using System.Collections.Generic;
using UnityEngine;

namespace NeighbourhoodStudio
{
    internal static class RoadGraphFixtures
    {
        internal static RoadGraph CreateStraightRoad()
        {
            var layout = new RoadLayout();
            layout.Main.Add(new Vector2(20, 40));
            layout.Main.Add(new Vector2(100, 40));
            layout.Branches.Add(new List<Vector2>
            {
                new Vector2(40, 40), new Vector2(40, 70)
            });
            layout.Branches.Add(new List<Vector2>
            {
                new Vector2(80, 40), new Vector2(80, 70)
            });
            return RoadGraph.FromLayout(layout);
        }
    }
}
